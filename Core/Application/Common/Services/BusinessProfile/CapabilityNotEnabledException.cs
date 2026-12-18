using Domain.Enums;

namespace Application.Common.Services.BusinessProfile;

/// <summary>
/// Thrown when a request needs a capability the ambient tenant's business type does not unlock (e.g.
/// a prescription command on a general-retail tenant). Mapped to HTTP 403 by the API exception handler.
/// </summary>
public class CapabilityNotEnabledException : Exception
{
    public CapabilityNotEnabledException(TenantCapability capability)
        : base($"This feature is not available for your business type ({capability}).")
    {
        Capability = capability;
    }

    public TenantCapability Capability { get; }
}
