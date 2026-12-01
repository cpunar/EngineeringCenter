using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class TicketReportConfiguration : IEntityTypeConfiguration<TicketReport>
{
    public void Configure(EntityTypeBuilder<TicketReport> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Text).HasMaxLength(8000).IsRequired();
        b.Property(x => x.ByUsername).HasMaxLength(100);
        b.Property(x => x.Kind).HasConversion<int>();
        b.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
    }
}
