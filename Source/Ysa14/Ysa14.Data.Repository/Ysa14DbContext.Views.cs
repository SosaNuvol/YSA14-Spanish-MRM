using Microsoft.EntityFrameworkCore;
using Ysa14.Data.Models.YSA;

namespace Ysa14.Data.Repository;

public partial class Ysa14DbContext
{
    /// <summary>YSA.vwDirectory: the only data a Member (non-admin) can read. Keyless, read-only.</summary>
    public virtual DbSet<DirectoryView> DirectoryViews { get; set; } = null!;

    /// <summary>YSA.vwSpeakerStats: per active member, last talk and how many in 12 months. Admins only. Keyless, read-only.</summary>
    public virtual DbSet<SpeakerStatsView> SpeakerStats { get; set; } = null!;
}
