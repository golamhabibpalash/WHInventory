using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Services.SubscriptionManager;
using Application.Common.Services.TenantManager;
using Application.Common.Tenancy;
using Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.TenantManager.Queries;

public record GetTenantListDto
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Slug { get; init; }
    public bool IsActive { get; init; }
    public Domain.Enums.BusinessType BusinessType { get; init; }
    public string? BusinessTypeText { get; init; }
    public int UserCount { get; init; }

    // Usage across the tenant's own data (read in root scope). Warehouses exclude the six system ones.
    public int ProductCount { get; init; }
    public int WarehouseCount { get; init; }
    public int SalesOrderCount { get; init; }
    public int PurchaseOrderCount { get; init; }
    public DateTime? CreatedAtUtc { get; init; }

    // Subscription summary — null plan means the tenant has no subscription row yet.
    public string? PlanName { get; init; }
    public string? SubscriptionStatusText { get; init; }
    public bool IsEntitled { get; init; }
}

public class GetTenantListResult
{
    public List<GetTenantListDto>? Data { get; init; }
}

public class GetTenantListRequest : IRequest<GetTenantListResult>
{
    public bool IsDeleted { get; init; } = false;
}

public class GetTenantListHandler : IRequestHandler<GetTenantListRequest, GetTenantListResult>
{
    private readonly IQueryContext _context;
    private readonly ITenantProvisioningService _tenantService;
    private readonly ITenantSubscriptionAdminService _subscriptionAdminService;
    private readonly ITenantContext _tenantContext;

    public GetTenantListHandler(
        IQueryContext context,
        ITenantProvisioningService tenantService,
        ITenantSubscriptionAdminService subscriptionAdminService,
        ITenantContext tenantContext)
    {
        _context = context;
        _tenantService = tenantService;
        _subscriptionAdminService = subscriptionAdminService;
        _tenantContext = tenantContext;
    }

    public async Task<GetTenantListResult> Handle(GetTenantListRequest request, CancellationToken cancellationToken)
    {
        // Tenant is the registry itself and carries no tenant filter, so this reads across all of
        // them by design. The controller restricts who may ask.
        var tenants = await _context.Tenant
            .AsNoTracking()
            .ApplyIsDeletedFilter(request.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Slug,
                x.IsActive,
                x.BusinessType,
                x.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var ids = tenants.Select(x => x.Id).ToList();

        var userCounts = await _tenantService.GetUserCountsAsync(ids, cancellationToken);

        // Cross-tenant read; the admin service elevates to root internally. One current row per
        // tenant (newest first), so the first seen per tenant id wins.
        var subscriptions = await _subscriptionAdminService.GetAllAsync(cancellationToken);
        var subscriptionByTenant = subscriptions
            .Where(x => x.TenantId != null)
            .GroupBy(x => x.TenantId!)
            .ToDictionary(g => g.Key, g => g.First());

        var usage = await RootScopeElevation.RunAsync(_tenantContext, () => GetUsageCountsAsync(cancellationToken));

        var data = tenants
            .Select(x =>
            {
                subscriptionByTenant.TryGetValue(x.Id, out var sub);
                return new GetTenantListDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug,
                    IsActive = x.IsActive,
                    BusinessType = x.BusinessType,
                    BusinessTypeText = x.BusinessType.ToFriendlyName(),
                    UserCount = userCounts.GetValueOrDefault(x.Id, 0),
                    ProductCount = usage.Products.GetValueOrDefault(x.Id, 0),
                    WarehouseCount = usage.Warehouses.GetValueOrDefault(x.Id, 0),
                    SalesOrderCount = usage.SalesOrders.GetValueOrDefault(x.Id, 0),
                    PurchaseOrderCount = usage.PurchaseOrders.GetValueOrDefault(x.Id, 0),
                    CreatedAtUtc = x.CreatedAtUtc,
                    PlanName = sub?.PlanName,
                    SubscriptionStatusText = sub?.Status.ToString(),
                    IsEntitled = sub?.IsEntitled ?? false
                };
            })
            .ToList();

        return new GetTenantListResult { Data = data };
    }

    /// <summary>
    /// Per-tenant row counts. Must run in root scope; one grouped query per entity. Returns a tuple
    /// rather than a nested type because the Features DI scan registers nested types as services.
    /// </summary>
    private async Task<(Dictionary<string, int> Products, Dictionary<string, int> Warehouses, Dictionary<string, int> SalesOrders, Dictionary<string, int> PurchaseOrders)> GetUsageCountsAsync(CancellationToken cancellationToken)
    {
        var products = await CountByTenantAsync(_context.Product.AsNoTracking().ApplyIsDeletedFilter(false), cancellationToken);
        var warehouses = await CountByTenantAsync(
            _context.Warehouse.AsNoTracking().ApplyIsDeletedFilter(false).Where(x => x.SystemWarehouse == false),
            cancellationToken);
        var salesOrders = await CountByTenantAsync(_context.SalesOrder.AsNoTracking().ApplyIsDeletedFilter(false), cancellationToken);
        var purchaseOrders = await CountByTenantAsync(_context.PurchaseOrder.AsNoTracking().ApplyIsDeletedFilter(false), cancellationToken);

        return (products, warehouses, salesOrders, purchaseOrders);
    }

    // Deliberately not `async`: Application.Features.* is DI-scanned by reflection, and a generic
    // async method's compiler-generated state machine is an open generic type the container cannot
    // construct, which crashes startup.
    private static Task<Dictionary<string, int>> CountByTenantAsync<T>(IQueryable<T> query, CancellationToken cancellationToken)
        where T : BaseEntity
    {
        return query
            .Where(x => x.TenantId != null)
            .GroupBy(x => x.TenantId!)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);
    }
}
