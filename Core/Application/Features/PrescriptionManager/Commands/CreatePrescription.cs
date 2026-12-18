using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Application.Features.NumberSequenceManager;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;

namespace Application.Features.PrescriptionManager.Commands;

public class CreatePrescriptionItemDto
{
    public string? ProductId { get; init; }
    public string? Dosage { get; init; }
    public double? Quantity { get; init; }
    public string? Instructions { get; init; }
}

public class CreatePrescriptionResult
{
    public Prescription? Data { get; set; }
}

public class CreatePrescriptionRequest : IRequest<CreatePrescriptionResult>
{
    public DateTime? PrescriptionDate { get; init; }
    public string? PatientName { get; init; }
    public string? PatientPhone { get; init; }
    public int? PatientAge { get; init; }
    public string? DoctorName { get; init; }
    public string? DoctorRegNo { get; init; }
    public string? CustomerId { get; init; }
    public string? Notes { get; init; }
    public List<CreatePrescriptionItemDto> Items { get; init; } = new();
    public string? CreatedById { get; init; }
}

public class CreatePrescriptionValidator : AbstractValidator<CreatePrescriptionRequest>
{
    public CreatePrescriptionValidator()
    {
        RuleFor(x => x.PatientName).NotEmpty();
        RuleFor(x => x.DoctorName).NotEmpty();
    }
}

public class CreatePrescriptionHandler : IRequestHandler<CreatePrescriptionRequest, CreatePrescriptionResult>
{
    private readonly ICommandRepository<Prescription> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly NumberSequenceService _numberSequenceService;
    private readonly IBusinessProfileService _businessProfileService;

    public CreatePrescriptionHandler(
        ICommandRepository<Prescription> repository,
        IUnitOfWork unitOfWork,
        NumberSequenceService numberSequenceService,
        IBusinessProfileService businessProfileService
        )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _numberSequenceService = numberSequenceService;
        _businessProfileService = businessProfileService;
    }

    public async Task<CreatePrescriptionResult> Handle(CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        await _businessProfileService.EnsureCapabilityAsync(TenantCapability.Prescriptions, cancellationToken);

        var entity = new Prescription();
        entity.CreatedById = request.CreatedById;
        entity.Number = _numberSequenceService.GenerateNumber(nameof(Prescription), "", "RX");
        entity.PrescriptionDate = request.PrescriptionDate ?? DateTime.UtcNow;
        entity.Status = PrescriptionStatus.Active;
        entity.PatientName = request.PatientName?.Trim();
        entity.PatientPhone = request.PatientPhone?.Trim();
        entity.PatientAge = request.PatientAge;
        entity.DoctorName = request.DoctorName?.Trim();
        entity.DoctorRegNo = request.DoctorRegNo?.Trim();
        entity.CustomerId = string.IsNullOrWhiteSpace(request.CustomerId) ? null : request.CustomerId;
        entity.Notes = request.Notes;

        foreach (var item in request.Items.Where(i => !string.IsNullOrWhiteSpace(i.ProductId)))
        {
            entity.PrescriptionItemList.Add(new PrescriptionItem
            {
                CreatedById = request.CreatedById,
                ProductId = item.ProductId,
                Dosage = item.Dosage,
                Quantity = item.Quantity ?? 1,
                Instructions = item.Instructions
            });
        }

        await _repository.CreateAsync(entity, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new CreatePrescriptionResult { Data = entity };
    }
}
