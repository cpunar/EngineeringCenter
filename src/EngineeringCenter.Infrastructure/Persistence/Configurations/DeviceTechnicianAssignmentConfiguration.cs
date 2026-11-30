using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class DeviceTechnicianAssignmentConfiguration : IEntityTypeConfiguration<DeviceTechnicianAssignment>
{
    public void Configure(EntityTypeBuilder<DeviceTechnicianAssignment> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.AssignedByUsername).HasMaxLength(100);
        b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianUserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DeviceId, x.TechnicianUserId }).IsUnique();
        b.HasIndex(x => x.TechnicianUserId);
    }
}
