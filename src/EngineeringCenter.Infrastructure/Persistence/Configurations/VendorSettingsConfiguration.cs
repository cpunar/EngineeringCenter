using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class VendorSettingsConfiguration : IEntityTypeConfiguration<VendorSettings>
{
    public void Configure(EntityTypeBuilder<VendorSettings> b)
    {
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.OrganizationId).IsUnique();
    }
}
