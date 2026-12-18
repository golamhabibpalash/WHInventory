using Application.Common.Repositories;
using Application.Common.Tenancy;
using Domain.Common;
using Domain.Entities;
using Infrastructure.DataAccessManager.EFCore.Configurations;
using Infrastructure.SecurityManager.AspNetIdentity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace Infrastructure.DataAccessManager.EFCore.Contexts;


public class DataContext : IdentityDbContext<ApplicationUser>, IEntityDbSet
{
    private readonly ITenantContext _tenantContext;

    public DataContext(DbContextOptions<DataContext> options, ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    /// <summary>
    /// Referenced by the global query filters below. EF Core turns DbContext member accesses
    /// inside a filter into query parameters, so this is re-read on every query rather than
    /// baked into the cached model.
    /// </summary>
    public string? CurrentTenantId => _tenantContext.TenantId;

    public bool IsRootScope => _tenantContext.IsRoot;

    public DbSet<Tenant> Tenant { get; set; }
    public DbSet<Token> Token { get; set; }
    public DbSet<Todo> Todo { get; set; }
    public DbSet<TodoItem> TodoItem { get; set; }
    public DbSet<Company> Company { get; set; }
    public DbSet<FileImage> FileImage { get; set; }
    public DbSet<FileDocument> FileDocument { get; set; }


    public DbSet<NumberSequence> NumberSequence { get; set; }
    public DbSet<CustomerGroup> CustomerGroup { get; set; }
    public DbSet<CustomerCategory> CustomerCategory { get; set; }
    public DbSet<VendorGroup> VendorGroup { get; set; }
    public DbSet<VendorCategory> VendorCategory { get; set; }
    public DbSet<Warehouse> Warehouse { get; set; }
    public DbSet<Customer> Customer { get; set; }
    public DbSet<Vendor> Vendor { get; set; }
    public DbSet<UnitMeasure> UnitMeasure { get; set; }
    public DbSet<ProductGroup> ProductGroup { get; set; }
    public DbSet<Brand> Brand { get; set; }
    public DbSet<Product> Product { get; set; }
    public DbSet<ProductBatch> ProductBatch { get; set; }
    public DbSet<CustomerContact> CustomerContact { get; set; }
    public DbSet<VendorContact> VendorContact { get; set; }
    public DbSet<Tax> Tax { get; set; }
    public DbSet<SalesOrder> SalesOrder { get; set; }
    public DbSet<SalesOrderItem> SalesOrderItem { get; set; }
    public DbSet<Prescription> Prescription { get; set; }
    public DbSet<PrescriptionItem> PrescriptionItem { get; set; }
    public DbSet<PurchaseOrder> PurchaseOrder { get; set; }
    public DbSet<PurchaseOrderItem> PurchaseOrderItem { get; set; }
    public DbSet<InventoryTransaction> InventoryTransaction { get; set; }
    public DbSet<DeliveryOrder> DeliveryOrder { get; set; }
    public DbSet<GoodsReceive> GoodsReceive { get; set; }
    public DbSet<SalesReturn> SalesReturn { get; set; }
    public DbSet<PurchaseReturn> PurchaseReturn { get; set; }
    public DbSet<TransferIn> TransferIn { get; set; }
    public DbSet<TransferOut> TransferOut { get; set; }
    public DbSet<StockCount> StockCount { get; set; }
    public DbSet<NegativeAdjustment> NegativeAdjustment { get; set; }
    public DbSet<PositiveAdjustment> PositiveAdjustment { get; set; }
    public DbSet<Scrapping> Scrapping { get; set; }
    public DbSet<NavigationMenuSortOrder> NavigationMenuSortOrder { get; set; }
    public DbSet<AuditLog> AuditLog { get; set; }
    public DbSet<UserActivityLog> UserActivityLog { get; set; }
    public DbSet<PricePolicy> PricePolicy { get; set; }
    public DbSet<ProductPrice> ProductPrice { get; set; }
    public DbSet<QuantityBreak> QuantityBreak { get; set; }
    public DbSet<Promotion> Promotion { get; set; }
    public DbSet<PriceHistory> PriceHistory { get; set; }
    public DbSet<PaymentMethod> PaymentMethod { get; set; }
    public DbSet<Payment> Payment { get; set; }
    public DbSet<QuickShortcut> QuickShortcut { get; set; }
    public DbSet<Ticket> Ticket { get; set; }
    public DbSet<TicketComment> TicketComment { get; set; }
    public DbSet<TicketHistory> TicketHistory { get; set; }
    public DbSet<TicketCategory> TicketCategory { get; set; }
    public DbSet<TicketPriority> TicketPriority { get; set; }
    public DbSet<TicketTag> TicketTag { get; set; }
    public DbSet<TicketTagMap> TicketTagMap { get; set; }
    public DbSet<Notification> Notification { get; set; }
    public DbSet<SubscriptionPlan> SubscriptionPlan { get; set; }
    public DbSet<TenantSubscription> TenantSubscription { get; set; }
    public DbSet<SubscriptionChangeRequest> SubscriptionChangeRequest { get; set; }

    /// <summary>
    /// Stamps the ambient tenant onto new rows. Lives on the base context so that every writer
    /// is covered — CommandContext, the seeders, and services such as SecurityService that hold
    /// a plain DataContext. Without it those writes land with a null TenantId and the tenant
    /// query filter then hides the row from the very tenant that created it.
    /// </summary>
    protected void StampTenant()
    {
        var tenantId = CurrentTenantId;
        if (string.IsNullOrEmpty(tenantId)) return;

        // Materialised up front so the assignment below cannot disturb the lazy enumeration.
        var pending = ChangeTracker.Entries<IHasTenant>()
            .Where(entry =>
                entry.State == EntityState.Added &&
                entry.Entity is not Domain.Entities.Tenant &&
                string.IsNullOrEmpty(entry.Entity.TenantId))
            .ToList();

        foreach (var entry in pending)
        {
            entry.Entity.TenantId = tenantId;
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampTenant();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        StampTenant();
        return base.SaveChanges();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("core");

        modelBuilder.Entity<ApplicationUser>().ToTable("AspNetUsers", "auth");
        modelBuilder.Entity<IdentityRole>().ToTable("AspNetRoles", "auth");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("AspNetUserRoles", "auth");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("AspNetUserClaims", "auth");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("AspNetRoleClaims", "auth");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("AspNetUserLogins", "auth");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("AspNetUserTokens", "auth");

        modelBuilder.ApplyConfiguration(new ApplicationUserConfiguration());
        modelBuilder.ApplyConfiguration(new TenantConfiguration());
        modelBuilder.ApplyConfiguration(new TokenConfiguration());
        modelBuilder.ApplyConfiguration(new TodoConfiguration());
        modelBuilder.ApplyConfiguration(new TodoItemConfiguration());
        modelBuilder.ApplyConfiguration(new CompanyConfiguration());
        modelBuilder.ApplyConfiguration(new FileImageConfiguration());
        modelBuilder.ApplyConfiguration(new FileDocumentConfiguration());


        modelBuilder.ApplyConfiguration(new NumberSequenceConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerGroupConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new VendorGroupConfiguration());
        modelBuilder.ApplyConfiguration(new VendorCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new WarehouseConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new VendorConfiguration());
        modelBuilder.ApplyConfiguration(new UnitMeasureConfiguration());
        modelBuilder.ApplyConfiguration(new ProductGroupConfiguration());
        modelBuilder.ApplyConfiguration(new BrandConfiguration());
        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new ProductBatchConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerContactConfiguration());
        modelBuilder.ApplyConfiguration(new VendorContactConfiguration());
        modelBuilder.ApplyConfiguration(new TaxConfiguration());
        modelBuilder.ApplyConfiguration(new SalesOrderConfiguration());
        modelBuilder.ApplyConfiguration(new SalesOrderItemConfiguration());
        modelBuilder.ApplyConfiguration(new PrescriptionConfiguration());
        modelBuilder.ApplyConfiguration(new PrescriptionItemConfiguration());
        modelBuilder.ApplyConfiguration(new PurchaseOrderConfiguration());
        modelBuilder.ApplyConfiguration(new PurchaseOrderItemConfiguration());
        modelBuilder.ApplyConfiguration(new InventoryTransactionConfiguration());
        modelBuilder.ApplyConfiguration(new DeliveryOrderConfiguration());
        modelBuilder.ApplyConfiguration(new GoodsReceiveConfiguration());
        modelBuilder.ApplyConfiguration(new SalesReturnConfiguration());
        modelBuilder.ApplyConfiguration(new PurchaseReturnConfiguration());
        modelBuilder.ApplyConfiguration(new TransferInConfiguration());
        modelBuilder.ApplyConfiguration(new TransferOutConfiguration());
        modelBuilder.ApplyConfiguration(new StockCountConfiguration());
        modelBuilder.ApplyConfiguration(new NegativeAdjustmentConfiguration());
        modelBuilder.ApplyConfiguration(new PositiveAdjustmentConfiguration());
        modelBuilder.ApplyConfiguration(new ScrappingConfiguration());
        modelBuilder.ApplyConfiguration(new NavigationMenuSortOrderConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new UserActivityLogConfiguration());
        modelBuilder.ApplyConfiguration(new PricePolicyConfiguration());
        modelBuilder.ApplyConfiguration(new ProductPriceConfiguration());
        modelBuilder.ApplyConfiguration(new QuantityBreakConfiguration());
        modelBuilder.ApplyConfiguration(new PromotionConfiguration());
        modelBuilder.ApplyConfiguration(new PriceHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentMethodConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentConfiguration());
        modelBuilder.ApplyConfiguration(new QuickShortcutConfiguration());
        modelBuilder.ApplyConfiguration(new TicketConfiguration());
        modelBuilder.ApplyConfiguration(new TicketCommentConfiguration());
        modelBuilder.ApplyConfiguration(new TicketHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new TicketCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new TicketPriorityConfiguration());
        modelBuilder.ApplyConfiguration(new TicketTagConfiguration());
        modelBuilder.ApplyConfiguration(new TicketTagMapConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new SubscriptionPlanConfiguration());
        modelBuilder.ApplyConfiguration(new TenantSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new SubscriptionChangeRequestConfiguration());

        ApplyTenantFilters(modelBuilder);
    }

    private static readonly MethodInfo _tenantFilterMethod = typeof(DataContext)
        .GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        // Global entities visible to all tenants — no tenant query filter applied.
        var globalTypes = new HashSet<Type>
        {
            typeof(TicketCategory),
            typeof(TicketPriority),
            // Platform-wide subscription catalogue: every tenant reads it to see what plans exist,
            // only platform (root) scope writes it.
            typeof(SubscriptionPlan),
        };

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.BaseType != null) continue;
            if (entityType.ClrType == typeof(Tenant)) continue;
            if (globalTypes.Contains(entityType.ClrType)) continue;
            if (!typeof(IHasTenant).IsAssignableFrom(entityType.ClrType)) continue;

            _tenantFilterMethod
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(this, new object[] { modelBuilder });
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : class, IHasTenant
    {
        // The CurrentTenantId != null test matters: without it an unresolved request compiles to
        // "TenantId IS NULL" and would expose every un-stamped row instead of nothing.
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => IsRootScope || (CurrentTenantId != null && e.TenantId == CurrentTenantId));
    }

}


