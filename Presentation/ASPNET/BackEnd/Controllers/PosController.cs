using Application.Features.PosManager.Commands;
using ASPNET.BackEnd.Common.Base;
using ASPNET.BackEnd.Common.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPNET.BackEnd.Controllers;

[Route("api/[controller]")]
public class PosController : BaseApiController
{
    public PosController(ISender sender) : base(sender)
    {
    }

    [Authorize(Roles = "Pos")]
    [HttpPost("CreatePosSale")]
    public async Task<ActionResult<ApiSuccessResult<CreatePosSaleResult>>> CreatePosSaleAsync(CreatePosSaleRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<CreatePosSaleResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(CreatePosSaleAsync)}",
            Content = response
        });
    }
}
