using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager.Queries;

public record GetProductBatchListDto
{
    public string? Id { get; init; }
    public string? ProductId { get; init; }
    public string? ProductName { get; init; }
    public string? ProductNumber { get; init; }
    public string? BatchNumber { get; init; }
    public DateTime? ExpiryDate { get; init; }
    public DateTime? ManufactureDate { get; init; }
    public string? Notes { get; init; }
    public double OnHand { get; init; }
    public bool IsExpired { get; init; }
    public DateTime? CreatedAtUtc { get; init; }
}

public class GetProductBatchListResult
{
    public List<GetProductBatchListDto>? Data { get; init; }
}

public class GetProductBatchListRequest : IRequest<GetProductBatchListResult>
{
    public bool IsDeleted { get; init; } = false;

    /// <summary>Optional: restrict to one product's batches.</summary>
    public string? ProductId { get; init; }
}

public class GetProductBatchListHandler : IRequestHandler<GetProductBatchListRequest, GetProductBatchListResult>
{
    private readonly IQueryContext _context;

    public GetProductBatchListHandler(IQueryContext context)
    {
        _context = context;
    }

    public async Task<GetProductBatchListResult> Handle(GetProductBatchListRequest request, CancellationToken cancellationToken)
    {
        var query = _context.ProductBatch
            .AsNoTracking()
            .ApplyIsDeletedFilter(request.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.ProductId))
        {
            query = query.Where(x => x.ProductId == request.ProductId);
        }

        var batches = await query
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                ProductName = x.Product!.Name,
                ProductNumber = x.Product!.Number,
                x.BatchNumber,
                x.ExpiryDate,
                x.ManufactureDate,
                x.Notes,
                x.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var batchIds = batches.Select(x => x.Id).ToList();

        // On-hand per batch = sum of confirmed movement stock referencing the batch (across warehouses).
        var stockByBatch = await _context.InventoryTransaction
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .Where(x => x.Status == InventoryTransactionStatus.Confirmed
                     && x.ProductBatchId != null && batchIds.Contains(x.ProductBatchId))
            .GroupBy(x => x.ProductBatchId!)
            .Select(g => new { ProductBatchId = g.Key, Stock = g.Sum(x => x.Stock ?? 0.0) })
            .ToDictionaryAsync(x => x.ProductBatchId, x => x.Stock, cancellationToken);

        var today = DateTime.UtcNow.Date;

        var data = batches
            .Select(x => new GetProductBatchListDto
            {
                Id = x.Id,
                ProductId = x.ProductId,
                ProductName = x.ProductName,
                ProductNumber = x.ProductNumber,
                BatchNumber = x.BatchNumber,
                ExpiryDate = x.ExpiryDate,
                ManufactureDate = x.ManufactureDate,
                Notes = x.Notes,
                OnHand = stockByBatch.GetValueOrDefault(x.Id!, 0.0),
                IsExpired = x.ExpiryDate.HasValue && x.ExpiryDate.Value.Date < today,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .ToList();

        return new GetProductBatchListResult { Data = data };
    }
}
