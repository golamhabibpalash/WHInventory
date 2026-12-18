namespace Domain.Enums;

/// <summary>
/// An optional feature switched on for a tenant by its <see cref="BusinessType"/>. POS is available
/// to every tenant and so is deliberately not represented here — only the vertical-specific features
/// are gated.
/// </summary>
public enum TenantCapability
{
    /// <summary>Per-batch stock with batch number + expiry date, FEFO picking and expiry alerts.</summary>
    BatchExpiry = 0,

    /// <summary>Prescription (Rx) records and the requirement to dispense Rx products against one.</summary>
    Prescriptions = 1,

    /// <summary>Drug-specific product fields (generic name, strength, dosage form, schedule, etc.).</summary>
    DrugAttributes = 2
}
