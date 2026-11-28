using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations
{
    public class DeviceTypeConfiguration : IEntityTypeConfiguration<DeviceType>
    {
        public void Configure(EntityTypeBuilder<DeviceType> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(10).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
            b.Property(x => x.NameAr).HasMaxLength(200).IsRequired();
            b.Property(x => x.NameEn).HasMaxLength(200);
        }
    }

    public class BrandConfiguration : IEntityTypeConfiguration<Brand>
    {
        public void Configure(EntityTypeBuilder<Brand> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        }
    }

    public class CompanyConfiguration : IEntityTypeConfiguration<Company>
    {
        public void Configure(EntityTypeBuilder<Company> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
            b.Property(x => x.ContactInfo).HasMaxLength(500);
        }
    }

    public class BuildingConfiguration : IEntityTypeConfiguration<Building>
    {
        public void Configure(EntityTypeBuilder<Building> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(10).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
            b.Property(x => x.NameAr).HasMaxLength(200).IsRequired();
        }
    }

    public class RoomConfiguration : IEntityTypeConfiguration<Room>
    {
        public void Configure(EntityTypeBuilder<Room> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasIndex(x => new { x.BuildingId, x.Name }).IsUnique();

            b.HasOne(x => x.Building)
                .WithMany(bl => bl.Rooms)
                .HasForeignKey(x => x.BuildingId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class DocumentTypeConfiguration : IEntityTypeConfiguration<DocumentType>
    {
        public void Configure(EntityTypeBuilder<DocumentType> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(10).IsRequired();
            b.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
            b.Property(x => x.NameAr).HasMaxLength(200).IsRequired();
            b.Property(x => x.Instructions).HasMaxLength(2000); 
        }
    }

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

    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Username).HasMaxLength(100).IsRequired();
            b.HasIndex(x => x.Username).IsUnique();
            b.Property(x => x.PasswordHash).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200);
            b.Property(x => x.Role).HasConversion<int>();
        }
    }

    public class UserDepartmentConfiguration : IEntityTypeConfiguration<UserDepartment>
    {
        public void Configure(EntityTypeBuilder<UserDepartment> b)
        {
            b.HasKey(x => new { x.UserId, x.DepartmentId });

            b.HasOne(x => x.User)
                .WithMany(u => u.UserDepartments)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Department)
                .WithMany(d => d.UserDepartments)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}

namespace EngineeringCenter.Infrastructure.Persistence.Configurations
{
    public class OrganizationConfiguration : Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<EngineeringCenter.Application.Entities.Organization>
    {
        public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<EngineeringCenter.Application.Entities.Organization> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasIndex(x => x.Name).IsUnique();
            b.Property(x => x.ContactInfo).HasMaxLength(500);
            b.Property(x => x.Type).HasConversion<int>();
        }
    }
}
