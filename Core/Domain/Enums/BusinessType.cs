using System.ComponentModel;

namespace Domain.Enums;

/// <summary>
/// The industry vertical a tenant operates as. Chosen once at tenant creation; it drives which
/// optional capabilities are switched on for the tenant (see the capability map in the application
/// layer). Values are persisted as integers, so existing numbers must never be reused.
/// </summary>
public enum BusinessType
{
    [Description("General Retail")]
    GeneralRetail = 0,
    [Description("Pharmacy")]
    Pharmacy = 1,
    [Description("Grocery / Supermarket")]
    Grocery = 2,
    [Description("Electronics")]
    Electronics = 3,
    [Description("Other")]
    Other = 4
}
