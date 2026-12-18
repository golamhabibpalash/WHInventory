using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// A prescription (Rx) recorded against a patient and prescriber. Pharmacy tenants dispense
/// prescription-only products against one of these; a sale may link to it via SalesOrder.PrescriptionId.
/// </summary>
public class Prescription : BaseEntity
{
    public string? Number { get; set; }
    public DateTime? PrescriptionDate { get; set; }
    public PrescriptionStatus Status { get; set; } = PrescriptionStatus.Active;

    public string? PatientName { get; set; }
    public string? PatientPhone { get; set; }
    public int? PatientAge { get; set; }

    public string? DoctorName { get; set; }
    public string? DoctorRegNo { get; set; }

    /// <summary>Optional link to a registered customer.</summary>
    public string? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public string? Notes { get; set; }

    public ICollection<PrescriptionItem> PrescriptionItemList { get; set; } = new List<PrescriptionItem>();
}
