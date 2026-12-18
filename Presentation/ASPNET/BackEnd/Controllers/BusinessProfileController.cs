using Application.Features.BusinessProfileManager.Queries;
using ASPNET.BackEnd.Common.Base;
using ASPNET.BackEnd.Common.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPNET.BackEnd.Controllers;

/// <summary>
/// Exposes the current tenant's business type and unlocked capabilities so the frontend can show or
/// hide vertical-specific features. Readable by any authenticated user of the tenant.
/// </summary>
[Authorize]
public class BusinessProfileController : BaseApiController
{
    public BusinessProfileController(ISender sender) : base(sender)
    {
    }

    [HttpGet]
    public async Task<ActionResult<ApiSuccessResult<GetBusinessProfileResult>>> GetBusinessProfileAsync(CancellationToken cancellationToken)
    {
        var response = await _sender.Send(new GetBusinessProfileRequest(), cancellationToken);

        return Ok(new ApiSuccessResult<GetBusinessProfileResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(GetBusinessProfileAsync)}",
            Content = response
        });
    }
}
