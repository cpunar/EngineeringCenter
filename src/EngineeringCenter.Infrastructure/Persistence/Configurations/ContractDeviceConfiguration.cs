using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class ContractDeviceConfiguration : IEntityTypeConfiguration<ContractDevice>
{
    public void Configure(EntityTypeBuilder<ContractDevice> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne(x => x.Contract).WithMany(c => c.Devices).HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ContractId, x.DeviceId }).IsUnique();
    }
}
