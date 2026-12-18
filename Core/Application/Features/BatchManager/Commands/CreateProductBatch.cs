using Application.Common.CQS.Queries;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager.Commands;

public class CreateProductBatchResult
{
    public ProductBatch? Data { get; set; }
}

public class CreateProductBatchRequest : IRequest<CreateProductBatchResult>
{
    public string? ProductId { get; init; }
    public string? BatchNumber { get; init; }
    public DateTime? ExpiryDate { get; init; }
    public DateTime? ManufactureDate { get; init; }
    public string? Notes { get; init; }
    public string? CreatedById { get; init; }
}

public class CreateProductBatchValidator : AbstractValidator<CreateProductBatchRequest>
{
    public CreateProductBatchValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.BatchNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ManufactureDate)
            .LessThanOrEqualTo(x => x.ExpiryDate)
            .When(x => x.ManufactureDate.HasValue && x.ExpiryDate.HasValue)
            .WithMessage("Manufacture date cannot be after the expiry date.");
    }
}

public class CreateProductBatchHandler : IRequestHandler<CreateProductBatchRequest, CreateProductBatchResult>
{
    private readonly ICommandRepository<ProductBatch> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;
    private readonly IBusinessProfileService _businessProfileService;

    public CreateProductBatchHandler(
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

    public async Task<CreateProductBatchResult> Handle(CreateProductBatchRequest request, CancellationToken cancellationToken)
    {
        await _businessProfileService.EnsureCapabilityAsync(TenantCapability.BatchExpiry, cancellationToken);

        var batchNumber = request.BatchNumber?.Trim();

        var duplicate = await _queryContext.ProductBatch
            .AnyAsync(x => x.ProductId == request.ProductId
                        && x.BatchNumber != null && x.BatchNumber.ToLower() == batchNumber!.ToLower()
                        && !x.IsDeleted, cancellationToken);

        if (duplicate)
        {
            throw new ValidationException($"Batch '{batchNumber}' already exists for this product.");
        }

        var entity = new ProductBatch();
        entity.CreatedById = request.CreatedById;
        entity.ProductId = request.ProductId;
        entity.BatchNumber = batchNumber;
        entity.ExpiryDate = request.ExpiryDate;
        entity.ManufactureDate = request.ManufactureDate;
        entity.Notes = request.Notes;

        await _repository.CreateAsync(entity, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new CreateProductBatchResult
        {
            Data = entity
        };
    }
}
