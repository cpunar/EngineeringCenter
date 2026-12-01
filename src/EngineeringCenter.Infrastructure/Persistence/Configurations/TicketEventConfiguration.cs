using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class TicketEventConfiguration : IEntityTypeConfiguration<TicketEvent>
{
    public void Configure(EntityTypeBuilder<TicketEvent> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ByUsername).HasMaxLength(100);
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.Note).HasMaxLength(2000);
        b.Property(x => x.FromStatus).HasConversion<int?>();
        b.Property(x => x.ToStatus).HasConversion<int?>();
        b.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TicketId, x.At });
    }
}
