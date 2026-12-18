using Domain.Common;

namespace Domain.Entities;

public class Product : BaseEntity
{
    public string? Name { get; set; }
    public string? Number { get; set; }
    public string? Description { get; set; }
    public double? UnitPrice { get; set; }

    /// <summary>
    /// Lowest price this product may be sold at. Null means no floor.
    /// </summary>
    public double? MinSellingPrice { get; set; }

    /// <summary>
    /// Highest price this product may be sold at. Null means no ceiling.
    /// </summary>
    public double? MaxSellingPrice { get; set; }
    public bool? Physical { get; set; } = true;
    public string? UnitMeasureId { get; set; }
    public UnitMeasure? UnitMeasure { get; set; }
    public string? ProductGroupId { get; set; }
    public ProductGroup? ProductGroup { get; set; }
    public string? BrandId { get; set; }
    public Brand? Brand { get; set; }
    public string? ImageName { get; set; }
    public string? Barcode { get; set; }
    public bool? IsWarrantyApplicable { get; set; } = false;
    public int? WarrantyDays { get; set; }

    /// <summary>
    /// Per-product on-hand quantity at or below which this product counts as low stock.
    /// Null falls back to <c>Constants.InventoryConsts.LowStockThreshold</c>.
    /// </summary>
    public double? LowStockThreshold { get; set; }

    /// <summary>
    /// Inactive products stay in the catalogue and on existing documents, but cannot be picked
    /// on new purchase/sales orders and are left out of low-stock counts.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Drug-specific attributes. Populated only for tenants whose business type unlocks the
    // DrugAttributes capability (pharmacies); null for everyone else.
    public string? GenericName { get; set; }
    public string? Strength { get; set; }
    public string? DosageForm { get; set; }

    /// <summary>Controlled-substance schedule / class (free text, e.g. "Schedule H", "OTC").</summary>
    public string? DrugSchedule { get; set; }
    public string? StorageConditions { get; set; }

    /// <summary>When true, a sale of this product requires a linked prescription (pharmacy tenants).</summary>
    public bool RequiresPrescription { get; set; } = false;
}
