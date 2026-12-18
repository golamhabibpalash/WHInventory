using System.ComponentModel;

namespace Domain.Enums;

public enum PrescriptionStatus
{
    [Description("Active")]
    Active = 0,
    [Description("Dispensed")]
    Dispensed = 1,
    [Description("Cancelled")]
    Cancelled = 2
}
