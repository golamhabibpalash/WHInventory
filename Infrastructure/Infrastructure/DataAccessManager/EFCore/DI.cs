using Application.Common.CQS.Commands;
using Application.Common.CQS.Queries;
using Application.Common.Repositories;
using Application.Common.Tenancy;
using Infrastructure.DataAccessManager.EFCore.Contexts;
using Infrastructure.DataAccessManager.EFCore.Repositories;
using Infrastructure.DataAccessManager.EFCore.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace Infrastructure.DataAccessManager.EFCore;



public static class DI
{
    public static IServiceCollection RegisterDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var databaseProvider = configuration["DatabaseProvider"];

        // Register Context
        switch (databaseProvider)
        {
            //case "MySql":
            //    services.AddDbContext<DataContext>(options =>
            //        options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)))
            //        .LogTo(Log.Information, LogLevel.Information)
            //        .EnableSensitiveDataLogging()
            //    );
            //    services.AddDbContext<CommandContext>(options =>
            //        options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)))
            //        .LogTo(Log.Information, LogLevel.Information)
            //        .EnableSensitiveDataLogging()
            //    );
            //    services.AddDbContext<QueryContext>(options =>
            //        options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)))
            //        .LogTo(Log.Information, LogLevel.Information)
            //        .EnableSensitiveDataLogging()
            //    );
            //    break;

            case "PostgreSQL":
                services.AddDbContext<DataContext>(options =>
                    options.UseNpgsql(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                services.AddDbContext<CommandContext>(options =>
                    options.UseNpgsql(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                services.AddDbContext<QueryContext>(options =>
                    options.UseNpgsql(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                break;

            case "SqlServer":
            default:
                services.AddDbContext<DataContext>(options =>
                    options.UseSqlServer(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                services.AddDbContext<CommandContext>(options =>
                    options.UseSqlServer(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                services.AddDbContext<QueryContext>(options =>
                    options.UseSqlServer(connectionString)
                    .LogTo(Log.Information, LogLevel.Information)
                    .EnableSensitiveDataLogging()
                );
                break;
        }


        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<ICommandContext, CommandContext>();
        services.AddScoped<IQueryContext, QueryContext>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped(typeof(ICommandRepository<>), typeof(CommandRepository<>));


        return services;
    }

    public static IHost CreateDatabase(this IHost host)
    {
        using var scope = host.Services.CreateScope();
        var serviceProvider = scope.ServiceProvider;

        var dataContext = serviceProvider.GetRequiredService<DataContext>();

        if (dataContext.Database.IsNpgsql())
            MigratePublicSchemaToNamedSchemas(dataContext);

        dataContext.Database.EnsureCreated();

        EnsureMissingTables(dataContext);

        EnsureTenantSchema(dataContext);

        return host;
    }

    // Adds the tenant discriminator to every pre-existing table and adopts all legacy rows into
    // the default tenant. Idempotent, and a no-op on a database EnsureCreated just built.
    private static void EnsureTenantSchema(DataContext dataContext)
    {
        if (!dataContext.Database.IsNpgsql())
        {
            Log.Warning(
                "Tenant schema bootstrap only supports PostgreSQL. " +
                "On SQL Server the TenantId columns must be added manually before running multi-tenant.");
            return;
        }

        dataContext.Database.ExecuteSqlRaw(@"
            CREATE TABLE IF NOT EXISTS core.""Tenant"" (
                ""Id""           varchar(50)  NOT NULL PRIMARY KEY,
                ""Name""         varchar(255) NULL,
                ""Slug""         varchar(50)  NOT NULL,
                ""IsActive""     boolean      NOT NULL DEFAULT TRUE,
                ""BusinessType"" int          NOT NULL DEFAULT 0,
                ""IsDeleted""    boolean      NOT NULL DEFAULT FALSE,
                ""CreatedAtUtc"" timestamp    NULL,
                ""CreatedById""  varchar(450) NULL,
                ""UpdatedAtUtc"" timestamp    NULL,
                ""UpdatedById""  varchar(450) NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Tenant_Slug"" ON core.""Tenant"" (""Slug"");
            CREATE INDEX IF NOT EXISTS ""IX_Tenant_IsDeleted"" ON core.""Tenant"" (""IsDeleted"");
        ");

        // Every core table except the tenant registry itself gets the discriminator.
        dataContext.Database.ExecuteSqlRaw(@"
            DO $$
            DECLARE t record;
            BEGIN
                FOR t IN
                    SELECT table_name FROM information_schema.tables
                    WHERE table_schema = 'core'
                      AND table_type = 'BASE TABLE'
                      AND table_name <> 'Tenant'
                LOOP
                    EXECUTE format(
                        'ALTER TABLE core.%I ADD COLUMN IF NOT EXISTS ""TenantId"" varchar(50) NULL',
                        t.table_name);
                    EXECUTE format(
                        'CREATE INDEX IF NOT EXISTS %I ON core.%I (""TenantId"")',
                        'IX_' || t.table_name || '_TenantId', t.table_name);
                END LOOP;
            END $$;
        ");

        dataContext.Database.ExecuteSqlRaw(@"
            ALTER TABLE auth.""AspNetUsers"" ADD COLUMN IF NOT EXISTS ""TenantId"" varchar(50) NULL;
            CREATE INDEX IF NOT EXISTS ""IX_AspNetUsers_TenantId"" ON auth.""AspNetUsers"" (""TenantId"");
        ");

        // Name uniqueness is per tenant, not global.
        dataContext.Database.ExecuteSqlRaw(@"
            DROP INDEX IF EXISTS core.""IX_Brand_Name"";
            DROP INDEX IF EXISTS core.""IX_UnitMeasure_Name"";
            CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Brand_TenantId_Name""
                ON core.""Brand"" (""TenantId"", ""Name"");
            CREATE UNIQUE INDEX IF NOT EXISTS ""IX_UnitMeasure_TenantId_Name""
                ON core.""UnitMeasure"" (""TenantId"", ""Name"");
            CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NumberSequence_TenantId_EntityName_Prefix_Suffix""
                ON core.""NumberSequence"" (""TenantId"", ""EntityName"", ""Prefix"", ""Suffix"");
        ");

        BackfillDefaultTenant(dataContext);
    }

    // Adopts rows written before multi-tenancy. Runs only while un-tenanted rows exist, so it
    // costs one cheap check per startup once the upgrade has happened.
    private static void BackfillDefaultTenant(DataContext dataContext)
    {
        dataContext.Database.ExecuteSqlRaw(@"
            INSERT INTO core.""Tenant"" (""Id"", ""Name"", ""Slug"", ""IsActive"", ""IsDeleted"", ""CreatedAtUtc"")
            VALUES ({0}, {1}, {2}, TRUE, FALSE, NOW() AT TIME ZONE 'utc')
            ON CONFLICT (""Id"") DO NOTHING;
        ", TenantDefaults.DefaultTenantId, TenantDefaults.DefaultTenantName, TenantDefaults.DefaultTenantSlug);

        // A DO block is an opaque string literal to the server, so query parameters cannot reach
        // inside it. The value interpolated here is a compile-time constant, never user input.
        dataContext.Database.ExecuteSqlRaw($@"
            DO $$
            DECLARE t record;
            BEGIN
                FOR t IN
                    SELECT table_name FROM information_schema.tables
                    WHERE table_schema = 'core'
                      AND table_type = 'BASE TABLE'
                      AND table_name <> 'Tenant'
                LOOP
                    EXECUTE format(
                        'UPDATE core.%I SET ""TenantId"" = %L WHERE ""TenantId"" IS NULL',
                        t.table_name, '{TenantDefaults.DefaultTenantId}');
                END LOOP;
            END $$;
        ");

        dataContext.Database.ExecuteSqlRaw(@"
            UPDATE auth.""AspNetUsers"" SET ""TenantId"" = {0} WHERE ""TenantId"" IS NULL;
        ", TenantDefaults.DefaultTenantId);
    }

    // Runs before EnsureCreated so databases created before the core/auth schema split
    // are transparently moved without requiring a manual drop.
    private static void MigratePublicSchemaToNamedSchemas(DataContext dataContext)
    {
        dataContext.Database.ExecuteSqlRaw(@"
            CREATE SCHEMA IF NOT EXISTS core;
            CREATE SCHEMA IF NOT EXISTS auth;
        ");

        dataContext.Database.ExecuteSqlRaw(@"
            DO $$
            DECLARE t TEXT;
            BEGIN
                FOREACH t IN ARRAY ARRAY[
                    'AspNetUsers','AspNetRoles','AspNetUserRoles',
                    'AspNetUserClaims','AspNetRoleClaims','AspNetUserLogins','AspNetUserTokens'
                ] LOOP
                    IF EXISTS (
                        SELECT 1 FROM information_schema.tables
                        WHERE table_schema = 'public' AND table_name = t
                    ) THEN
                        EXECUTE format('ALTER TABLE public.%I SET SCHEMA auth', t);
                    END IF;
                END LOOP;
            END $$;
        ");

        dataContext.Database.ExecuteSqlRaw(@"
            DO $$
            DECLARE t TEXT;
            BEGIN
                FOREACH t IN ARRAY ARRAY[
                    'Token','Todo','TodoItem','Company','FileImage','FileDocument',
                    'NumberSequence','CustomerGroup','CustomerCategory','VendorGroup',
                    'VendorCategory','Warehouse','Customer','Vendor','UnitMeasure',
                    'ProductGroup','Brand','Product','CustomerContact','VendorContact',
                    'Tax','SalesOrder','SalesOrderItem','PurchaseOrder','PurchaseOrderItem',
                    'InventoryTransaction','DeliveryOrder','GoodsReceive','SalesReturn',
                    'PurchaseReturn','TransferIn','TransferOut','StockCount',
                    'NegativeAdjustment','PositiveAdjustment','Scrapping',
                    'NavigationMenuSortOrder','AuditLog','UserActivityLog'
                ] LOOP
                    IF EXISTS (
                        SELECT 1 FROM information_schema.tables
                        WHERE table_schema = 'public' AND table_name = t
                    ) THEN
                        EXECUTE format('ALTER TABLE public.%I SET SCHEMA core', t);
                    END IF;
                END LOOP;
            END $$;
        ");
    }

    private static void EnsureMissingTables(DataContext dataContext)
    {
        var isPostgres = dataContext.Database.IsNpgsql();

        if (isPostgres)
        {
            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Tenant"" ADD COLUMN IF NOT EXISTS ""BusinessType"" int NOT NULL DEFAULT 0;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""ProductBatch"" (
                    ""Id""              varchar(50)   NOT NULL PRIMARY KEY,
                    ""ProductId""       varchar(50)   NULL,
                    ""BatchNumber""     varchar(50)   NULL,
                    ""ExpiryDate""      timestamp     NULL,
                    ""ManufactureDate"" timestamp     NULL,
                    ""Notes""           varchar(4000) NULL,
                    ""TenantId""        varchar(50)   NULL,
                    ""IsDeleted""       boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""    timestamp     NULL,
                    ""CreatedById""     varchar(450)  NULL,
                    ""UpdatedAtUtc""    timestamp     NULL,
                    ""UpdatedById""     varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_ProductBatch_IsDeleted""  ON core.""ProductBatch"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductBatch_TenantId""   ON core.""ProductBatch"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductBatch_ProductId""  ON core.""ProductBatch"" (""ProductId"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductBatch_ExpiryDate"" ON core.""ProductBatch"" (""ExpiryDate"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductBatch_TenantId_ProductId_BatchNumber""
                    ON core.""ProductBatch"" (""TenantId"", ""ProductId"", ""BatchNumber"");
                ALTER TABLE core.""ProductBatch"" DROP CONSTRAINT IF EXISTS ""FK_ProductBatch_Product_ProductId"";
                ALTER TABLE core.""ProductBatch"" ADD CONSTRAINT ""FK_ProductBatch_Product_ProductId""
                    FOREIGN KEY (""ProductId"") REFERENCES core.""Product"" (""Id"") ON DELETE RESTRICT;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""GenericName""        varchar(255)  NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""Strength""           varchar(100)  NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""DosageForm""         varchar(100)  NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""DrugSchedule""       varchar(100)  NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""StorageConditions""  varchar(4000) NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""RequiresPrescription"" boolean     NOT NULL DEFAULT FALSE;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""InventoryTransaction"" ADD COLUMN IF NOT EXISTS ""ProductBatchId"" varchar(50) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_InventoryTransaction_ProductBatchId""
                    ON core.""InventoryTransaction"" (""ProductBatchId"");
                ALTER TABLE core.""InventoryTransaction"" DROP CONSTRAINT IF EXISTS ""FK_InventoryTransaction_ProductBatch_ProductBatchId"";
                ALTER TABLE core.""InventoryTransaction"" ADD CONSTRAINT ""FK_InventoryTransaction_ProductBatch_ProductBatchId""
                    FOREIGN KEY (""ProductBatchId"") REFERENCES core.""ProductBatch"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""Prescription"" (
                    ""Id""               varchar(50)   NOT NULL PRIMARY KEY,
                    ""Number""           varchar(50)   NULL,
                    ""PrescriptionDate"" timestamp     NULL,
                    ""Status""           int           NOT NULL DEFAULT 0,
                    ""PatientName""      varchar(255)  NULL,
                    ""PatientPhone""     varchar(50)   NULL,
                    ""PatientAge""       int           NULL,
                    ""DoctorName""       varchar(255)  NULL,
                    ""DoctorRegNo""      varchar(100)  NULL,
                    ""CustomerId""       varchar(50)   NULL,
                    ""Notes""            varchar(4000) NULL,
                    ""TenantId""         varchar(50)   NULL,
                    ""IsDeleted""        boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""     timestamp     NULL,
                    ""CreatedById""      varchar(450)  NULL,
                    ""UpdatedAtUtc""     timestamp     NULL,
                    ""UpdatedById""      varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_Prescription_IsDeleted""  ON core.""Prescription"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_Prescription_TenantId""   ON core.""Prescription"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_Prescription_Number""     ON core.""Prescription"" (""Number"");
                CREATE INDEX IF NOT EXISTS ""IX_Prescription_CustomerId"" ON core.""Prescription"" (""CustomerId"");
                CREATE INDEX IF NOT EXISTS ""IX_Prescription_Status""     ON core.""Prescription"" (""Status"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""PrescriptionItem"" (
                    ""Id""             varchar(50)   NOT NULL PRIMARY KEY,
                    ""PrescriptionId"" varchar(50)   NULL,
                    ""ProductId""      varchar(50)   NULL,
                    ""Dosage""         varchar(100)  NULL,
                    ""Quantity""       float8        NULL,
                    ""Instructions""   varchar(4000) NULL,
                    ""TenantId""       varchar(50)   NULL,
                    ""IsDeleted""      boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""   timestamp     NULL,
                    ""CreatedById""    varchar(450)  NULL,
                    ""UpdatedAtUtc""   timestamp     NULL,
                    ""UpdatedById""    varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_PrescriptionItem_IsDeleted""      ON core.""PrescriptionItem"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_PrescriptionItem_TenantId""       ON core.""PrescriptionItem"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_PrescriptionItem_PrescriptionId"" ON core.""PrescriptionItem"" (""PrescriptionId"");
                CREATE INDEX IF NOT EXISTS ""IX_PrescriptionItem_ProductId""      ON core.""PrescriptionItem"" (""ProductId"");
                ALTER TABLE core.""PrescriptionItem"" DROP CONSTRAINT IF EXISTS ""FK_PrescriptionItem_Prescription_PrescriptionId"";
                ALTER TABLE core.""PrescriptionItem"" ADD CONSTRAINT ""FK_PrescriptionItem_Prescription_PrescriptionId""
                    FOREIGN KEY (""PrescriptionId"") REFERENCES core.""Prescription"" (""Id"") ON DELETE CASCADE;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""SalesOrder"" ADD COLUMN IF NOT EXISTS ""PrescriptionId"" varchar(50) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_SalesOrder_PrescriptionId"" ON core.""SalesOrder"" (""PrescriptionId"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Company"" ADD COLUMN IF NOT EXISTS ""LogoName"" varchar(500) NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""ImageName"" varchar(255) NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""IsWarrantyApplicable"" boolean NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""Barcode"" varchar(100) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_Product_Barcode""
                    ON core.""Product"" (""Barcode"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""ProductGroup"" ADD COLUMN IF NOT EXISTS ""ParentId"" varchar(50) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_ProductGroup_ParentId""
                    ON core.""ProductGroup"" (""ParentId"");
                ALTER TABLE core.""ProductGroup"" DROP CONSTRAINT IF EXISTS ""FK_ProductGroup_ProductGroup_ParentId"";
                ALTER TABLE core.""ProductGroup"" ADD CONSTRAINT ""FK_ProductGroup_ProductGroup_ParentId""
                    FOREIGN KEY (""ParentId"") REFERENCES core.""ProductGroup"" (""Id"") ON DELETE RESTRICT;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""Brand"" (
                    ""Id""            varchar(50)   NOT NULL PRIMARY KEY,
                    ""Name""          varchar(255)  NULL,
                    ""Number""        varchar(50)   NULL,
                    ""Description""   varchar(4000) NULL,
                    ""ImageName""     varchar(255)  NULL,
                    ""Status""        varchar(50)   NULL,
                    ""IsDeleted""     boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""  timestamp     NULL,
                    ""CreatedById""   varchar(450)  NULL,
                    ""UpdatedAtUtc""  timestamp     NULL,
                    ""UpdatedById""   varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_Brand_IsDeleted"" ON core.""Brand"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_Brand_Number"" ON core.""Brand"" (""Number"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""BrandId"" varchar(50) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_Product_BrandId""
                    ON core.""Product"" (""BrandId"");
                ALTER TABLE core.""Product"" DROP CONSTRAINT IF EXISTS ""FK_Product_Brand_BrandId"";
                ALTER TABLE core.""Product"" ADD CONSTRAINT ""FK_Product_Brand_BrandId""
                    FOREIGN KEY (""BrandId"") REFERENCES core.""Brand"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""NavigationMenuSortOrder"" (
                    ""Id""            varchar(50)  NOT NULL PRIMARY KEY,
                    ""IsDeleted""     boolean      NOT NULL DEFAULT false,
                    ""CreatedAtUtc""  timestamp    NULL,
                    ""CreatedById""   varchar(450) NULL,
                    ""UpdatedAtUtc""  timestamp    NULL,
                    ""UpdatedById""   varchar(450) NULL,
                    ""UserId""        varchar(450) NULL,
                    ""SortOrderJson"" text         NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_NavigationMenuSortOrder_UserId""
                    ON core.""NavigationMenuSortOrder"" (""UserId"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""AuditLog"" (
                    ""Id""            varchar(50)   NOT NULL PRIMARY KEY,
                    ""EntityType""    varchar(255)  NULL,
                    ""EntityId""      varchar(50)   NULL,
                    ""OperationType"" varchar(50)   NULL,
                    ""OldValues""     text          NULL,
                    ""NewValues""     text          NULL,
                    ""UserId""        varchar(450)  NULL,
                    ""IpAddress""     varchar(50)   NULL,
                    ""CreatedAtUtc""  timestamp     NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_AuditLog_EntityType"" ON core.""AuditLog"" (""EntityType"");
                CREATE INDEX IF NOT EXISTS ""IX_AuditLog_UserId""     ON core.""AuditLog"" (""UserId"");
                CREATE INDEX IF NOT EXISTS ""IX_AuditLog_CreatedAtUtc"" ON core.""AuditLog"" (""CreatedAtUtc"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""UserActivityLog"" (
                    ""Id""           varchar(50)   NOT NULL PRIMARY KEY,
                    ""TenantId""     varchar(50)   NULL,
                    ""UserId""       varchar(450)  NULL,
                    ""UserEmail""    varchar(255)  NULL,
                    ""ActivityType"" varchar(100)  NULL,
                    ""Description""  varchar(2000) NULL,
                    ""PageUrl""      varchar(2000) NULL,
                    ""IpAddress""    varchar(50)   NULL,
                    ""UserAgent""    varchar(500)  NULL,
                    ""CreatedAtUtc"" timestamp     NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_UserActivityLog_TenantId""     ON core.""UserActivityLog"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_UserActivityLog_UserId""       ON core.""UserActivityLog"" (""UserId"");
                CREATE INDEX IF NOT EXISTS ""IX_UserActivityLog_ActivityType""  ON core.""UserActivityLog"" (""ActivityType"");
                CREATE INDEX IF NOT EXISTS ""IX_UserActivityLog_CreatedAtUtc""  ON core.""UserActivityLog"" (""CreatedAtUtc"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""WarrantyDays"" int NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""PaymentMethod"" (
                    ""Id""           varchar(50)   NOT NULL PRIMARY KEY,
                    ""Name""         varchar(255)  NULL,
                    ""Code""         varchar(50)   NULL,
                    ""Description""  varchar(4000) NULL,
                    ""SystemMethod"" boolean       NOT NULL DEFAULT FALSE,
                    ""IsActive""     boolean       NOT NULL DEFAULT TRUE,
                    ""TenantId""     varchar(50)   NULL,
                    ""IsDeleted""    boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc"" timestamp     NULL,
                    ""CreatedById""  varchar(450)  NULL,
                    ""UpdatedAtUtc"" timestamp     NULL,
                    ""UpdatedById""  varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_PaymentMethod_IsDeleted"" ON core.""PaymentMethod"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_PaymentMethod_TenantId""  ON core.""PaymentMethod"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_PaymentMethod_Name""      ON core.""PaymentMethod"" (""Name"");
                CREATE INDEX IF NOT EXISTS ""IX_PaymentMethod_Code""      ON core.""PaymentMethod"" (""Code"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""Payment"" (
                    ""Id""              varchar(50)   NOT NULL PRIMARY KEY,
                    ""Number""          varchar(50)   NULL,
                    ""ModuleName""      varchar(255)  NULL,
                    ""ModuleId""        varchar(50)   NULL,
                    ""ModuleNumber""    varchar(50)   NULL,
                    ""PaymentDate""     timestamp     NULL,
                    ""Direction""       int           NOT NULL DEFAULT 0,
                    ""Amount""          float8        NULL,
                    ""PaymentMethodId"" varchar(50)   NULL,
                    ""ReferenceNumber"" varchar(50)   NULL,
                    ""Notes""           varchar(4000) NULL,
                    ""TenantId""        varchar(50)   NULL,
                    ""IsDeleted""       boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""    timestamp     NULL,
                    ""CreatedById""     varchar(450)  NULL,
                    ""UpdatedAtUtc""    timestamp     NULL,
                    ""UpdatedById""     varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_Payment_IsDeleted""   ON core.""Payment"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_Payment_TenantId""    ON core.""Payment"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_Payment_Number""      ON core.""Payment"" (""Number"");
                CREATE INDEX IF NOT EXISTS ""IX_Payment_ModuleId""    ON core.""Payment"" (""ModuleId"");
                CREATE INDEX IF NOT EXISTS ""IX_Payment_Module""      ON core.""Payment"" (""ModuleName"", ""ModuleId"");
                CREATE INDEX IF NOT EXISTS ""IX_Payment_PaymentDate"" ON core.""Payment"" (""PaymentDate"");
                ALTER TABLE core.""Payment""
                    DROP CONSTRAINT IF EXISTS ""FK_Payment_PaymentMethod_PaymentMethodId"";
                ALTER TABLE core.""Payment""
                    ADD CONSTRAINT ""FK_Payment_PaymentMethod_PaymentMethodId""
                    FOREIGN KEY (""PaymentMethodId"") REFERENCES core.""PaymentMethod"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""MinSellingPrice"" float8 NULL;
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""MaxSellingPrice"" float8 NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Product"" ADD COLUMN IF NOT EXISTS ""IsActive"" boolean NOT NULL DEFAULT TRUE;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Company"" ADD COLUMN IF NOT EXISTS ""AllowPriceOutsideBand"" boolean NOT NULL DEFAULT FALSE;
            ");

            // AllowNegativeStock was removed — stock availability is now always enforced.
            // Drop the legacy NOT NULL column so inserts that no longer supply it succeed.
            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""Company"" DROP COLUMN IF EXISTS ""AllowNegativeStock"";
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""PricePolicy"" (
                    ""Id""            varchar(50)   NOT NULL PRIMARY KEY,
                    ""Name""          varchar(255)  NULL,
                    ""Code""          varchar(50)   NULL,
                    ""Description""   varchar(4000) NULL,
                    ""Priority""      int           NOT NULL DEFAULT 0,
                    ""IsActive""      boolean       NOT NULL DEFAULT TRUE,
                    ""EffectiveFrom"" timestamp     NULL,
                    ""EffectiveTo""   timestamp     NULL,
                    ""IsDeleted""     boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""  timestamp     NULL,
                    ""CreatedById""   varchar(450)  NULL,
                    ""UpdatedAtUtc""  timestamp     NULL,
                    ""UpdatedById""   varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_PricePolicy_IsDeleted"" ON core.""PricePolicy"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_PricePolicy_Name""      ON core.""PricePolicy"" (""Name"");
                CREATE INDEX IF NOT EXISTS ""IX_PricePolicy_Code""      ON core.""PricePolicy"" (""Code"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""ProductPrice"" (
                    ""Id""                     varchar(50)  NOT NULL PRIMARY KEY,
                    ""ProductId""              varchar(50)  NULL,
                    ""PricePolicyId""          varchar(50)  NULL,
                    ""CalculationMethod""      int          NOT NULL DEFAULT 0,
                    ""FixedPrice""             float8       NULL,
                    ""MarkupPercent""          float8       NULL,
                    ""MarkupAmount""           float8       NULL,
                    ""MarginPercent""          float8       NULL,
                    ""FormulaMultiplier""      float8       NULL,
                    ""MinimumSellingPrice""    float8       NULL,
                    ""MaximumDiscountPercent"" float8       NULL,
                    ""EffectiveFrom""          timestamp    NULL,
                    ""EffectiveTo""            timestamp    NULL,
                    ""Priority""               int          NOT NULL DEFAULT 0,
                    ""IsActive""               boolean      NOT NULL DEFAULT TRUE,
                    ""IsDeleted""              boolean      NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""           timestamp    NULL,
                    ""CreatedById""            varchar(450) NULL,
                    ""UpdatedAtUtc""           timestamp    NULL,
                    ""UpdatedById""            varchar(450) NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_ProductPrice_IsDeleted""    ON core.""ProductPrice"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductPrice_ProductId""    ON core.""ProductPrice"" (""ProductId"");
                CREATE INDEX IF NOT EXISTS ""IX_ProductPrice_PricePolicyId"" ON core.""ProductPrice"" (""PricePolicyId"");
                ALTER TABLE core.""ProductPrice""
                    DROP CONSTRAINT IF EXISTS ""FK_ProductPrice_Product_ProductId"";
                ALTER TABLE core.""ProductPrice""
                    ADD CONSTRAINT ""FK_ProductPrice_Product_ProductId""
                    FOREIGN KEY (""ProductId"") REFERENCES core.""Product"" (""Id"") ON DELETE SET NULL;
                ALTER TABLE core.""ProductPrice""
                    DROP CONSTRAINT IF EXISTS ""FK_ProductPrice_PricePolicy_PricePolicyId"";
                ALTER TABLE core.""ProductPrice""
                    ADD CONSTRAINT ""FK_ProductPrice_PricePolicy_PricePolicyId""
                    FOREIGN KEY (""PricePolicyId"") REFERENCES core.""PricePolicy"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""QuantityBreak"" (
                    ""Id""             varchar(50)  NOT NULL PRIMARY KEY,
                    ""ProductPriceId"" varchar(50)  NULL,
                    ""MinQuantity""    float8       NOT NULL DEFAULT 1,
                    ""MaxQuantity""    float8       NULL,
                    ""Price""          float8       NOT NULL DEFAULT 0,
                    ""IsDeleted""      boolean      NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""   timestamp    NULL,
                    ""CreatedById""    varchar(450) NULL,
                    ""UpdatedAtUtc""   timestamp    NULL,
                    ""UpdatedById""    varchar(450) NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_QuantityBreak_IsDeleted""    ON core.""QuantityBreak"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_QuantityBreak_ProductPriceId"" ON core.""QuantityBreak"" (""ProductPriceId"");
                ALTER TABLE core.""QuantityBreak""
                    DROP CONSTRAINT IF EXISTS ""FK_QuantityBreak_ProductPrice_ProductPriceId"";
                ALTER TABLE core.""QuantityBreak""
                    ADD CONSTRAINT ""FK_QuantityBreak_ProductPrice_ProductPriceId""
                    FOREIGN KEY (""ProductPriceId"") REFERENCES core.""ProductPrice"" (""Id"") ON DELETE CASCADE;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""Promotion"" (
                    ""Id""               varchar(50)   NOT NULL PRIMARY KEY,
                    ""Name""             varchar(255)  NULL,
                    ""Code""             varchar(50)   NULL,
                    ""Description""      varchar(4000) NULL,
                    ""ProductId""        varchar(50)   NULL,
                    ""PricePolicyId""    varchar(50)   NULL,
                    ""PromotionalPrice"" float8        NULL,
                    ""DiscountPercent""  float8        NULL,
                    ""StartDate""        timestamp     NULL,
                    ""EndDate""          timestamp     NULL,
                    ""Priority""         int           NOT NULL DEFAULT 0,
                    ""IsActive""         boolean       NOT NULL DEFAULT TRUE,
                    ""IsDeleted""        boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""     timestamp     NULL,
                    ""CreatedById""      varchar(450)  NULL,
                    ""UpdatedAtUtc""     timestamp     NULL,
                    ""UpdatedById""      varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_Promotion_IsDeleted""   ON core.""Promotion"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_Promotion_Name""         ON core.""Promotion"" (""Name"");
                CREATE INDEX IF NOT EXISTS ""IX_Promotion_Code""         ON core.""Promotion"" (""Code"");
                CREATE INDEX IF NOT EXISTS ""IX_Promotion_ProductId""    ON core.""Promotion"" (""ProductId"");
                ALTER TABLE core.""Promotion""
                    DROP CONSTRAINT IF EXISTS ""FK_Promotion_Product_ProductId"";
                ALTER TABLE core.""Promotion""
                    ADD CONSTRAINT ""FK_Promotion_Product_ProductId""
                    FOREIGN KEY (""ProductId"") REFERENCES core.""Product"" (""Id"") ON DELETE SET NULL;
                ALTER TABLE core.""Promotion""
                    DROP CONSTRAINT IF EXISTS ""FK_Promotion_PricePolicy_PricePolicyId"";
                ALTER TABLE core.""Promotion""
                    ADD CONSTRAINT ""FK_Promotion_PricePolicy_PricePolicyId""
                    FOREIGN KEY (""PricePolicyId"") REFERENCES core.""PricePolicy"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""PriceHistory"" (
                    ""Id""             varchar(50)   NOT NULL PRIMARY KEY,
                    ""ProductPriceId"" varchar(50)   NULL,
                    ""PreviousPrice""  float8        NULL,
                    ""NewPrice""       float8        NULL,
                    ""ChangedById""    varchar(450)  NULL,
                    ""ChangedDate""    timestamp     NOT NULL DEFAULT NOW(),
                    ""ChangeReason""   varchar(4000) NULL,
                    ""IsDeleted""      boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""   timestamp     NULL,
                    ""CreatedById""    varchar(450)  NULL,
                    ""UpdatedAtUtc""   timestamp     NULL,
                    ""UpdatedById""    varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_PriceHistory_IsDeleted""    ON core.""PriceHistory"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_PriceHistory_ProductPriceId"" ON core.""PriceHistory"" (""ProductPriceId"");
                CREATE INDEX IF NOT EXISTS ""IX_PriceHistory_ChangedDate""   ON core.""PriceHistory"" (""ChangedDate"");
                ALTER TABLE core.""PriceHistory""
                    DROP CONSTRAINT IF EXISTS ""FK_PriceHistory_ProductPrice_ProductPriceId"";
                ALTER TABLE core.""PriceHistory""
                    ADD CONSTRAINT ""FK_PriceHistory_ProductPrice_ProductPriceId""
                    FOREIGN KEY (""ProductPriceId"") REFERENCES core.""ProductPrice"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""CustomerGroup"" ADD COLUMN IF NOT EXISTS ""PricePolicyId"" varchar(50) NULL;
                CREATE INDEX IF NOT EXISTS ""IX_CustomerGroup_PricePolicyId""
                    ON core.""CustomerGroup"" (""PricePolicyId"");
                ALTER TABLE core.""CustomerGroup""
                    DROP CONSTRAINT IF EXISTS ""FK_CustomerGroup_PricePolicy_PricePolicyId"";
                ALTER TABLE core.""CustomerGroup""
                    ADD CONSTRAINT ""FK_CustomerGroup_PricePolicy_PricePolicyId""
                    FOREIGN KEY (""PricePolicyId"") REFERENCES core.""PricePolicy"" (""Id"") ON DELETE SET NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                ALTER TABLE core.""PurchaseOrder"" ADD COLUMN IF NOT EXISTS ""ReferenceNumber"" varchar(50) NULL;
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""SubscriptionPlan"" (
                    ""Id""              varchar(50)   NOT NULL PRIMARY KEY,
                    ""Name""            varchar(255)  NULL,
                    ""Code""            varchar(50)   NULL,
                    ""Description""     varchar(4000) NULL,
                    ""Price""           float8        NOT NULL DEFAULT 0,
                    ""Currency""        varchar(50)   NULL,
                    ""BillingInterval"" int           NOT NULL DEFAULT 0,
                    ""TrialDays""       int           NOT NULL DEFAULT 0,
                    ""MaxUsers""        int           NULL,
                    ""MaxWarehouses""   int           NULL,
                    ""MaxProducts""     int           NULL,
                    ""IsActive""        boolean       NOT NULL DEFAULT TRUE,
                    ""IsPublic""        boolean       NOT NULL DEFAULT TRUE,
                    ""SortOrder""       int           NOT NULL DEFAULT 0,
                    ""StripeProductId"" varchar(255)  NULL,
                    ""StripePriceId""   varchar(255)  NULL,
                    ""TenantId""        varchar(50)   NULL,
                    ""IsDeleted""       boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""    timestamp     NULL,
                    ""CreatedById""     varchar(450)  NULL,
                    ""UpdatedAtUtc""    timestamp     NULL,
                    ""UpdatedById""     varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_SubscriptionPlan_IsDeleted"" ON core.""SubscriptionPlan"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_SubscriptionPlan_Code""      ON core.""SubscriptionPlan"" (""Code"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""TenantSubscription"" (
                    ""Id""                    varchar(50)   NOT NULL PRIMARY KEY,
                    ""PlanId""                varchar(50)   NULL,
                    ""PlanName""              varchar(255)  NULL,
                    ""PlanCode""              varchar(50)   NULL,
                    ""Status""                int           NOT NULL DEFAULT 0,
                    ""BillingInterval""       int           NOT NULL DEFAULT 0,
                    ""Provider""              int           NOT NULL DEFAULT 0,
                    ""StartedAtUtc""          timestamp     NULL,
                    ""CurrentPeriodStartUtc"" timestamp     NULL,
                    ""CurrentPeriodEndUtc""   timestamp     NULL,
                    ""TrialEndsAtUtc""        timestamp     NULL,
                    ""CanceledAtUtc""         timestamp     NULL,
                    ""MaxUsers""              int           NULL,
                    ""MaxWarehouses""         int           NULL,
                    ""MaxProducts""           int           NULL,
                    ""StripeCustomerId""      varchar(255)  NULL,
                    ""StripeSubscriptionId""  varchar(255)  NULL,
                    ""Notes""                 varchar(4000) NULL,
                    ""TenantId""              varchar(50)   NULL,
                    ""IsDeleted""             boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""          timestamp     NULL,
                    ""CreatedById""           varchar(450)  NULL,
                    ""UpdatedAtUtc""          timestamp     NULL,
                    ""UpdatedById""           varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_TenantSubscription_IsDeleted""          ON core.""TenantSubscription"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_TenantSubscription_TenantId""           ON core.""TenantSubscription"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_TenantSubscription_PlanId""             ON core.""TenantSubscription"" (""PlanId"");
                CREATE INDEX IF NOT EXISTS ""IX_TenantSubscription_Status""             ON core.""TenantSubscription"" (""Status"");
                CREATE INDEX IF NOT EXISTS ""IX_TenantSubscription_CurrentPeriodEndUtc"" ON core.""TenantSubscription"" (""CurrentPeriodEndUtc"");
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS core.""SubscriptionChangeRequest"" (
                    ""Id""                varchar(50)   NOT NULL PRIMARY KEY,
                    ""RequestedPlanId""   varchar(50)   NULL,
                    ""RequestedPlanName"" varchar(255)  NULL,
                    ""RequestedPlanCode"" varchar(50)   NULL,
                    ""CurrentPlanCode""   varchar(50)   NULL,
                    ""Status""            int           NOT NULL DEFAULT 0,
                    ""RequestNote""       varchar(4000) NULL,
                    ""DecisionById""      varchar(450)  NULL,
                    ""DecisionAtUtc""     timestamp     NULL,
                    ""DecisionNote""      varchar(4000) NULL,
                    ""TenantId""          varchar(50)   NULL,
                    ""IsDeleted""         boolean       NOT NULL DEFAULT FALSE,
                    ""CreatedAtUtc""      timestamp     NULL,
                    ""CreatedById""       varchar(450)  NULL,
                    ""UpdatedAtUtc""      timestamp     NULL,
                    ""UpdatedById""       varchar(450)  NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_SubscriptionChangeRequest_IsDeleted"" ON core.""SubscriptionChangeRequest"" (""IsDeleted"");
                CREATE INDEX IF NOT EXISTS ""IX_SubscriptionChangeRequest_TenantId""  ON core.""SubscriptionChangeRequest"" (""TenantId"");
                CREATE INDEX IF NOT EXISTS ""IX_SubscriptionChangeRequest_Status""    ON core.""SubscriptionChangeRequest"" (""Status"");
            ");
        }
        else
        {
            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Tenant' AND COLUMN_NAME = 'BusinessType')
                BEGIN
                    ALTER TABLE [Tenant] ADD [BusinessType] int NOT NULL DEFAULT 0;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'ProductBatch')
                BEGIN
                    CREATE TABLE [ProductBatch] (
                        [Id]              nvarchar(50)   NOT NULL PRIMARY KEY,
                        [ProductId]       nvarchar(50)   NULL,
                        [BatchNumber]     nvarchar(50)   NULL,
                        [ExpiryDate]      datetime2      NULL,
                        [ManufactureDate] datetime2      NULL,
                        [Notes]           nvarchar(4000) NULL,
                        [TenantId]        nvarchar(50)   NULL,
                        [IsDeleted]       bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]    datetime2      NULL,
                        [CreatedById]     nvarchar(450)  NULL,
                        [UpdatedAtUtc]    datetime2      NULL,
                        [UpdatedById]     nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_ProductBatch_IsDeleted]  ON [ProductBatch] ([IsDeleted]);
                    CREATE INDEX [IX_ProductBatch_TenantId]   ON [ProductBatch] ([TenantId]);
                    CREATE INDEX [IX_ProductBatch_ProductId]  ON [ProductBatch] ([ProductId]);
                    CREATE INDEX [IX_ProductBatch_ExpiryDate] ON [ProductBatch] ([ExpiryDate]);
                    ALTER TABLE [ProductBatch] ADD CONSTRAINT [FK_ProductBatch_Product_ProductId]
                        FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'GenericName')
                BEGIN
                    ALTER TABLE [Product] ADD [GenericName] nvarchar(255) NULL;
                    ALTER TABLE [Product] ADD [Strength] nvarchar(100) NULL;
                    ALTER TABLE [Product] ADD [DosageForm] nvarchar(100) NULL;
                    ALTER TABLE [Product] ADD [DrugSchedule] nvarchar(100) NULL;
                    ALTER TABLE [Product] ADD [StorageConditions] nvarchar(4000) NULL;
                    ALTER TABLE [Product] ADD [RequiresPrescription] bit NOT NULL DEFAULT 0;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'InventoryTransaction' AND COLUMN_NAME = 'ProductBatchId')
                BEGIN
                    ALTER TABLE [InventoryTransaction] ADD [ProductBatchId] nvarchar(50) NULL;
                    CREATE INDEX [IX_InventoryTransaction_ProductBatchId] ON [InventoryTransaction] ([ProductBatchId]);
                    ALTER TABLE [InventoryTransaction] ADD CONSTRAINT [FK_InventoryTransaction_ProductBatch_ProductBatchId]
                        FOREIGN KEY ([ProductBatchId]) REFERENCES [ProductBatch] ([Id]) ON DELETE SET NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Prescription')
                BEGIN
                    CREATE TABLE [Prescription] (
                        [Id]               nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Number]           nvarchar(50)   NULL,
                        [PrescriptionDate] datetime2      NULL,
                        [Status]           int            NOT NULL DEFAULT 0,
                        [PatientName]      nvarchar(255)  NULL,
                        [PatientPhone]     nvarchar(50)   NULL,
                        [PatientAge]       int            NULL,
                        [DoctorName]       nvarchar(255)  NULL,
                        [DoctorRegNo]      nvarchar(100)  NULL,
                        [CustomerId]       nvarchar(50)   NULL,
                        [Notes]            nvarchar(4000) NULL,
                        [TenantId]         nvarchar(50)   NULL,
                        [IsDeleted]        bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]     datetime2      NULL,
                        [CreatedById]      nvarchar(450)  NULL,
                        [UpdatedAtUtc]     datetime2      NULL,
                        [UpdatedById]      nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_Prescription_IsDeleted]  ON [Prescription] ([IsDeleted]);
                    CREATE INDEX [IX_Prescription_TenantId]   ON [Prescription] ([TenantId]);
                    CREATE INDEX [IX_Prescription_Number]     ON [Prescription] ([Number]);
                    CREATE INDEX [IX_Prescription_CustomerId] ON [Prescription] ([CustomerId]);
                    CREATE INDEX [IX_Prescription_Status]     ON [Prescription] ([Status]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'PrescriptionItem')
                BEGIN
                    CREATE TABLE [PrescriptionItem] (
                        [Id]             nvarchar(50)   NOT NULL PRIMARY KEY,
                        [PrescriptionId] nvarchar(50)   NULL,
                        [ProductId]      nvarchar(50)   NULL,
                        [Dosage]         nvarchar(100)  NULL,
                        [Quantity]       float          NULL,
                        [Instructions]   nvarchar(4000) NULL,
                        [TenantId]       nvarchar(50)   NULL,
                        [IsDeleted]      bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]   datetime2      NULL,
                        [CreatedById]    nvarchar(450)  NULL,
                        [UpdatedAtUtc]   datetime2      NULL,
                        [UpdatedById]    nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_PrescriptionItem_IsDeleted]      ON [PrescriptionItem] ([IsDeleted]);
                    CREATE INDEX [IX_PrescriptionItem_TenantId]       ON [PrescriptionItem] ([TenantId]);
                    CREATE INDEX [IX_PrescriptionItem_PrescriptionId] ON [PrescriptionItem] ([PrescriptionId]);
                    CREATE INDEX [IX_PrescriptionItem_ProductId]      ON [PrescriptionItem] ([ProductId]);
                    ALTER TABLE [PrescriptionItem] ADD CONSTRAINT [FK_PrescriptionItem_Prescription_PrescriptionId]
                        FOREIGN KEY ([PrescriptionId]) REFERENCES [Prescription] ([Id]) ON DELETE CASCADE;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SalesOrder' AND COLUMN_NAME = 'PrescriptionId')
                BEGIN
                    ALTER TABLE [SalesOrder] ADD [PrescriptionId] nvarchar(50) NULL;
                    CREATE INDEX [IX_SalesOrder_PrescriptionId] ON [SalesOrder] ([PrescriptionId]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Company' AND COLUMN_NAME = 'LogoName')
                BEGIN
                    ALTER TABLE [Company] ADD [LogoName] nvarchar(500) NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'ImageName')
                BEGIN
                    ALTER TABLE [Product] ADD [ImageName] nvarchar(255) NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'IsWarrantyApplicable')
                BEGIN
                    ALTER TABLE [Product] ADD [IsWarrantyApplicable] bit NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'Barcode')
                BEGIN
                    ALTER TABLE [Product] ADD [Barcode] nvarchar(100) NULL;
                    CREATE INDEX [IX_Product_Barcode] ON [Product] ([Barcode]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProductGroup' AND COLUMN_NAME = 'ParentId')
                BEGIN
                    ALTER TABLE [ProductGroup] ADD [ParentId] nvarchar(50) NULL;
                    CREATE INDEX [IX_ProductGroup_ParentId] ON [ProductGroup] ([ParentId]);
                    ALTER TABLE [ProductGroup] ADD CONSTRAINT [FK_ProductGroup_ProductGroup_ParentId]
                        FOREIGN KEY ([ParentId]) REFERENCES [ProductGroup] ([Id]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Brand')
                BEGIN
                    CREATE TABLE [Brand] (
                        [Id]            nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Name]          nvarchar(255)  NULL,
                        [Number]        nvarchar(50)   NULL,
                        [Description]   nvarchar(4000) NULL,
                        [ImageName]     nvarchar(255)  NULL,
                        [Status]        nvarchar(50)   NULL,
                        [IsDeleted]     bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]  datetime2      NULL,
                        [CreatedById]   nvarchar(450)  NULL,
                        [UpdatedAtUtc]  datetime2      NULL,
                        [UpdatedById]   nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_Brand_IsDeleted] ON [Brand] ([IsDeleted]);
                    CREATE INDEX [IX_Brand_Number] ON [Brand] ([Number]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'BrandId')
                BEGIN
                    ALTER TABLE [Product] ADD [BrandId] nvarchar(50) NULL;
                    CREATE INDEX [IX_Product_BrandId] ON [Product] ([BrandId]);
                    ALTER TABLE [Product] ADD CONSTRAINT [FK_Product_Brand_BrandId]
                        FOREIGN KEY ([BrandId]) REFERENCES [Brand] ([Id]) ON DELETE SET NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'NavigationMenuSortOrder')
                BEGIN
                    CREATE TABLE [NavigationMenuSortOrder] (
                        [Id]            nvarchar(50)  NOT NULL PRIMARY KEY,
                        [IsDeleted]     bit           NOT NULL DEFAULT 0,
                        [CreatedAtUtc]  datetime2     NULL,
                        [CreatedById]   nvarchar(450) NULL,
                        [UpdatedAtUtc]  datetime2     NULL,
                        [UpdatedById]   nvarchar(450) NULL,
                        [UserId]        nvarchar(450) NULL,
                        [SortOrderJson] nvarchar(max) NULL
                    );
                    CREATE INDEX [IX_NavigationMenuSortOrder_UserId]
                        ON [NavigationMenuSortOrder] ([UserId]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'AuditLog')
                BEGIN
                    CREATE TABLE [AuditLog] (
                        [Id]            nvarchar(50)   NOT NULL PRIMARY KEY,
                        [EntityType]    nvarchar(255)  NULL,
                        [EntityId]      nvarchar(50)   NULL,
                        [OperationType] nvarchar(50)   NULL,
                        [OldValues]     nvarchar(max)  NULL,
                        [NewValues]     nvarchar(max)  NULL,
                        [UserId]        nvarchar(450)  NULL,
                        [IpAddress]     nvarchar(50)   NULL,
                        [CreatedAtUtc]  datetime2      NULL
                    );
                    CREATE INDEX [IX_AuditLog_EntityType]   ON [AuditLog] ([EntityType]);
                    CREATE INDEX [IX_AuditLog_UserId]        ON [AuditLog] ([UserId]);
                    CREATE INDEX [IX_AuditLog_CreatedAtUtc]  ON [AuditLog] ([CreatedAtUtc]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'UserActivityLog')
                BEGIN
                    CREATE TABLE [UserActivityLog] (
                        [Id]           nvarchar(50)   NOT NULL PRIMARY KEY,
                        [TenantId]     nvarchar(50)   NULL,
                        [UserId]       nvarchar(450)  NULL,
                        [UserEmail]    nvarchar(255)  NULL,
                        [ActivityType] nvarchar(100)  NULL,
                        [Description]  nvarchar(2000) NULL,
                        [PageUrl]      nvarchar(2000) NULL,
                        [IpAddress]    nvarchar(50)   NULL,
                        [UserAgent]    nvarchar(500)  NULL,
                        [CreatedAtUtc] datetime2      NULL
                    );
                    CREATE INDEX [IX_UserActivityLog_TenantId]     ON [UserActivityLog] ([TenantId]);
                    CREATE INDEX [IX_UserActivityLog_UserId]       ON [UserActivityLog] ([UserId]);
                    CREATE INDEX [IX_UserActivityLog_ActivityType]  ON [UserActivityLog] ([ActivityType]);
                    CREATE INDEX [IX_UserActivityLog_CreatedAtUtc]  ON [UserActivityLog] ([CreatedAtUtc]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'WarrantyDays')
                BEGIN
                    ALTER TABLE [Product] ADD [WarrantyDays] int NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'PaymentMethod')
                BEGIN
                    CREATE TABLE [PaymentMethod] (
                        [Id]           nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Name]         nvarchar(255)  NULL,
                        [Code]         nvarchar(50)   NULL,
                        [Description]  nvarchar(4000) NULL,
                        [SystemMethod] bit            NOT NULL DEFAULT 0,
                        [IsActive]     bit            NOT NULL DEFAULT 1,
                        [TenantId]     nvarchar(50)   NULL,
                        [IsDeleted]    bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc] datetime2      NULL,
                        [CreatedById]  nvarchar(450)  NULL,
                        [UpdatedAtUtc] datetime2      NULL,
                        [UpdatedById]  nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_PaymentMethod_IsDeleted] ON [PaymentMethod] ([IsDeleted]);
                    CREATE INDEX [IX_PaymentMethod_TenantId]  ON [PaymentMethod] ([TenantId]);
                    CREATE INDEX [IX_PaymentMethod_Name]      ON [PaymentMethod] ([Name]);
                    CREATE INDEX [IX_PaymentMethod_Code]      ON [PaymentMethod] ([Code]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Payment')
                BEGIN
                    CREATE TABLE [Payment] (
                        [Id]              nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Number]          nvarchar(50)   NULL,
                        [ModuleName]      nvarchar(255)  NULL,
                        [ModuleId]        nvarchar(50)   NULL,
                        [ModuleNumber]    nvarchar(50)   NULL,
                        [PaymentDate]     datetime2      NULL,
                        [Direction]       int            NOT NULL DEFAULT 0,
                        [Amount]          float          NULL,
                        [PaymentMethodId] nvarchar(50)   NULL,
                        [ReferenceNumber] nvarchar(50)   NULL,
                        [Notes]           nvarchar(4000) NULL,
                        [TenantId]        nvarchar(50)   NULL,
                        [IsDeleted]       bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]    datetime2      NULL,
                        [CreatedById]     nvarchar(450)  NULL,
                        [UpdatedAtUtc]    datetime2      NULL,
                        [UpdatedById]     nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_Payment_IsDeleted]   ON [Payment] ([IsDeleted]);
                    CREATE INDEX [IX_Payment_TenantId]    ON [Payment] ([TenantId]);
                    CREATE INDEX [IX_Payment_Number]      ON [Payment] ([Number]);
                    CREATE INDEX [IX_Payment_ModuleId]    ON [Payment] ([ModuleId]);
                    CREATE INDEX [IX_Payment_Module]      ON [Payment] ([ModuleName], [ModuleId]);
                    CREATE INDEX [IX_Payment_PaymentDate] ON [Payment] ([PaymentDate]);
                    ALTER TABLE [Payment] ADD CONSTRAINT [FK_Payment_PaymentMethod_PaymentMethodId]
                        FOREIGN KEY ([PaymentMethodId]) REFERENCES [PaymentMethod] ([Id]) ON DELETE SET NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'MinSellingPrice')
                BEGIN
                    ALTER TABLE [Product] ADD [MinSellingPrice] float NULL;
                END
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'MaxSellingPrice')
                BEGIN
                    ALTER TABLE [Product] ADD [MaxSellingPrice] float NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Product' AND COLUMN_NAME = 'IsActive')
                BEGIN
                    ALTER TABLE [Product] ADD [IsActive] bit NOT NULL DEFAULT 1;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Company' AND COLUMN_NAME = 'AllowPriceOutsideBand')
                BEGIN
                    ALTER TABLE [Company] ADD [AllowPriceOutsideBand] bit NOT NULL DEFAULT 0;
                END
            ");

            // AllowNegativeStock was removed — stock availability is now always enforced.
            // Drop the legacy NOT NULL column so inserts that no longer supply it succeed.
            dataContext.Database.ExecuteSqlRaw(@"
                IF EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Company' AND COLUMN_NAME = 'AllowNegativeStock')
                BEGIN
                    DECLARE @df sysname;
                    SELECT @df = dc.name
                    FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                    WHERE dc.parent_object_id = OBJECT_ID('[Company]') AND c.name = 'AllowNegativeStock';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [Company] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [Company] DROP COLUMN [AllowNegativeStock];
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'PricePolicy')
                BEGIN
                    CREATE TABLE [PricePolicy] (
                        [Id]            nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Name]          nvarchar(255)  NULL,
                        [Code]          nvarchar(50)   NULL,
                        [Description]   nvarchar(4000) NULL,
                        [Priority]      int            NOT NULL DEFAULT 0,
                        [IsActive]      bit            NOT NULL DEFAULT 1,
                        [EffectiveFrom] datetime2      NULL,
                        [EffectiveTo]   datetime2      NULL,
                        [IsDeleted]     bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]  datetime2      NULL,
                        [CreatedById]   nvarchar(450)  NULL,
                        [UpdatedAtUtc]  datetime2      NULL,
                        [UpdatedById]   nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_PricePolicy_IsDeleted] ON [PricePolicy] ([IsDeleted]);
                    CREATE INDEX [IX_PricePolicy_Name]      ON [PricePolicy] ([Name]);
                    CREATE INDEX [IX_PricePolicy_Code]      ON [PricePolicy] ([Code]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'ProductPrice')
                BEGIN
                    CREATE TABLE [ProductPrice] (
                        [Id]                     nvarchar(50)  NOT NULL PRIMARY KEY,
                        [ProductId]              nvarchar(50)  NULL,
                        [PricePolicyId]          nvarchar(50)  NULL,
                        [CalculationMethod]      int           NOT NULL DEFAULT 0,
                        [FixedPrice]             float         NULL,
                        [MarkupPercent]          float         NULL,
                        [MarkupAmount]           float         NULL,
                        [MarginPercent]          float         NULL,
                        [FormulaMultiplier]      float         NULL,
                        [MinimumSellingPrice]    float         NULL,
                        [MaximumDiscountPercent] float         NULL,
                        [EffectiveFrom]          datetime2     NULL,
                        [EffectiveTo]            datetime2     NULL,
                        [Priority]               int           NOT NULL DEFAULT 0,
                        [IsActive]               bit           NOT NULL DEFAULT 1,
                        [IsDeleted]              bit           NOT NULL DEFAULT 0,
                        [CreatedAtUtc]           datetime2     NULL,
                        [CreatedById]            nvarchar(450) NULL,
                        [UpdatedAtUtc]           datetime2     NULL,
                        [UpdatedById]            nvarchar(450) NULL,
                        CONSTRAINT [FK_ProductPrice_Product_ProductId]
                            FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE SET NULL,
                        CONSTRAINT [FK_ProductPrice_PricePolicy_PricePolicyId]
                            FOREIGN KEY ([PricePolicyId]) REFERENCES [PricePolicy] ([Id]) ON DELETE SET NULL
                    );
                    CREATE INDEX [IX_ProductPrice_IsDeleted]     ON [ProductPrice] ([IsDeleted]);
                    CREATE INDEX [IX_ProductPrice_ProductId]     ON [ProductPrice] ([ProductId]);
                    CREATE INDEX [IX_ProductPrice_PricePolicyId] ON [ProductPrice] ([PricePolicyId]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'QuantityBreak')
                BEGIN
                    CREATE TABLE [QuantityBreak] (
                        [Id]             nvarchar(50)  NOT NULL PRIMARY KEY,
                        [ProductPriceId] nvarchar(50)  NULL,
                        [MinQuantity]    float         NOT NULL DEFAULT 1,
                        [MaxQuantity]    float         NULL,
                        [Price]          float         NOT NULL DEFAULT 0,
                        [IsDeleted]      bit           NOT NULL DEFAULT 0,
                        [CreatedAtUtc]   datetime2     NULL,
                        [CreatedById]    nvarchar(450) NULL,
                        [UpdatedAtUtc]   datetime2     NULL,
                        [UpdatedById]    nvarchar(450) NULL,
                        CONSTRAINT [FK_QuantityBreak_ProductPrice_ProductPriceId]
                            FOREIGN KEY ([ProductPriceId]) REFERENCES [ProductPrice] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_QuantityBreak_IsDeleted]      ON [QuantityBreak] ([IsDeleted]);
                    CREATE INDEX [IX_QuantityBreak_ProductPriceId] ON [QuantityBreak] ([ProductPriceId]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Promotion')
                BEGIN
                    CREATE TABLE [Promotion] (
                        [Id]               nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Name]             nvarchar(255)  NULL,
                        [Code]             nvarchar(50)   NULL,
                        [Description]      nvarchar(4000) NULL,
                        [ProductId]        nvarchar(50)   NULL,
                        [PricePolicyId]    nvarchar(50)   NULL,
                        [PromotionalPrice] float          NULL,
                        [DiscountPercent]  float          NULL,
                        [StartDate]        datetime2      NULL,
                        [EndDate]          datetime2      NULL,
                        [Priority]         int            NOT NULL DEFAULT 0,
                        [IsActive]         bit            NOT NULL DEFAULT 1,
                        [IsDeleted]        bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]     datetime2      NULL,
                        [CreatedById]      nvarchar(450)  NULL,
                        [UpdatedAtUtc]     datetime2      NULL,
                        [UpdatedById]      nvarchar(450)  NULL,
                        CONSTRAINT [FK_Promotion_Product_ProductId]
                            FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE SET NULL,
                        CONSTRAINT [FK_Promotion_PricePolicy_PricePolicyId]
                            FOREIGN KEY ([PricePolicyId]) REFERENCES [PricePolicy] ([Id]) ON DELETE SET NULL
                    );
                    CREATE INDEX [IX_Promotion_IsDeleted]  ON [Promotion] ([IsDeleted]);
                    CREATE INDEX [IX_Promotion_Name]        ON [Promotion] ([Name]);
                    CREATE INDEX [IX_Promotion_Code]        ON [Promotion] ([Code]);
                    CREATE INDEX [IX_Promotion_ProductId]   ON [Promotion] ([ProductId]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'PriceHistory')
                BEGIN
                    CREATE TABLE [PriceHistory] (
                        [Id]             nvarchar(50)   NOT NULL PRIMARY KEY,
                        [ProductPriceId] nvarchar(50)   NULL,
                        [PreviousPrice]  float          NULL,
                        [NewPrice]       float          NULL,
                        [ChangedById]    nvarchar(450)  NULL,
                        [ChangedDate]    datetime2      NOT NULL DEFAULT GETUTCDATE(),
                        [ChangeReason]   nvarchar(4000) NULL,
                        [IsDeleted]      bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]   datetime2      NULL,
                        [CreatedById]    nvarchar(450)  NULL,
                        [UpdatedAtUtc]   datetime2      NULL,
                        [UpdatedById]    nvarchar(450)  NULL,
                        CONSTRAINT [FK_PriceHistory_ProductPrice_ProductPriceId]
                            FOREIGN KEY ([ProductPriceId]) REFERENCES [ProductPrice] ([Id]) ON DELETE SET NULL
                    );
                    CREATE INDEX [IX_PriceHistory_IsDeleted]      ON [PriceHistory] ([IsDeleted]);
                    CREATE INDEX [IX_PriceHistory_ProductPriceId] ON [PriceHistory] ([ProductPriceId]);
                    CREATE INDEX [IX_PriceHistory_ChangedDate]    ON [PriceHistory] ([ChangedDate]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerGroup' AND COLUMN_NAME = 'PricePolicyId')
                BEGIN
                    ALTER TABLE [CustomerGroup] ADD [PricePolicyId] nvarchar(50) NULL;
                    CREATE INDEX [IX_CustomerGroup_PricePolicyId] ON [CustomerGroup] ([PricePolicyId]);
                    ALTER TABLE [CustomerGroup] ADD CONSTRAINT [FK_CustomerGroup_PricePolicy_PricePolicyId]
                        FOREIGN KEY ([PricePolicyId]) REFERENCES [PricePolicy] ([Id]) ON DELETE SET NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'PurchaseOrder' AND COLUMN_NAME = 'ReferenceNumber')
                BEGIN
                    ALTER TABLE [PurchaseOrder] ADD [ReferenceNumber] nvarchar(50) NULL;
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SubscriptionPlan')
                BEGIN
                    CREATE TABLE [SubscriptionPlan] (
                        [Id]              nvarchar(50)   NOT NULL PRIMARY KEY,
                        [Name]            nvarchar(255)  NULL,
                        [Code]            nvarchar(50)   NULL,
                        [Description]     nvarchar(4000) NULL,
                        [Price]           float          NOT NULL DEFAULT 0,
                        [Currency]        nvarchar(50)   NULL,
                        [BillingInterval] int            NOT NULL DEFAULT 0,
                        [TrialDays]       int            NOT NULL DEFAULT 0,
                        [MaxUsers]        int            NULL,
                        [MaxWarehouses]   int            NULL,
                        [MaxProducts]     int            NULL,
                        [IsActive]        bit            NOT NULL DEFAULT 1,
                        [IsPublic]        bit            NOT NULL DEFAULT 1,
                        [SortOrder]       int            NOT NULL DEFAULT 0,
                        [StripeProductId] nvarchar(255)  NULL,
                        [StripePriceId]   nvarchar(255)  NULL,
                        [TenantId]        nvarchar(50)   NULL,
                        [IsDeleted]       bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]    datetime2      NULL,
                        [CreatedById]     nvarchar(450)  NULL,
                        [UpdatedAtUtc]    datetime2      NULL,
                        [UpdatedById]     nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_SubscriptionPlan_IsDeleted] ON [SubscriptionPlan] ([IsDeleted]);
                    CREATE INDEX [IX_SubscriptionPlan_Code]      ON [SubscriptionPlan] ([Code]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'TenantSubscription')
                BEGIN
                    CREATE TABLE [TenantSubscription] (
                        [Id]                    nvarchar(50)   NOT NULL PRIMARY KEY,
                        [PlanId]                nvarchar(50)   NULL,
                        [PlanName]              nvarchar(255)  NULL,
                        [PlanCode]              nvarchar(50)   NULL,
                        [Status]                int            NOT NULL DEFAULT 0,
                        [BillingInterval]       int            NOT NULL DEFAULT 0,
                        [Provider]              int            NOT NULL DEFAULT 0,
                        [StartedAtUtc]          datetime2      NULL,
                        [CurrentPeriodStartUtc] datetime2      NULL,
                        [CurrentPeriodEndUtc]   datetime2      NULL,
                        [TrialEndsAtUtc]        datetime2      NULL,
                        [CanceledAtUtc]         datetime2      NULL,
                        [MaxUsers]              int            NULL,
                        [MaxWarehouses]         int            NULL,
                        [MaxProducts]           int            NULL,
                        [StripeCustomerId]      nvarchar(255)  NULL,
                        [StripeSubscriptionId]  nvarchar(255)  NULL,
                        [Notes]                 nvarchar(4000) NULL,
                        [TenantId]              nvarchar(50)   NULL,
                        [IsDeleted]             bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]          datetime2      NULL,
                        [CreatedById]           nvarchar(450)  NULL,
                        [UpdatedAtUtc]          datetime2      NULL,
                        [UpdatedById]           nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_TenantSubscription_IsDeleted]           ON [TenantSubscription] ([IsDeleted]);
                    CREATE INDEX [IX_TenantSubscription_TenantId]            ON [TenantSubscription] ([TenantId]);
                    CREATE INDEX [IX_TenantSubscription_PlanId]              ON [TenantSubscription] ([PlanId]);
                    CREATE INDEX [IX_TenantSubscription_Status]              ON [TenantSubscription] ([Status]);
                    CREATE INDEX [IX_TenantSubscription_CurrentPeriodEndUtc] ON [TenantSubscription] ([CurrentPeriodEndUtc]);
                END
            ");

            dataContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SubscriptionChangeRequest')
                BEGIN
                    CREATE TABLE [SubscriptionChangeRequest] (
                        [Id]                nvarchar(50)   NOT NULL PRIMARY KEY,
                        [RequestedPlanId]   nvarchar(50)   NULL,
                        [RequestedPlanName] nvarchar(255)  NULL,
                        [RequestedPlanCode] nvarchar(50)   NULL,
                        [CurrentPlanCode]   nvarchar(50)   NULL,
                        [Status]            int            NOT NULL DEFAULT 0,
                        [RequestNote]       nvarchar(4000) NULL,
                        [DecisionById]      nvarchar(450)  NULL,
                        [DecisionAtUtc]     datetime2      NULL,
                        [DecisionNote]      nvarchar(4000) NULL,
                        [TenantId]          nvarchar(50)   NULL,
                        [IsDeleted]         bit            NOT NULL DEFAULT 0,
                        [CreatedAtUtc]      datetime2      NULL,
                        [CreatedById]       nvarchar(450)  NULL,
                        [UpdatedAtUtc]      datetime2      NULL,
                        [UpdatedById]       nvarchar(450)  NULL
                    );
                    CREATE INDEX [IX_SubscriptionChangeRequest_IsDeleted] ON [SubscriptionChangeRequest] ([IsDeleted]);
                    CREATE INDEX [IX_SubscriptionChangeRequest_TenantId]  ON [SubscriptionChangeRequest] ([TenantId]);
                    CREATE INDEX [IX_SubscriptionChangeRequest_Status]    ON [SubscriptionChangeRequest] ([Status]);
                END
            ");
        }
    }
}


