using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class PartSerialConfiguration : IEntityTypeConfiguration<PartSerial>
{
    public void Configure(EntityTypeBuilder<PartSerial> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.SerialNumber).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<int>();
        b.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.PartId, x.SerialNumber }).IsUnique();
    }
}
