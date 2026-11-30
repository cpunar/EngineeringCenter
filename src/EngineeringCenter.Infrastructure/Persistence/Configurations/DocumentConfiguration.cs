using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.InternalId).HasMaxLength(30).IsRequired();
        b.HasIndex(x => new { x.OrganizationId, x.InternalId }).IsUnique();
        b.Property(x => x.FilePath).HasMaxLength(500).IsRequired();
        b.Property(x => x.DisplayNameAr).HasMaxLength(500).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(300);

        b.HasOne(x => x.Department)
            .WithMany(d => d.Documents)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Device)
            .WithMany(d => d.Documents)
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.DocumentType)
            .WithMany(t => t.Documents)
            .HasForeignKey(x => x.DocumentTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.UploadedBy)
            .WithMany(u => u.UploadedDocuments)
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(x => x.DepartmentId);
        b.HasIndex(x => x.DeviceId);
        b.HasIndex(x => x.DocumentTypeId);
    }
}
