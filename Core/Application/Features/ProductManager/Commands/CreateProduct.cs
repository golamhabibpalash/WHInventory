using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Application.Common.Services.SubscriptionManager;
using Application.Features.NumberSequenceManager;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.ProductManager.Commands;

public class CreateProductResult
{
    public Product? Data { get; set; }
}

public class CreateProductRequest : IRequest<CreateProductResult>
{
    public string? Number { get; init; }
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

    public string? CreatedById { get; init; }
}

public class CreateProductValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductValidator()
    {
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

public class CreateProductHandler : IRequestHandler<CreateProductRequest, CreateProductResult>
{
    private readonly ICommandRepository<Product> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly NumberSequenceService _numberSequenceService;
    private readonly IQueryContext _queryContext;
    private readonly ISubscriptionQuotaService _quotaService;
    private readonly IBusinessProfileService _businessProfileService;

    public CreateProductHandler(
        ICommandRepository<Product> repository,
        IUnitOfWork unitOfWork,
        NumberSequenceService numberSequenceService,
        IQueryContext queryContext,
        ISubscriptionQuotaService quotaService,
        IBusinessProfileService businessProfileService
        )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _numberSequenceService = numberSequenceService;
        _queryContext = queryContext;
        _quotaService = quotaService;
        _businessProfileService = businessProfileService;
    }

    public async Task<CreateProductResult> Handle(CreateProductRequest request, CancellationToken cancellationToken = default)
    {
        await _quotaService.EnsureCanAddProductAsync(cancellationToken);

        var name = request.Name?.Trim();

        var duplicate = await _queryContext.Product
            .AnyAsync(x => x.Name != null && x.Name.ToLower() == name!.ToLower() && !x.IsDeleted, cancellationToken);

        if (duplicate)
        {
            throw new ValidationException($"A product with the name '{name}' already exists.");
        }

        var entity = new Product();
        entity.CreatedById = request.CreatedById;

        entity.Number = _numberSequenceService.GenerateNumber(nameof(Product), "", "ART");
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

        // Drug fields are only meaningful for tenants whose business type unlocks them; otherwise
        // they are left null so a non-pharmacy tenant cannot populate pharmacy-only data.
        if (await _businessProfileService.HasCapabilityAsync(TenantCapability.DrugAttributes, cancellationToken))
        {
            entity.GenericName = request.GenericName?.Trim();
            entity.Strength = request.Strength?.Trim();
            entity.DosageForm = request.DosageForm?.Trim();
            entity.DrugSchedule = request.DrugSchedule?.Trim();
            entity.StorageConditions = request.StorageConditions?.Trim();
            entity.RequiresPrescription = request.RequiresPrescription;
        }

        await _repository.CreateAsync(entity, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new CreateProductResult
        {
            Data = entity
        };
    }
}
