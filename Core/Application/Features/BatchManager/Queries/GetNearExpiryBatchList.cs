using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager.Queries;

public record GetNearExpiryBatchListDto
{
    public string? Id { get; init; }
    public string? ProductId { get; init; }
    public string? ProductName { get; init; }
    public string? ProductNumber { get; init; }
    public string? BatchNumber { get; init; }
    public DateTime? ExpiryDate { get; init; }
    public double OnHand { get; init; }
    public bool IsExpired { get; init; }
    public int DaysToExpiry { get; init; }
}

public class GetNearExpiryBatchListResult
{
    public List<GetNearExpiryBatchListDto>? Data { get; init; }
}

public class GetNearExpiryBatchListRequest : IRequest<GetNearExpiryBatchListResult>
{
    /// <summary>Batches expiring within this many days (and already-expired ones) are returned.</summary>
    public int WithinDays { get; init; } = 90;
}

public class GetNearExpiryBatchListHandler : IRequestHandler<GetNearExpiryBatchListRequest, GetNearExpiryBatchListResult>
{
    private readonly IQueryContext _context;

    public GetNearExpiryBatchListHandler(IQueryContext context)
    {
        _context = context;
    }

    public async Task<GetNearExpiryBatchListResult> Handle(GetNearExpiryBatchListRequest request, CancellationToken cancellationToken)
    {
        var today = DateTime.UtcNow.Date;
        var cutoff = today.AddDays(request.WithinDays);

        var batches = await _context.ProductBatch
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .Where(x => x.ExpiryDate != null && x.ExpiryDate.Value.Date <= cutoff)
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                ProductName = x.Product!.Name,
                ProductNumber = x.Product!.Number,
                x.BatchNumber,
                x.ExpiryDate
            })
            .ToListAsync(cancellationToken);

        var batchIds = batches.Select(x => x.Id).ToList();

        var stockByBatch = await _context.InventoryTransaction
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .Where(x => x.Status == InventoryTransactionStatus.Confirmed
                     && x.ProductBatchId != null && batchIds.Contains(x.ProductBatchId))
            .GroupBy(x => x.ProductBatchId!)
            .Select(g => new { ProductBatchId = g.Key, Stock = g.Sum(x => x.Stock ?? 0.0) })
            .ToDictionaryAsync(x => x.ProductBatchId, x => x.Stock, cancellationToken);

        // Only batches that still have stock on hand are worth alerting on.
        var data = batches
            .Select(x => new GetNearExpiryBatchListDto
            {
                Id = x.Id,
                ProductId = x.ProductId,
                ProductName = x.ProductName,
                ProductNumber = x.ProductNumber,
                BatchNumber = x.BatchNumber,
                ExpiryDate = x.ExpiryDate,
                OnHand = stockByBatch.GetValueOrDefault(x.Id!, 0.0),
                IsExpired = x.ExpiryDate!.Value.Date < today,
                DaysToExpiry = (int)(x.ExpiryDate!.Value.Date - today).TotalDays
            })
            .Where(x => x.OnHand > 0)
            .OrderBy(x => x.ExpiryDate)
            .ToList();

        return new GetNearExpiryBatchListResult { Data = data };
    }
}
