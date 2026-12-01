using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

public class PartRequestConfiguration : IEntityTypeConfiguration<PartRequest>
{
    public void Configure(EntityTypeBuilder<PartRequest> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.RequestedByUsername).HasMaxLength(100).IsRequired();
        b.Property(x => x.TicketNumber).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.DecidedByUsername).HasMaxLength(100);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<int>();
        b.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.Status });
    }
}
