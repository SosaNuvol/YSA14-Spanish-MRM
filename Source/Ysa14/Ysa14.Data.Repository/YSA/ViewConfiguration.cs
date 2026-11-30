using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ysa14.Data.Models.YSA;

namespace Ysa14.Data.Repository.YSA;

/// <summary>
/// Views are generated as model classes by AGC but are not part of the generated DbContext, so they are mapped here
/// as keyless entities.
/// </summary>
public class DirectoryViewConfiguration : IEntityTypeConfiguration<DirectoryView>
{
    public void Configure(EntityTypeBuilder<DirectoryView> builder)
    {
        builder.HasNoKey();
        builder.ToView("vwDirectory", "YSA");
    }
}
