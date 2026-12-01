using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class VendorHospitalLinkConfiguration : IEntityTypeConfiguration<VendorHospitalLink>
{
    public void Configure(EntityTypeBuilder<VendorHospitalLink> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.Kind).HasConversion<int>();
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.HospitalOrganizationId);
        b.HasIndex(x => x.VendorOrganizationId);
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.HospitalOrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.VendorOrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
