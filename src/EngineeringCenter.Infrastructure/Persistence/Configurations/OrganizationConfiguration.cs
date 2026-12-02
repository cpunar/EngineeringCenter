using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class OrganizationConfiguration : Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<EngineeringCenter.Application.Entities.Organization>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<EngineeringCenter.Application.Entities.Organization> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Name).IsUnique();
        b.Property(x => x.ContactInfo).HasMaxLength(500);
        b.Property(x => x.Type).HasConversion<int>();
        // organizations that existed before plans keep everything they had
        b.Property(x => x.Plan).HasConversion<int>().HasDefaultValue(EngineeringCenter.Application.Enums.PlanType.Enterprise);
        b.Property(x => x.SeparateDuties).HasDefaultValue(false);
        b.Property(x => x.ModulesOverride).HasMaxLength(500);
    }
}
