using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Tenancy;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.TenantManager.Queries;

public record GetTenantWarehouseListDto
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public int ProductsInStock { get; init; }
    public double TotalStock { get; init; }
    public DateTime? CreatedAtUtc { get; init; }
}

public class GetTenantWarehouseListResult
{
    public List<GetTenantWarehouseListDto>? Data { get; init; }
}

/// <summary>Platform-only, read-only: the real (non-system) warehouses of one tenant with stock totals.</summary>
public class GetTenantWarehouseListRequest : IRequest<GetTenantWarehouseListResult>
{
    public string? TenantId { get; init; }
}

public class GetTenantWarehouseListValidator : AbstractValidator<GetTenantWarehouseListRequest>
{
    public GetTenantWarehouseListValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

public class GetTenantWarehouseListHandler : IRequestHandler<GetTenantWarehouseListRequest, GetTenantWarehouseListResult>
{
    private readonly IQueryContext _context;
    private readonly ITenantContext _tenantContext;

    public GetTenantWarehouseListHandler(IQueryContext context, ITenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    public async Task<GetTenantWarehouseListResult> Handle(GetTenantWarehouseListRequest request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId!;

        // Root scope switches the global tenant filter off, so the explicit TenantId filters below
        // are what confine this read to the requested tenant.
        return await RootScopeElevation.RunAsync(_tenantContext, async () =>
        {
            var warehouses = await _context.Warehouse
                .AsNoTracking()
                .ApplyIsDeletedFilter(false)
                .Where(x => x.TenantId == tenantId && x.SystemWarehouse == false)
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.Description, x.CreatedAtUtc })
                .ToListAsync(cancellationToken);

            // Per warehouse+product balance first, so "products in stock" counts only positive balances.
            var balances = await _context.InventoryTransaction
                .AsNoTracking()
                .ApplyIsDeletedFilter(false)
                .Where(x =>
                    x.TenantId == tenantId &&
                    x.Status == InventoryTransactionStatus.Confirmed &&
                    x.Product!.Physical == true &&
                    x.Warehouse!.SystemWarehouse == false &&
                    x.WarehouseId != null)
                .GroupBy(x => new { x.WarehouseId, x.ProductId })
                .Select(g => new { WarehouseId = g.Key.WarehouseId!, Stock = g.Sum(x => x.Stock) ?? 0 })
                .ToListAsync(cancellationToken);

            var byWarehouse = balances
                .GroupBy(x => x.WarehouseId)
                .ToDictionary(
                    g => g.Key,
                    g => (Products: g.Count(x => x.Stock > 0), Total: g.Sum(x => x.Stock)));

            var data = warehouses
                .Select(x =>
                {
                    byWarehouse.TryGetValue(x.Id, out var totals);
                    return new GetTenantWarehouseListDto
                    {
                        Id = x.Id,
                        Name = x.Name,
                        Description = x.Description,
                        ProductsInStock = totals.Products,
                        TotalStock = totals.Total,
                        CreatedAtUtc = x.CreatedAtUtc
                    };
                })
                .ToList();

            return new GetTenantWarehouseListResult { Data = data };
        });
    }
}
