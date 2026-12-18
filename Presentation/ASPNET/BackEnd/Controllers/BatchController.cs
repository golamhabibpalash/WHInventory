using Application.Features.BatchManager.Commands;
using Application.Features.BatchManager.Queries;
using ASPNET.BackEnd.Common.Base;
using ASPNET.BackEnd.Common.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPNET.BackEnd.Controllers;

[Route("api/[controller]")]
public class BatchController : BaseApiController
{
    public BatchController(ISender sender) : base(sender)
    {
    }

    [Authorize(Roles = "Batches")]
    [HttpPost("CreateProductBatch")]
    public async Task<ActionResult<ApiSuccessResult<CreateProductBatchResult>>> CreateProductBatchAsync(CreateProductBatchRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<CreateProductBatchResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(CreateProductBatchAsync)}",
            Content = response
        });
    }

    [Authorize(Roles = "Batches")]
    [HttpPost("UpdateProductBatch")]
    public async Task<ActionResult<ApiSuccessResult<UpdateProductBatchResult>>> UpdateProductBatchAsync(UpdateProductBatchRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<UpdateProductBatchResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(UpdateProductBatchAsync)}",
            Content = response
        });
    }

    [Authorize(Roles = "Batches")]
    [HttpPost("DeleteProductBatch")]
    public async Task<ActionResult<ApiSuccessResult<DeleteProductBatchResult>>> DeleteProductBatchAsync(DeleteProductBatchRequest request, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<DeleteProductBatchResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(DeleteProductBatchAsync)}",
            Content = response
        });
    }

    [Authorize]
    [HttpGet("GetProductBatchList")]
    public async Task<ActionResult<ApiSuccessResult<GetProductBatchListResult>>> GetProductBatchListAsync(
        CancellationToken cancellationToken,
        [FromQuery] bool isDeleted = false,
        [FromQuery] string? productId = null
        )
    {
        var request = new GetProductBatchListRequest { IsDeleted = isDeleted, ProductId = productId };
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<GetProductBatchListResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(GetProductBatchListAsync)}",
            Content = response
        });
    }

    [Authorize]
    [HttpGet("GetNearExpiryBatchList")]
    public async Task<ActionResult<ApiSuccessResult<GetNearExpiryBatchListResult>>> GetNearExpiryBatchListAsync(
        CancellationToken cancellationToken,
        [FromQuery] int withinDays = 90
        )
    {
        var request = new GetNearExpiryBatchListRequest { WithinDays = withinDays };
        var response = await _sender.Send(request, cancellationToken);

        return Ok(new ApiSuccessResult<GetNearExpiryBatchListResult>
        {
            Code = StatusCodes.Status200OK,
            Message = $"Success executing {nameof(GetNearExpiryBatchListAsync)}",
            Content = response
        });
    }
}
