using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PrescriptionManager.Queries;

public record GetPrescriptionItemListDto
{
    public string? Id { get; init; }
    public string? PrescriptionId { get; init; }
    public string? ProductId { get; init; }
    public string? ProductName { get; init; }
    public string? Dosage { get; init; }
    public double? Quantity { get; init; }
    public string? Instructions { get; init; }
}

public class GetPrescriptionItemListResult
{
    public List<GetPrescriptionItemListDto>? Data { get; init; }
}

public class GetPrescriptionItemListRequest : IRequest<GetPrescriptionItemListResult>
{
    public string? PrescriptionId { get; init; }
}

public class GetPrescriptionItemListHandler : IRequestHandler<GetPrescriptionItemListRequest, GetPrescriptionItemListResult>
{
    private readonly IQueryContext _context;

    public GetPrescriptionItemListHandler(IQueryContext context)
    {
        _context = context;
    }

    public async Task<GetPrescriptionItemListResult> Handle(GetPrescriptionItemListRequest request, CancellationToken cancellationToken)
    {
        var data = await _context.PrescriptionItem
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .Where(x => x.PrescriptionId == request.PrescriptionId)
            .Select(x => new GetPrescriptionItemListDto
            {
                Id = x.Id,
                PrescriptionId = x.PrescriptionId,
                ProductId = x.ProductId,
                ProductName = x.Product!.Name,
                Dosage = x.Dosage,
                Quantity = x.Quantity,
                Instructions = x.Instructions
            })
            .ToListAsync(cancellationToken);

        return new GetPrescriptionItemListResult { Data = data };
    }
}
