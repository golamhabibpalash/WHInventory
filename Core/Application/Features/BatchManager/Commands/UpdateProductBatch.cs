using Application.Common.CQS.Queries;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager.Commands;

public class UpdateProductBatchResult
{
    public ProductBatch? Data { get; set; }
}

public class UpdateProductBatchRequest : IRequest<UpdateProductBatchResult>
{
    public string? Id { get; init; }
    public string? BatchNumber { get; init; }
    public DateTime? ExpiryDate { get; init; }
    public DateTime? ManufactureDate { get; init; }
    public string? Notes { get; init; }
    public string? UpdatedById { get; init; }
}

public class UpdateProductBatchValidator : AbstractValidator<UpdateProductBatchRequest>
{
    public UpdateProductBatchValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.BatchNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ManufactureDate)
            .LessThanOrEqualTo(x => x.ExpiryDate)
            .When(x => x.ManufactureDate.HasValue && x.ExpiryDate.HasValue)
            .WithMessage("Manufacture date cannot be after the expiry date.");
    }
}

public class UpdateProductBatchHandler : IRequestHandler<UpdateProductBatchRequest, UpdateProductBatchResult>
{
    private readonly ICommandRepository<ProductBatch> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;
    private readonly IBusinessProfileService _businessProfileService;

    public UpdateProductBatchHandler(
        ICommandRepository<ProductBatch> repository,
        IUnitOfWork unitOfWork,
        IQueryContext queryContext,
        IBusinessProfileService businessProfileService
        )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _queryContext = queryContext;
        _businessProfileService = businessProfileService;
    }

    public async Task<UpdateProductBatchResult> Handle(UpdateProductBatchRequest request, CancellationToken cancellationToken)
    {
        await _businessProfileService.EnsureCapabilityAsync(TenantCapability.BatchExpiry, cancellationToken);

        var entity = await _repository.GetAsync(request.Id ?? string.Empty, cancellationToken);

        if (entity == null)
        {
            throw new Exception($"Entity not found: {request.Id}");
        }

        var batchNumber = request.BatchNumber?.Trim();

        var duplicate = await _queryContext.ProductBatch
            .AnyAsync(x => x.ProductId == entity.ProductId && x.Id != entity.Id
                        && x.BatchNumber != null && x.BatchNumber.ToLower() == batchNumber!.ToLower()
                        && !x.IsDeleted, cancellationToken);

        if (duplicate)
        {
            throw new ValidationException($"Batch '{batchNumber}' already exists for this product.");
        }

        entity.BatchNumber = batchNumber;
        entity.ExpiryDate = request.ExpiryDate;
        entity.ManufactureDate = request.ManufactureDate;
        entity.Notes = request.Notes;
        entity.UpdatedById = request.UpdatedById;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        _repository.Update(entity);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new UpdateProductBatchResult
        {
            Data = entity
        };
    }
}
