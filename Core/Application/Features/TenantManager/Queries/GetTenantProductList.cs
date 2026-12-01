using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Tenancy;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.TenantManager.Queries;

public record GetTenantProductListDto
{
    public string? Id { get; init; }
    public string? Number { get; init; }
    public string? Name { get; init; }
    public string? ProductGroupName { get; init; }
    public string? UnitMeasureName { get; init; }
    public double? UnitPrice { get; init; }
    public bool? Physical { get; init; }
    public bool IsActive { get; init; }
    public double Stock { get; init; }
    public DateTime? CreatedAtUtc { get; init; }
}

public class GetTenantProductListResult
{
    public List<GetTenantProductListDto>? Data { get; init; }
}

/// <summary>Platform-only, read-only: the products of one tenant with their stock on hand.</summary>
public class GetTenantProductListRequest : IRequest<GetTenantProductListResult>
{
    public string? TenantId { get; init; }
}

public class GetTenantProductListValidator : AbstractValidator<GetTenantProductListRequest>
{
    public GetTenantProductListValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

public class GetTenantProductListHandler : IRequestHandler<GetTenantProductListRequest, GetTenantProductListResult>
{
    private readonly IQueryContext _context;
    private readonly ITenantContext _tenantContext;

    public GetTenantProductListHandler(IQueryContext context, ITenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    public async Task<GetTenantProductListResult> Handle(GetTenantProductListRequest request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId!;

        // Root scope switches the global tenant filter off, so the explicit TenantId filters below
        // are what confine this read to the requested tenant.
        return await RootScopeElevation.RunAsync(_tenantContext, async () =>
        {
            var products = await _context.Product
                .AsNoTracking()
                .ApplyIsDeletedFilter(false)
                .Where(x => x.TenantId == tenantId)
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Number,
                    x.Name,
                    ProductGroupName = x.ProductGroup!.Name,
                    UnitMeasureName = x.UnitMeasure!.Name,
                    x.UnitPrice,
                    x.Physical,
                    x.IsActive,
                    x.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            // Stock on hand, same rule as GetInventoryStockList: confirmed movements in real warehouses.
            var stock = await _context.InventoryTransaction
                .AsNoTracking()
                .ApplyIsDeletedFilter(false)
                .Where(x =>
                    x.TenantId == tenantId &&
                    x.Status == InventoryTransactionStatus.Confirmed &&
                    x.Warehouse!.SystemWarehouse == false &&
                    x.ProductId != null)
                .GroupBy(x => x.ProductId!)
                .Select(g => new { ProductId = g.Key, Stock = g.Sum(x => x.Stock) ?? 0 })
                .ToDictionaryAsync(x => x.ProductId, x => x.Stock, cancellationToken);

            var data = products
                .Select(x => new GetTenantProductListDto
                {
                    Id = x.Id,
                    Number = x.Number,
                    Name = x.Name,
                    ProductGroupName = x.ProductGroupName,
                    UnitMeasureName = x.UnitMeasureName,
                    UnitPrice = x.UnitPrice,
                    Physical = x.Physical,
                    IsActive = x.IsActive,
                    Stock = x.Physical == true ? stock.GetValueOrDefault(x.Id, 0) : 0,
                    CreatedAtUtc = x.CreatedAtUtc
                })
                .ToList();

            return new GetTenantProductListResult { Data = data };
        });
    }
}
