using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class SupplyRequestConfiguration : IEntityTypeConfiguration<SupplyRequest>
{
    public void Configure(EntityTypeBuilder<SupplyRequest> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.RequestNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.SupplyOrderNumber).HasMaxLength(100);
        b.Property(x => x.ItemName).HasMaxLength(300).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.Property(x => x.CreatedByUsername).HasMaxLength(100);
        b.Property(x => x.Kind).HasConversion<int>();
        b.Property(x => x.Stage).HasConversion<int>();
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RedoOf).WithMany().HasForeignKey(x => x.RedoOfId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.RequestNumber }).IsUnique();
        b.HasIndex(x => x.Stage);
    }
}
