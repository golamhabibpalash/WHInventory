using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.ProductManager.Commands;

public class UpdateProductResult
{
    public Product? Data { get; set; }
}

public class UpdateProductRequest : IRequest<UpdateProductResult>
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public double? UnitPrice { get; init; }
    public double? MinSellingPrice { get; init; }
    public double? MaxSellingPrice { get; init; }
    public bool? Physical { get; init; } = true;
    public string? UnitMeasureId { get; init; }
    public string? ProductGroupId { get; init; }
    public string? BrandId { get; init; }
    public string? ImageName { get; init; }
    public string? Barcode { get; init; }
    public bool? IsWarrantyApplicable { get; init; } = false;
    public int? WarrantyDays { get; init; }
    public double? LowStockThreshold { get; init; }
    public bool IsActive { get; init; } = true;

    // Drug-specific attributes; persisted only when the tenant has the DrugAttributes capability.
    public string? GenericName { get; init; }
    public string? Strength { get; init; }
    public string? DosageForm { get; init; }
    public string? DrugSchedule { get; init; }
    public string? StorageConditions { get; init; }
    public bool RequiresPrescription { get; init; } = false;

    public string? UpdatedById { get; init; }
}

public class UpdateProductValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.UnitPrice).NotEmpty();
        RuleFor(x => x.MinSellingPrice)
            .GreaterThanOrEqualTo(0).When(x => x.MinSellingPrice.HasValue)
            .WithMessage("Minimum selling price cannot be negative.");
        RuleFor(x => x.MaxSellingPrice)
            .GreaterThanOrEqualTo(0).When(x => x.MaxSellingPrice.HasValue)
            .WithMessage("Maximum selling price cannot be negative.");
        RuleFor(x => x.MaxSellingPrice)
            .GreaterThanOrEqualTo(x => x.MinSellingPrice)
            .When(x => x.MinSellingPrice.HasValue && x.MaxSellingPrice.HasValue)
            .WithMessage("Maximum selling price must be greater than or equal to the minimum selling price.");
        RuleFor(x => x.Physical).NotEmpty();
        RuleFor(x => x.UnitMeasureId).NotEmpty();
        RuleFor(x => x.ProductGroupId).NotEmpty();
        RuleFor(x => x.LowStockThreshold)
            .GreaterThanOrEqualTo(0).When(x => x.LowStockThreshold.HasValue)
            .WithMessage("Low stock threshold cannot be negative.");
    }
}

public class UpdateProductHandler : IRequestHandler<UpdateProductRequest, UpdateProductResult>
{
    private readonly ICommandRepository<Product> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;
    private readonly IBusinessProfileService _businessProfileService;

    public UpdateProductHandler(
        ICommandRepository<Product> repository,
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

    public async Task<UpdateProductResult> Handle(UpdateProductRequest request, CancellationToken cancellationToken)
    {

        var entity = await _repository.GetAsync(request.Id ?? string.Empty, cancellationToken);

        if (entity == null)
        {
            throw new Exception($"Entity not found: {request.Id}");
        }

        var name = request.Name?.Trim();

        var duplicate = await _queryContext.Product
            .AnyAsync(x => x.Name != null && x.Name.ToLower() == name!.ToLower() && x.Id != request.Id && !x.IsDeleted, cancellationToken);

        if (duplicate)
        {
            throw new ValidationException($"A product with the name '{name}' already exists.");
        }

        entity.UpdatedById = request.UpdatedById;

        entity.Name = name;
        entity.UnitPrice = request.UnitPrice.ToMoney();
        entity.MinSellingPrice = request.MinSellingPrice.ToMoney();
        entity.MaxSellingPrice = request.MaxSellingPrice.ToMoney();
        entity.Physical = request.Physical;
        entity.Description = request.Description;
        entity.UnitMeasureId = request.UnitMeasureId;
        entity.ProductGroupId = request.ProductGroupId;
        entity.BrandId = request.BrandId;
        entity.ImageName = string.IsNullOrWhiteSpace(request.ImageName) ? null : request.ImageName;
        entity.Barcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim();
        entity.IsWarrantyApplicable = request.IsWarrantyApplicable;
        entity.WarrantyDays = (request.IsWarrantyApplicable == true) ? request.WarrantyDays : null;
        entity.LowStockThreshold = request.LowStockThreshold;
        entity.IsActive = request.IsActive;

        if (await _businessProfileService.HasCapabilityAsync(TenantCapability.DrugAttributes, cancellationToken))
        {
            entity.GenericName = request.GenericName?.Trim();
            entity.Strength = request.Strength?.Trim();
            entity.DosageForm = request.DosageForm?.Trim();
            entity.DrugSchedule = request.DrugSchedule?.Trim();
            entity.StorageConditions = request.StorageConditions?.Trim();
            entity.RequiresPrescription = request.RequiresPrescription;
        }

        _repository.Update(entity);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new UpdateProductResult
        {
            Data = entity
        };
    }
}

