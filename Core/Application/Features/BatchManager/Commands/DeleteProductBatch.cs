using Application.Common.CQS.Queries;
using Application.Common.Repositories;
using Domain.Entities;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.BatchManager.Commands;

public class DeleteProductBatchResult
{
    public ProductBatch? Data { get; set; }
}

public class DeleteProductBatchRequest : IRequest<DeleteProductBatchResult>
{
    public string? Id { get; init; }
    public string? DeletedById { get; init; }
}

public class DeleteProductBatchValidator : AbstractValidator<DeleteProductBatchRequest>
{
    public DeleteProductBatchValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public class DeleteProductBatchHandler : IRequestHandler<DeleteProductBatchRequest, DeleteProductBatchResult>
{
    private readonly ICommandRepository<ProductBatch> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;

    public DeleteProductBatchHandler(
        ICommandRepository<ProductBatch> repository,
        IUnitOfWork unitOfWork,
        IQueryContext queryContext
        )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _queryContext = queryContext;
    }

    public async Task<DeleteProductBatchResult> Handle(DeleteProductBatchRequest request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetAsync(request.Id ?? string.Empty, cancellationToken);

        if (entity == null)
        {
            throw new Exception($"Entity not found: {request.Id}");
        }

        // A batch that has moved stock is part of the ledger's history; block the delete so on-hand
        // figures and traceability are not silently broken.
        var hasMovements = await _queryContext.InventoryTransaction
            .AnyAsync(x => x.ProductBatchId == entity.Id && x.IsDeleted == false, cancellationToken);

        if (hasMovements)
        {
            throw new ValidationException("Cannot delete a batch that already has stock movements. It must keep its history.");
        }

        entity.UpdatedById = request.DeletedById;

        _repository.Delete(entity);
        await _unitOfWork.SaveAsync(cancellationToken);

        return new DeleteProductBatchResult
        {
            Data = entity
        };
    }
}
