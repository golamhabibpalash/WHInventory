using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PrescriptionManager.Commands;

public class UpdatePrescriptionResult
{
    public Prescription? Data { get; set; }
}

public class UpdatePrescriptionRequest : IRequest<UpdatePrescriptionResult>
{
    public string? Id { get; init; }
    public DateTime? PrescriptionDate { get; init; }
    public PrescriptionStatus Status { get; init; } = PrescriptionStatus.Active;
    public string? PatientName { get; init; }
    public string? PatientPhone { get; init; }
    public int? PatientAge { get; init; }
    public string? DoctorName { get; init; }
    public string? DoctorRegNo { get; init; }
    public string? CustomerId { get; init; }
    public string? Notes { get; init; }
    public List<CreatePrescriptionItemDto> Items { get; init; } = new();
    public string? UpdatedById { get; init; }
}

public class UpdatePrescriptionValidator : AbstractValidator<UpdatePrescriptionRequest>
{
    public UpdatePrescriptionValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.PatientName).NotEmpty();
        RuleFor(x => x.DoctorName).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class UpdatePrescriptionHandler : IRequestHandler<UpdatePrescriptionRequest, UpdatePrescriptionResult>
{
    private readonly ICommandRepository<Prescription> _repository;
    private readonly ICommandRepository<PrescriptionItem> _itemRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;
    private readonly IBusinessProfileService _businessProfileService;

    public UpdatePrescriptionHandler(
        ICommandRepository<Prescription> repository,
        ICommandRepository<PrescriptionItem> itemRepository,
        IUnitOfWork unitOfWork,
        IQueryContext queryContext,
        IBusinessProfileService businessProfileService
        )
    {
        _repository = repository;
        _itemRepository = itemRepository;
        _unitOfWork = unitOfWork;
        _queryContext = queryContext;
        _businessProfileService = businessProfileService;
    }

    public async Task<UpdatePrescriptionResult> Handle(UpdatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        await _businessProfileService.EnsureCapabilityAsync(TenantCapability.Prescriptions, cancellationToken);

        var entity = await _repository.GetAsync(request.Id ?? string.Empty, cancellationToken);

        if (entity == null)
        {
            throw new Exception($"Entity not found: {request.Id}");
        }

        entity.UpdatedById = request.UpdatedById;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.PrescriptionDate = request.PrescriptionDate ?? entity.PrescriptionDate;
        entity.Status = request.Status;
        entity.PatientName = request.PatientName?.Trim();
        entity.PatientPhone = request.PatientPhone?.Trim();
        entity.PatientAge = request.PatientAge;
        entity.DoctorName = request.DoctorName?.Trim();
        entity.DoctorRegNo = request.DoctorRegNo?.Trim();
        entity.CustomerId = string.IsNullOrWhiteSpace(request.CustomerId) ? null : request.CustomerId;
        entity.Notes = request.Notes;

        _repository.Update(entity);

        // Replace the lines: soft-delete the existing ones, add the submitted set.
        var existingItems = await _queryContext.PrescriptionItem
            .ApplyIsDeletedFilter(false)
            .Where(x => x.PrescriptionId == entity.Id)
            .ToListAsync(cancellationToken);

        foreach (var old in existingItems)
        {
            old.UpdatedById = request.UpdatedById;
            _itemRepository.Delete(old);
        }

        foreach (var item in request.Items.Where(i => !string.IsNullOrWhiteSpace(i.ProductId)))
        {
            await _itemRepository.CreateAsync(new PrescriptionItem
            {
                CreatedById = request.UpdatedById,
                PrescriptionId = entity.Id,
                ProductId = item.ProductId,
                Dosage = item.Dosage,
                Quantity = item.Quantity ?? 1,
                Instructions = item.Instructions
            }, cancellationToken);
        }

        await _unitOfWork.SaveAsync(cancellationToken);

        return new UpdatePrescriptionResult { Data = entity };
    }
}
