using Application.Common.CQS.Queries;
using Application.Common.Services.BusinessProfile;
using Application.Common.Tenancy;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.BusinessProfileManager;

/// <summary>
/// Resolves the ambient tenant's business type from the <see cref="Domain.Entities.Tenant"/> registry
/// (which carries no tenant filter, so a lookup by id works under any scope). Scoped, so the result is
/// cached for the request the same way <c>SubscriptionGuard</c> caches the subscription.
/// </summary>
public class BusinessProfileService : IBusinessProfileService
{
    private readonly IQueryContext _queryContext;
    private readonly ITenantContext _tenantContext;

    private bool _loaded;
    private BusinessType _cached;

    public BusinessProfileService(IQueryContext queryContext, ITenantContext tenantContext)
    {
        _queryContext = queryContext;
        _tenantContext = tenantContext;
    }

    public async Task<BusinessType> GetBusinessTypeAsync(CancellationToken cancellationToken = default)
    {
        if (_loaded)
        {
            return _cached;
        }

        var tenantId = _tenantContext.TenantId;

        // Root/platform scope is not a single business and is treated as fully capable elsewhere; an
        // unresolved tenant falls back to the most restrictive default.
        if (_tenantContext.IsRoot || string.IsNullOrEmpty(tenantId))
        {
            _cached = BusinessType.GeneralRetail;
            _loaded = true;
            return _cached;
        }

        _cached = await _queryContext.Tenant
            .AsNoTracking()
            .Where(x => x.Id == tenantId)
            .Select(x => x.BusinessType)
            .FirstOrDefaultAsync(cancellationToken);

        _loaded = true;
        return _cached;
    }

    public async Task<IReadOnlyCollection<TenantCapability>> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
    {
        // Root scope sees everything, mirroring how it bypasses tenant filtering and billing.
        if (_tenantContext.IsRoot)
        {
            return Enum.GetValues<TenantCapability>();
        }

        var businessType = await GetBusinessTypeAsync(cancellationToken);
        return BusinessProfiles.For(businessType);
    }

    public async Task<bool> HasCapabilityAsync(TenantCapability capability, CancellationToken cancellationToken = default)
    {
        if (_tenantContext.IsRoot)
        {
            return true;
        }

        var businessType = await GetBusinessTypeAsync(cancellationToken);
        return BusinessProfiles.Has(businessType, capability);
    }

    public async Task EnsureCapabilityAsync(TenantCapability capability, CancellationToken cancellationToken = default)
    {
        if (!await HasCapabilityAsync(capability, cancellationToken))
        {
            throw new CapabilityNotEnabledException(capability);
        }
    }
}
