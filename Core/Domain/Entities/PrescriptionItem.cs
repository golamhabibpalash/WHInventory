using Domain.Common;

namespace Domain.Entities;

public class PrescriptionItem : BaseEntity
{
    public string? PrescriptionId { get; set; }
    public Prescription? Prescription { get; set; }
    public string? ProductId { get; set; }
    public Product? Product { get; set; }
    public string? Dosage { get; set; }
    public double? Quantity { get; set; } = 1;
    public string? Instructions { get; set; }
}
