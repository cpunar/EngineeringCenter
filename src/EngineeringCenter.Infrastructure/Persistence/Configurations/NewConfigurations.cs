using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations
{
    public class BrandCompanyConfiguration : IEntityTypeConfiguration<Brand>
    {
        public void Configure(EntityTypeBuilder<Brand> b)
        {
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class CompanyContactConfiguration : IEntityTypeConfiguration<CompanyContact>
    {
        public void Configure(EntityTypeBuilder<CompanyContact> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Role).HasMaxLength(100);
            b.Property(x => x.Phone).HasMaxLength(50);
            b.Property(x => x.Email).HasMaxLength(200);
            b.HasOne(x => x.Company).WithMany(c => c.Contacts).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ContractConfiguration : IEntityTypeConfiguration<Contract>
    {
        public void Configure(EntityTypeBuilder<Contract> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Number).HasMaxLength(100).IsRequired();
            b.Property(x => x.Type).HasMaxLength(50);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.EndDate);
        }
    }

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

    public class PartCatalogConfiguration : IEntityTypeConfiguration<PartCatalog>
    {
        public void Configure(EntityTypeBuilder<PartCatalog> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasOne(x => x.DeviceType).WithMany().HasForeignKey(x => x.DeviceTypeId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.OrganizationId, x.DeviceTypeId, x.Name }).IsUnique();
        }
    }

    public class MaintenanceEventConfiguration : IEntityTypeConfiguration<MaintenanceEvent>
    {
        public void Configure(EntityTypeBuilder<MaintenanceEvent> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Action).HasConversion<int>();
            b.Property(x => x.PartName).HasMaxLength(200);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.Property(x => x.Cost).HasPrecision(18, 2);
            b.Property(x => x.CreatedByUsername).HasMaxLength(100);
            b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.SetNull);
            b.HasIndex(x => x.DeviceId);
            b.HasIndex(x => x.Date);
        }
    }

    public class StoreItemConfiguration : IEntityTypeConfiguration<StoreItem>
    {
        public void Configure(EntityTypeBuilder<StoreItem> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(300).IsRequired();
            b.Property(x => x.SourceLabel).HasMaxLength(300);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.Property(x => x.CreatedByUsername).HasMaxLength(100);
            b.HasOne(x => x.SourceDevice).WithMany().HasForeignKey(x => x.SourceDeviceId).OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class StoreItemDocumentConfiguration : IEntityTypeConfiguration<StoreItemDocument>
    {
        public void Configure(EntityTypeBuilder<StoreItemDocument> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.FilePath).HasMaxLength(500).IsRequired();
            b.Property(x => x.OriginalFileName).HasMaxLength(300);
            b.HasOne(x => x.StoreItem).WithMany(s => s.Documents).HasForeignKey(x => x.StoreItemId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class SupplyRequestConfiguration : IEntityTypeConfiguration<SupplyRequest>
    {
        public void Configure(EntityTypeBuilder<SupplyRequest> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.RequestNumber).HasMaxLength(100).IsRequired();
            b.Property(x => x.SupplyOrderNumber).HasMaxLength(100);
            b.Property(x => x.ItemName).HasMaxLength(300).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.Property(x => x.CancelReason).HasMaxLength(1000);
            b.Property(x => x.CreatedByUsername).HasMaxLength(100);
            b.Property(x => x.Kind).HasConversion<int>();
            b.Property(x => x.Stage).HasConversion<int>();
            b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.RedoOf).WithMany().HasForeignKey(x => x.RedoOfId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.OrganizationId, x.RequestNumber }).IsUnique();
            b.HasIndex(x => x.Stage);
        }
    }

    public class RequestLogConfiguration : IEntityTypeConfiguration<RequestLog>
    {
        public void Configure(EntityTypeBuilder<RequestLog> b)
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Note).HasMaxLength(1000);
            b.Property(x => x.ByUsername).HasMaxLength(100);
            b.Property(x => x.FromStage).HasConversion<int?>();
            b.Property(x => x.ToStage).HasConversion<int>();
            b.HasOne(x => x.Request).WithMany(r => r.Logs).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
