using Domain.Entities;
using Infrastructure.DataAccessManager.EFCore.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using static Domain.Common.Constants;

namespace Infrastructure.DataAccessManager.EFCore.Configurations;

public class InventoryTransactionConfiguration : BaseEntityConfiguration<InventoryTransaction>
{
    public override void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.ModuleId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.ModuleName).HasMaxLength(NameConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.ModuleCode).HasMaxLength(CodeConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.MovementDate).IsRequired(false);
        builder.Property(x => x.Status).IsRequired(false);
        builder.Property(x => x.Number).HasMaxLength(CodeConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.WarehouseId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.ProductId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.ProductBatchId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.Movement).IsRequired(false);
        builder.Property(x => x.TransType).IsRequired(false);
        builder.Property(x => x.Stock).IsRequired(false);
        builder.Property(x => x.WarehouseFromId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.WarehouseToId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.QtySCSys).IsRequired(false);
        builder.Property(x => x.QtySCCount).IsRequired(false);
        builder.Property(x => x.QtySCDelta).IsRequired(false);

        builder.HasOne(x => x.ProductBatch).WithMany().HasForeignKey(x => x.ProductBatchId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => e.Number);
        builder.HasIndex(e => e.ProductBatchId);
        builder.HasIndex(e => e.ModuleName);
        builder.HasIndex(e => e.ModuleCode);
        builder.HasIndex(e => e.WarehouseId);
        builder.HasIndex(e => e.ProductId);
        builder.HasIndex(e => e.WarehouseFromId);
        builder.HasIndex(e => e.WarehouseToId);
        builder.HasIndex(e => e.ModuleId);
        builder.HasIndex(e => e.Status);
    }
}

