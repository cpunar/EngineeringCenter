using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations
{
    public class DeviceConfiguration : IEntityTypeConfiguration<Device>
    {
        public void Configure(EntityTypeBuilder<Device> b)
        {
            b.HasKey(x => x.Id);

            b.Property(x => x.InternalId).HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.InternalId }).IsUnique();

            b.Property(x => x.Model).HasMaxLength(200).IsRequired();
            b.Property(x => x.Serial).HasMaxLength(100);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.Property(x => x.CustodianName).HasMaxLength(200);
            b.Property(x => x.CustodianPhone).HasMaxLength(50);

            b.Property(x => x.DeviceState).HasConversion<int>();
            b.Property(x => x.WarrantyStatus).HasConversion<int>();

            b.HasOne(x => x.Department)
                .WithMany(d => d.Devices)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.DeviceType)
                .WithMany(t => t.Devices)
                .HasForeignKey(x => x.DeviceTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.Brand)
                .WithMany(br => br.Devices)
                .HasForeignKey(x => x.BrandId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.MaintenanceCompany)
                .WithMany(c => c.Devices)
                .HasForeignKey(x => x.MaintenanceCompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            // FIXED: Changed from SetNull to Restrict to stop the SQL Server cycle error
            b.HasOne(x => x.Building)
                .WithMany(bl => bl.Devices)
                .HasForeignKey(x => x.BuildingId)
                .OnDelete(DeleteBehavior.Restrict);

            // FIXED: Changed from SetNull to Restrict
            b.HasOne(x => x.Room)
                .WithMany(r => r.Devices)
                .HasForeignKey(x => x.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => x.DepartmentId);
            b.HasIndex(x => x.DeviceTypeId);
            b.HasIndex(x => x.BrandId);
            b.HasIndex(x => x.DeviceState);
            b.HasIndex(x => x.Serial);
        }
    }
}