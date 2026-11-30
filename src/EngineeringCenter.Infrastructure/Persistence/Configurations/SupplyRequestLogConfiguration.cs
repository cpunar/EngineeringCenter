using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class SupplyRequestLogConfiguration : IEntityTypeConfiguration<SupplyRequestLog>
{
    public void Configure(EntityTypeBuilder<SupplyRequestLog> b)
    {
        b.ToTable("RequestLogs");   // keeps the original table name after the class rename
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.ByUsername).HasMaxLength(100);
        b.Property(x => x.FromStage).HasConversion<int?>();
        b.Property(x => x.ToStage).HasConversion<int>();
        b.HasOne(x => x.Request).WithMany(r => r.Logs).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
    }
}
