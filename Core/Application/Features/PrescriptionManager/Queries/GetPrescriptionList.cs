using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PrescriptionManager.Queries;

public record GetPrescriptionListDto
{
    public string? Id { get; init; }
    public string? Number { get; init; }
    public DateTime? PrescriptionDate { get; init; }
    public int Status { get; init; }
    public string? StatusText { get; init; }
    public string? PatientName { get; init; }
    public string? PatientPhone { get; init; }
    public int? PatientAge { get; init; }
    public string? DoctorName { get; init; }
    public string? DoctorRegNo { get; init; }
    public string? CustomerId { get; init; }
    public string? Notes { get; init; }
    public int ItemCount { get; init; }
    public DateTime? CreatedAtUtc { get; init; }
}

public class GetPrescriptionListResult
{
    public List<GetPrescriptionListDto>? Data { get; init; }
}

public class GetPrescriptionListRequest : IRequest<GetPrescriptionListResult>
{
    public bool IsDeleted { get; init; } = false;
}

public class GetPrescriptionListHandler : IRequestHandler<GetPrescriptionListRequest, GetPrescriptionListResult>
{
    private readonly IQueryContext _context;

    public GetPrescriptionListHandler(IQueryContext context)
    {
        _context = context;
    }

    public async Task<GetPrescriptionListResult> Handle(GetPrescriptionListRequest request, CancellationToken cancellationToken)
    {
        var data = await _context.Prescription
            .AsNoTracking()
            .ApplyIsDeletedFilter(request.IsDeleted)
            .OrderByDescending(x => x.PrescriptionDate)
            .Select(x => new GetPrescriptionListDto
            {
                Id = x.Id,
                Number = x.Number,
                PrescriptionDate = x.PrescriptionDate,
                Status = (int)x.Status,
                StatusText = x.Status.ToString(),
                PatientName = x.PatientName,
                PatientPhone = x.PatientPhone,
                PatientAge = x.PatientAge,
                DoctorName = x.DoctorName,
                DoctorRegNo = x.DoctorRegNo,
                CustomerId = x.CustomerId,
                Notes = x.Notes,
                ItemCount = _context.PrescriptionItem.Count(i => i.PrescriptionId == x.Id && !i.IsDeleted),
                CreatedAtUtc = x.CreatedAtUtc
            })
            .Take(2000)
            .ToListAsync(cancellationToken);

        return new GetPrescriptionListResult { Data = data };
    }
}
