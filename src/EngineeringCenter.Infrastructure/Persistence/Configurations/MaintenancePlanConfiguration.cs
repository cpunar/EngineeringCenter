using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class MaintenancePlanConfiguration : IEntityTypeConfiguration<MaintenancePlan>
{
    public void Configure(EntityTypeBuilder<MaintenancePlan> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.DeviceDescription).HasMaxLength(300).IsRequired();
        b.Property(x => x.DeviceSerial).HasMaxLength(100);
        b.Property(x => x.DeviceLocation).HasMaxLength(300);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.HasOne(x => x.VendorClient).WithMany().HasForeignKey(x => x.VendorClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.NextDueDate });
    }
}
