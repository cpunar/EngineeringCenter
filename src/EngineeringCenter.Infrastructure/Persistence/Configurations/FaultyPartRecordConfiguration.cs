using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class FaultyPartRecordConfiguration : IEntityTypeConfiguration<FaultyPartRecord>
{
    public void Configure(EntityTypeBuilder<FaultyPartRecord> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.Property(x => x.TicketNumber).HasMaxLength(100);
        b.Property(x => x.ReturnedByUsername).HasMaxLength(100);
        b.Property(x => x.RecordedByUsername).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
    }
}
