using Microsoft.EntityFrameworkCore;
using Ysa14.Data.Models.YSA;

namespace Ysa14.Data.Repository;

public partial class Ysa14DbContext
{
    /// <summary>YSA.vwDirectory: the only data a Member (non-admin) can read. Keyless, read-only.</summary>
    public virtual DbSet<DirectoryView> DirectoryViews { get; set; } = null!;
}
