using Domain.Enums;

namespace Application.Common.Services.BusinessProfile;

/// <summary>
/// Resolves the ambient tenant's <see cref="BusinessType"/> and the capabilities it unlocks. The
/// single source of truth for "is feature X available to this tenant" — both the backend guards and
/// the frontend (via a query) go through it. Root/platform scope implicitly has every capability.
/// </summary>
public interface IBusinessProfileService
{
    Task<BusinessType> GetBusinessTypeAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<TenantCapability>> GetCapabilitiesAsync(CancellationToken cancellationToken = default);

    Task<bool> HasCapabilityAsync(TenantCapability capability, CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="CapabilityNotEnabledException"/> when the ambient tenant lacks the capability.</summary>
    Task EnsureCapabilityAsync(TenantCapability capability, CancellationToken cancellationToken = default);
}
