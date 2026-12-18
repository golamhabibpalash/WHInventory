using Application.Common.Extensions;
using Application.Common.Services.BusinessProfile;
using MediatR;

namespace Application.Features.BusinessProfileManager.Queries;

public class GetBusinessProfileResult
{
    public string? BusinessType { get; init; }
    public string? BusinessTypeText { get; init; }

    /// <summary>Capability names (e.g. "BatchExpiry") the current tenant has unlocked.</summary>
    public List<string> Capabilities { get; init; } = new();
}

public class GetBusinessProfileRequest : IRequest<GetBusinessProfileResult>
{
}

public class GetBusinessProfileHandler : IRequestHandler<GetBusinessProfileRequest, GetBusinessProfileResult>
{
    private readonly IBusinessProfileService _businessProfileService;

    public GetBusinessProfileHandler(IBusinessProfileService businessProfileService)
    {
        _businessProfileService = businessProfileService;
    }

    public async Task<GetBusinessProfileResult> Handle(GetBusinessProfileRequest request, CancellationToken cancellationToken)
    {
        var businessType = await _businessProfileService.GetBusinessTypeAsync(cancellationToken);
        var capabilities = await _businessProfileService.GetCapabilitiesAsync(cancellationToken);

        return new GetBusinessProfileResult
        {
            BusinessType = businessType.ToString(),
            BusinessTypeText = businessType.ToFriendlyName(),
            Capabilities = capabilities.Select(c => c.ToString()).ToList()
        };
    }
}
