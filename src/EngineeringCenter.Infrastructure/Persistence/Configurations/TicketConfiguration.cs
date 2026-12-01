using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000);
        b.Property(x => x.DeviceDescription).HasMaxLength(300);
        b.Property(x => x.DeviceSerial).HasMaxLength(100);
        b.Property(x => x.DeviceLocation).HasMaxLength(300);
        b.Property(x => x.RequestedByUsername).HasMaxLength(100).IsRequired();
        b.Property(x => x.AssignedToUsername).HasMaxLength(100);
        b.Property(x => x.LetterNumber).HasMaxLength(100);
        b.Property(x => x.LetterScanPath).HasMaxLength(500);
        b.Property(x => x.DelayNote).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Coverage).HasConversion<int>();
        b.Property(x => x.RuleUsed).HasConversion<int>();
        b.HasOne(x => x.VendorClient).WithMany().HasForeignKey(x => x.VendorClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.HospitalOrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.OrganizationId, x.Status });
        b.HasIndex(x => x.HospitalOrganizationId);
        b.HasIndex(x => x.MaintenancePlanId);
    }
}
