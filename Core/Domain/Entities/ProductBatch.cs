using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A received lot of a product, identified by its batch/lot number and carrying an expiry date.
/// Stock is tracked per batch via <see cref="InventoryTransaction.ProductBatchId"/>; on-hand for a
/// batch is the sum of confirmed movements that reference it. Only tenants whose business type
/// unlocks the batch/expiry capability create these.
/// </summary>
public class ProductBatch : BaseEntity
{
    public string? ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Human-entered batch / lot number. Unique per product within a tenant.</summary>
    public string? BatchNumber { get; set; }

    public DateTime? ExpiryDate { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public string? Notes { get; set; }
}
