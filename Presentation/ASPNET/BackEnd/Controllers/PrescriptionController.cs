using Application.Features.PrescriptionManager.Commands;
using Application.Features.PrescriptionManager.Queries;
using ASPNET.BackEnd.Common.Base;
using ASPNET.BackEnd.Common.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPNET.BackEnd.Controllers;

[Route("api/[controller]")]
public class PrescriptionController : BaseApiController
{
    public PrescriptionController(ISender sender) : base(sender)
    {
    }

    [Authorize(Roles = "Prescriptions")]
    [HttpPost("CreatePrescription")]
    public async Task<ActionResult<ApiSuccessResult<CreatePrescriptionResult>>> CreatePrescriptionAsync(CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<CreatePrescriptionResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(CreatePrescriptionAsync)}",
            Content = response
        });
    }

    [Authorize(Roles = "Prescriptions")]
    [HttpPost("UpdatePrescription")]
    public async Task<ActionResult<ApiSuccessResult<UpdatePrescriptionResult>>> UpdatePrescriptionAsync(UpdatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<UpdatePrescriptionResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(UpdatePrescriptionAsync)}",
            Content = response
        });
    }

    [Authorize(Roles = "Prescriptions")]
    [HttpPost("DeletePrescription")]
    public async Task<ActionResult<ApiSuccessResult<DeletePrescriptionResult>>> DeletePrescriptionAsync(DeletePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<DeletePrescriptionResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(DeletePrescriptionAsync)}",
            Content = response
        });
    }

    [Authorize]
    [HttpGet("GetPrescriptionList")]
    public async Task<ActionResult<ApiSuccessResult<GetPrescriptionListResult>>> GetPrescriptionListAsync(
        CancellationToken cancellationToken,
        [FromQuery] bool isDeleted = false
        )
    {
        var request = new GetPrescriptionListRequest { IsDeleted = isDeleted };
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<GetPrescriptionListResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(GetPrescriptionListAsync)}",
            Content = response
        });
    }

    [Authorize]
    [HttpGet("GetPrescriptionItemList")]
    public async Task<ActionResult<ApiSuccessResult<GetPrescriptionItemListResult>>> GetPrescriptionItemListAsync(
        CancellationToken cancellationToken,
        [FromQuery] string prescriptionId
        )
    {
        var request = new GetPrescriptionItemListRequest { PrescriptionId = prescriptionId };
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<GetPrescriptionItemListResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(GetPrescriptionItemListAsync)}",
            Content = response
        });
    }
}
