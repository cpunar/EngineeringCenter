using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringCenter.Infrastructure.Persistence.Configurations;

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
