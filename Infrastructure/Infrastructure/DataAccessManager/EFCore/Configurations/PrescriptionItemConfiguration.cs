using Domain.Entities;
using Infrastructure.DataAccessManager.EFCore.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using static Domain.Common.Constants;

namespace Infrastructure.DataAccessManager.EFCore.Configurations;

public class PrescriptionItemConfiguration : BaseEntityConfiguration<PrescriptionItem>
{
    public override void Configure(EntityTypeBuilder<PrescriptionItem> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.PrescriptionId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.ProductId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.Dosage).HasMaxLength(100).IsRequired(false);
        builder.Property(x => x.Quantity).IsRequired(false);
        builder.Property(x => x.Instructions).HasMaxLength(DescriptionConsts.MaxLength).IsRequired(false);

        builder.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.PrescriptionId);
        builder.HasIndex(e => e.ProductId);
    }
}
