using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class Tenant : BaseEntity
{
    public string? Name { get; set; }

    /// <summary>
    /// Lowercase host label used to resolve the tenant from the request, e.g. "acme" in acme.ustock.app.
    /// </summary>
    public string? Slug { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// The industry vertical this tenant operates as. Chosen at creation and drives which optional
    /// capabilities (batch/expiry, prescriptions, drug attributes) are switched on for it.
    /// </summary>
    public BusinessType BusinessType { get; set; } = BusinessType.GeneralRetail;
}
