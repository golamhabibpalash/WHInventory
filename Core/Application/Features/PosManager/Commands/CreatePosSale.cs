using Application.Common.CQS.Queries;
using Application.Common.Extensions;
using Application.Common.Repositories;
using Application.Common.Services.BusinessProfile;
using Application.Features.BatchManager;
using Application.Features.InventoryTransactionManager;
using Application.Features.NumberSequenceManager;
using Application.Features.PaymentManager.Commands;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PosManager.Commands;

public class PosSaleLineDto
{
    public string? ProductId { get; init; }
    public double Quantity { get; init; } = 1;
    public double UnitPrice { get; init; }

    /// <summary>Optional explicit batch; when omitted the sale uses FEFO for batch-tracked products.</summary>
    public string? ProductBatchId { get; init; }
}

public class CreatePosSaleResult
{
    public string? SalesOrderId { get; set; }
    public string? SalesOrderNumber { get; set; }
    public double Total { get; set; }
    public double AmountPaid { get; set; }
}

public class CreatePosSaleRequest : IRequest<CreatePosSaleResult>
{
    public string? WarehouseId { get; init; }
    public string? CustomerId { get; init; }
    public string? PrescriptionId { get; init; }
    public string? PaymentMethodId { get; init; }

    /// <summary>Amount tendered. When 0 the sale is recorded unpaid (no payment row).</summary>
    public double AmountPaid { get; init; }
    public List<PosSaleLineDto> Lines { get; init; } = new();
    public string? CreatedById { get; init; }
}

public class CreatePosSaleValidator : AbstractValidator<CreatePosSaleRequest>
{
    public CreatePosSaleValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A sale must have at least one line.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
        });
        RuleFor(x => x.PaymentMethodId)
            .NotEmpty().When(x => x.AmountPaid > 0)
            .WithMessage("A payment method is required when an amount is tendered.");
    }
}

public class CreatePosSaleHandler : IRequestHandler<CreatePosSaleRequest, CreatePosSaleResult>
{
    private readonly ICommandRepository<SalesOrder> _salesOrderRepository;
    private readonly ICommandRepository<SalesOrderItem> _salesOrderItemRepository;
    private readonly ICommandRepository<DeliveryOrder> _deliveryOrderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IQueryContext _queryContext;
    private readonly NumberSequenceService _numberSequenceService;
    private readonly InventoryTransactionService _inventoryTransactionService;
    private readonly BatchAllocationService _batchAllocationService;
    private readonly IBusinessProfileService _businessProfileService;
    private readonly ISender _sender;

    public CreatePosSaleHandler(
        ICommandRepository<SalesOrder> salesOrderRepository,
        ICommandRepository<SalesOrderItem> salesOrderItemRepository,
        ICommandRepository<DeliveryOrder> deliveryOrderRepository,
        IUnitOfWork unitOfWork,
        IQueryContext queryContext,
        NumberSequenceService numberSequenceService,
        InventoryTransactionService inventoryTransactionService,
        BatchAllocationService batchAllocationService,
        IBusinessProfileService businessProfileService,
        ISender sender
        )
    {
        _salesOrderRepository = salesOrderRepository;
        _salesOrderItemRepository = salesOrderItemRepository;
        _deliveryOrderRepository = deliveryOrderRepository;
        _unitOfWork = unitOfWork;
        _queryContext = queryContext;
        _numberSequenceService = numberSequenceService;
        _inventoryTransactionService = inventoryTransactionService;
        _batchAllocationService = batchAllocationService;
        _businessProfileService = businessProfileService;
        _sender = sender;
    }

