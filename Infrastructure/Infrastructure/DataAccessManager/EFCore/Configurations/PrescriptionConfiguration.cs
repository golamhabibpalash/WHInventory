using Domain.Entities;
using Infrastructure.DataAccessManager.EFCore.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using static Domain.Common.Constants;

namespace Infrastructure.DataAccessManager.EFCore.Configurations;

public class PrescriptionConfiguration : BaseEntityConfiguration<Prescription>
{
    public override void Configure(EntityTypeBuilder<Prescription> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.Number).HasMaxLength(CodeConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.PrescriptionDate).IsRequired(false);
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.PatientName).HasMaxLength(NameConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.PatientPhone).HasMaxLength(50).IsRequired(false);
        builder.Property(x => x.PatientAge).IsRequired(false);
        builder.Property(x => x.DoctorName).HasMaxLength(NameConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.DoctorRegNo).HasMaxLength(100).IsRequired(false);
        builder.Property(x => x.CustomerId).HasMaxLength(IdConsts.MaxLength).IsRequired(false);
        builder.Property(x => x.Notes).HasMaxLength(DescriptionConsts.MaxLength).IsRequired(false);

        builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(x => x.PrescriptionItemList).WithOne(x => x.Prescription).HasForeignKey(x => x.PrescriptionId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.Number);
        builder.HasIndex(e => e.CustomerId);
        builder.HasIndex(e => e.Status);
    }
}
