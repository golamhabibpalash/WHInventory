using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Features.InventoryTransactionManager;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager;

/// <summary>One batch and the quantity to draw from it in a FEFO allocation.</summary>
public class BatchAllocation
{
    public string? ProductBatchId { get; set; }
    public string? BatchNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public double Quantity { get; set; }
}

/// <summary>
/// First-Expired-First-Out batch picking for outbound movements (sales, delivery, POS). Draws from
/// the soonest-expiring non-expired batches that have stock in the warehouse, and refuses if there is
/// not enough non-expired stock to cover the quantity. Concrete Feature service, injected directly.
/// </summary>
public class BatchAllocationService
{
    private readonly IQueryContext _queryContext;
    private readonly InventoryTransactionService _inventoryTransactionService;

    public BatchAllocationService(
        IQueryContext queryContext,
        InventoryTransactionService inventoryTransactionService)
    {
        _queryContext = queryContext;
        _inventoryTransactionService = inventoryTransactionService;
    }

    public async Task<List<BatchAllocation>> AllocateFefoAsync(
        string? warehouseId,
        string? productId,
        double quantity,
        CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
        {
            return new List<BatchAllocation>();
        }

        var today = DateTime.UtcNow.Date;

        // Earliest-expiring first; a batch with no expiry date sorts last (treated as never-expiring).
        var batches = await _queryContext.ProductBatch
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.ExpiryDate == null)
            .ThenBy(x => x.ExpiryDate)
            .ToListAsync(cancellationToken);

        var allocations = new List<BatchAllocation>();
        var remaining = quantity;

        foreach (var batch in batches)
        {
            if (remaining <= 0) break;

            // Never dispense expired stock.
            if (batch.ExpiryDate.HasValue && batch.ExpiryDate.Value.Date < today) continue;

            var available = _inventoryTransactionService.GetBatchStock(warehouseId, productId, batch.Id);
            if (available <= 0) continue;

            var take = Math.Min(available, remaining);
            allocations.Add(new BatchAllocation
            {
                ProductBatchId = batch.Id,
                BatchNumber = batch.BatchNumber,
                ExpiryDate = batch.ExpiryDate,
                Quantity = take
            });
            remaining -= take;
        }

        if (remaining > 0)
        {
            var productName = await _queryContext.Product
                .Where(x => x.Id == productId)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(cancellationToken) ?? productId;
            throw new ValidationException(
                $"Insufficient non-expired batch stock for '{productName}'. " +
                $"Short by {remaining} after allocating from available batches.");
        }

        return allocations;
    }

    /// <summary>
    /// Validates that a caller-chosen batch exists, is not expired, and has enough stock in the
    /// warehouse for the requested quantity. Used when a batch is selected explicitly rather than by FEFO.
    /// </summary>
    public async Task ValidateBatchForOutAsync(
        string? warehouseId,
        string? productId,
        string? productBatchId,
        double quantity,
        CancellationToken cancellationToken = default)
    {
        var batch = await _queryContext.ProductBatch
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .FirstOrDefaultAsync(x => x.Id == productBatchId && x.ProductId == productId, cancellationToken)
            ?? throw new ValidationException("The selected batch was not found for this product.");

        if (batch.ExpiryDate.HasValue && batch.ExpiryDate.Value.Date < DateTime.UtcNow.Date)
        {
            throw new ValidationException($"Batch '{batch.BatchNumber}' expired on {batch.ExpiryDate:dd/MM/yyyy} and cannot be sold.");
        }

        var available = _inventoryTransactionService.GetBatchStock(warehouseId, productId, productBatchId);
        if (available < quantity)
        {
            throw new ValidationException(
                $"Insufficient stock in batch '{batch.BatchNumber}'. Available: {available}, Requested: {quantity}.");
        }
    }
}
