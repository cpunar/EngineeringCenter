using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class VendorClientConfiguration : IEntityTypeConfiguration<VendorClient>
{
    public void Configure(EntityTypeBuilder<VendorClient> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.Kind).HasConversion<int>();
        b.Property(x => x.ActivationRule).HasConversion<int>();
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.HospitalOrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
    }
}
