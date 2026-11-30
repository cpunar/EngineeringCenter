using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class DeviceTypePartConfiguration : IEntityTypeConfiguration<DeviceTypePart>
{
    public void Configure(EntityTypeBuilder<DeviceTypePart> b)
    {
        b.ToTable("PartCatalogs");   // keeps the original table name after the class rename
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.HasOne(x => x.DeviceType).WithMany().HasForeignKey(x => x.DeviceTypeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.OrganizationId, x.DeviceTypeId, x.Name }).IsUnique();
    }
}
