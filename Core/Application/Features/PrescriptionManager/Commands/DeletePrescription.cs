using Application.Common.Repositories;
using Domain.Entities;
using FluentValidation;
using MediatR;

namespace Application.Features.PrescriptionManager.Commands;

public class DeletePrescriptionResult
{
    public Prescription? Data { get; set; }
}

public class DeletePrescriptionRequest : IRequest<DeletePrescriptionResult>
{
    public string? Id { get; init; }
    public string? DeletedById { get; init; }
}

public class DeletePrescriptionValidator : AbstractValidator<DeletePrescriptionRequest>
{
    public DeletePrescriptionValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public class DeletePrescriptionHandler : IRequestHandler<DeletePrescriptionRequest, DeletePrescriptionResult>
{
    private readonly ICommandRepository<Prescription> _repository;
    private readonly IUnitOfWork _unitOfWork;

    public DeletePrescriptionHandler(
        ICommandRepository<Prescription> repository,
        IUnitOfWork unitOfWork
        )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<DeletePrescriptionResult> Handle(DeletePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetAsync(request.Id ?? string.Empty, cancellationToken);

        if (entity == null)
        {
            throw new Exception($"Entity not found: {request.Id}");
        }

        entity.UpdatedById = request.DeletedById;

        _repository.Delete(entity);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new DeletePrescriptionResult { Data = entity };
    }
}