    public async Task<CreatePosSaleResult> Handle(CreatePosSaleRequest request, CancellationToken cancellationToken)
    {
        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await _queryContext.Product
            .AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        // Prescription-only products can only be dispensed against a linked prescription.
        var rxRequired = products.Any(p => p.RequiresPrescription);
        if (rxRequired && string.IsNullOrWhiteSpace(request.PrescriptionId))
        {
            throw new ValidationException("One or more items require a prescription. Link a prescription to complete this sale.");
        }

        var batchEnabled = await _businessProfileService.HasCapabilityAsync(TenantCapability.BatchExpiry, cancellationToken);

        // 1) Sales order header + lines.
        var subTotal = request.Lines.Sum(l => (l.UnitPrice * l.Quantity)).ToMoney();

        var salesOrder = new SalesOrder
        {
            CreatedById = request.CreatedById,
            Number = _numberSequenceService.GenerateNumber(nameof(SalesOrder), "", "SO"),
            OrderDate = DateTime.UtcNow,
            OrderStatus = SalesOrderStatus.Confirmed,
            CustomerId = string.IsNullOrWhiteSpace(request.CustomerId) ? null : request.CustomerId,
            PrescriptionId = string.IsNullOrWhiteSpace(request.PrescriptionId) ? null : request.PrescriptionId,
            SubTotalAmount = subTotal,
            DiscountAmount = 0,
            BeforeTaxAmount = subTotal,
            TaxAmount = 0,
            AfterTaxAmount = subTotal
        };

        await _salesOrderRepository.CreateAsync(salesOrder, cancellationToken);

        foreach (var line in request.Lines)
        {
            var lineTotal = (line.UnitPrice * line.Quantity).ToMoney();
            await _salesOrderItemRepository.CreateAsync(new SalesOrderItem
            {
                CreatedById = request.CreatedById,
                SalesOrderId = salesOrder.Id,
                ProductId = line.ProductId,
                UnitPrice = line.UnitPrice.ToMoney(),
                CommissionRate = 0,
                Quantity = line.Quantity,
                Total = lineTotal
            }, cancellationToken);
        }

        await _unitOfWork.SaveAsync(cancellationToken);

        // 2) Delivery order that moves the stock out (confirmed).
        var deliveryOrder = new DeliveryOrder
        {
            CreatedById = request.CreatedById,
            Number = _numberSequenceService.GenerateNumber(nameof(DeliveryOrder), "", "DO"),
            DeliveryDate = DateTime.UtcNow,
            Status = DeliveryOrderStatus.Confirmed,
            Description = $"POS sale {salesOrder.Number}",
            SalesOrderId = salesOrder.Id
        };

        await _deliveryOrderRepository.CreateAsync(deliveryOrder, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);

        // 3) One or more OUT movements per line (FEFO-split for batch-tracked products).
        foreach (var line in request.Lines)
        {
            foreach (var allocation in await ResolveAllocationsAsync(request.WarehouseId, line, batchEnabled, cancellationToken))
            {
                await _inventoryTransactionService.DeliveryOrderCreateInvenTrans(
                    deliveryOrder.Id,
                    request.WarehouseId,
                    line.ProductId,
                    allocation.Quantity,
                    request.CreatedById,
                    cancellationToken,
                    allocation.ProductBatchId);
            }
        }

        // 4) Record the tender as a received payment against the sales order.
        if (request.AmountPaid > 0)
        {
            await _sender.Send(new CreatePaymentRequest
            {
                ModuleName = nameof(SalesOrder),
                ModuleId = salesOrder.Id,
                PaymentDate = DateTime.UtcNow,
                Amount = request.AmountPaid,
                PaymentMethodId = request.PaymentMethodId,
                CreatedById = request.CreatedById
            }, cancellationToken);
        }

        return new CreatePosSaleResult
        {
            SalesOrderId = salesOrder.Id,
            SalesOrderNumber = salesOrder.Number,
            Total = subTotal,
            AmountPaid = request.AmountPaid
        };
    }

    private async Task<List<BatchAllocation>> ResolveAllocationsAsync(
        string? warehouseId,
        PosSaleLineDto line,
        bool batchEnabled,
        CancellationToken cancellationToken)
    {
        if (!batchEnabled)
        {
            return SingleAllocation(line, null);
        }

        // An explicit batch choice is validated and used as-is.
        if (!string.IsNullOrWhiteSpace(line.ProductBatchId))
        {
            await _batchAllocationService.ValidateBatchForOutAsync(
                warehouseId, line.ProductId, line.ProductBatchId, line.Quantity, cancellationToken);
            return SingleAllocation(line, line.ProductBatchId);
        }

        // Products that have batches are dispensed FEFO; products without any batch move as plain stock.
        var hasBatches = await _queryContext.ProductBatch
            .AsNoTracking()
            .ApplyIsDeletedFilter(false)
            .AnyAsync(x => x.ProductId == line.ProductId, cancellationToken);

        if (!hasBatches)
        {
            return SingleAllocation(line, null);
        }

        return await _batchAllocationService.AllocateFefoAsync(
            warehouseId, line.ProductId, line.Quantity, cancellationToken);
    }

    private static List<BatchAllocation> SingleAllocation(PosSaleLineDto line, string? batchId)
    {
        return new List<BatchAllocation>
        {
            new BatchAllocation { ProductBatchId = batchId, Quantity = line.Quantity }
        };
    }
}
