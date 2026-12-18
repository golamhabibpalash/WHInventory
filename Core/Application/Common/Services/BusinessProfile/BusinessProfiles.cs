using Domain.Enums;

namespace Application.Common.Services.BusinessProfile;

/// <summary>
/// The static map from a <see cref="BusinessType"/> to the capabilities it unlocks. Capabilities are
/// fixed per business type (not individually toggleable), so this table is the whole policy. Adding a
/// new vertical is a one-line edit here plus a new <see cref="BusinessType"/> value.
/// </summary>
public static class BusinessProfiles
{
    private static readonly IReadOnlyCollection<TenantCapability> _none = Array.Empty<TenantCapability>();

    private static readonly IReadOnlyDictionary<BusinessType, IReadOnlyCollection<TenantCapability>> _map =
        new Dictionary<BusinessType, IReadOnlyCollection<TenantCapability>>
        {
            [BusinessType.GeneralRetail] = _none,
            [BusinessType.Pharmacy] = new[]
            {
                TenantCapability.BatchExpiry,
                TenantCapability.Prescriptions,
                TenantCapability.DrugAttributes
            },
            [BusinessType.Grocery] = new[]
            {
                TenantCapability.BatchExpiry
            },
            [BusinessType.Electronics] = _none,
            [BusinessType.Other] = _none
        };

    public static IReadOnlyCollection<TenantCapability> For(BusinessType businessType)
    {
        return _map.TryGetValue(businessType, out var capabilities) ? capabilities : _none;
    }

    public static bool Has(BusinessType businessType, TenantCapability capability)
    {
        return For(businessType).Contains(capability);
    }
}
