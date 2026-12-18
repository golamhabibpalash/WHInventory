using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Repositories;


public interface IEntityDbSet
{
    DbSet<Tenant> Tenant { get; set; }
    DbSet<Token> Token { get; set; }
    DbSet<Todo> Todo { get; set; }
    DbSet<TodoItem> TodoItem { get; set; }
    DbSet<Company> Company { get; set; }
    DbSet<FileImage> FileImage { get; set; }
    DbSet<FileDocument> FileDocument { get; set; }

    DbSet<NumberSequence> NumberSequence { get; set; }
    DbSet<CustomerGroup> CustomerGroup { get; set; }
    DbSet<CustomerCategory> CustomerCategory { get; set; }
    DbSet<VendorGroup> VendorGroup { get; set; }
    DbSet<VendorCategory> VendorCategory { get; set; }
    DbSet<Warehouse> Warehouse { get; set; }
    DbSet<Customer> Customer { get; set; }
    DbSet<Vendor> Vendor { get; set; }
    DbSet<UnitMeasure> UnitMeasure { get; set; }
    DbSet<ProductGroup> ProductGroup { get; set; }
    DbSet<Brand> Brand { get; set; }
    DbSet<Product> Product { get; set; }
    DbSet<ProductBatch> ProductBatch { get; set; }
    DbSet<CustomerContact> CustomerContact { get; set; }
    DbSet<VendorContact> VendorContact { get; set; }
    DbSet<Tax> Tax { get; set; }
    DbSet<SalesOrder> SalesOrder { get; set; }
    DbSet<SalesOrderItem> SalesOrderItem { get; set; }
    DbSet<Prescription> Prescription { get; set; }
    DbSet<PrescriptionItem> PrescriptionItem { get; set; }
    DbSet<PurchaseOrder> PurchaseOrder { get; set; }
    DbSet<PurchaseOrderItem> PurchaseOrderItem { get; set; }
    DbSet<InventoryTransaction> InventoryTransaction { get; set; }
    DbSet<DeliveryOrder> DeliveryOrder { get; set; }
    DbSet<GoodsReceive> GoodsReceive { get; set; }
    DbSet<SalesReturn> SalesReturn { get; set; }
    DbSet<PurchaseReturn> PurchaseReturn { get; set; }
    DbSet<TransferIn> TransferIn { get; set; }
    DbSet<TransferOut> TransferOut { get; set; }
    DbSet<StockCount> StockCount { get; set; }
    DbSet<NegativeAdjustment> NegativeAdjustment { get; set; }
    DbSet<PositiveAdjustment> PositiveAdjustment { get; set; }
    DbSet<Scrapping> Scrapping { get; set; }
    DbSet<NavigationMenuSortOrder> NavigationMenuSortOrder { get; set; }
    DbSet<AuditLog> AuditLog { get; set; }
    DbSet<UserActivityLog> UserActivityLog { get; set; }
    DbSet<PricePolicy> PricePolicy { get; set; }
    DbSet<ProductPrice> ProductPrice { get; set; }
    DbSet<QuantityBreak> QuantityBreak { get; set; }
    DbSet<Promotion> Promotion { get; set; }
    DbSet<PriceHistory> PriceHistory { get; set; }
    DbSet<PaymentMethod> PaymentMethod { get; set; }
    DbSet<Payment> Payment { get; set; }
    DbSet<QuickShortcut> QuickShortcut { get; set; }
    DbSet<Ticket> Ticket { get; set; }
    DbSet<TicketComment> TicketComment { get; set; }
    DbSet<TicketHistory> TicketHistory { get; set; }
    DbSet<TicketCategory> TicketCategory { get; set; }
    DbSet<TicketPriority> TicketPriority { get; set; }
    DbSet<TicketTag> TicketTag { get; set; }
    DbSet<TicketTagMap> TicketTagMap { get; set; }
    DbSet<Notification> Notification { get; set; }
    DbSet<SubscriptionPlan> SubscriptionPlan { get; set; }
    DbSet<TenantSubscription> TenantSubscription { get; set; }
    DbSet<SubscriptionChangeRequest> SubscriptionChangeRequest { get; set; }
}

