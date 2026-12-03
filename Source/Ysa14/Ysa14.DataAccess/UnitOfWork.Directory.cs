using Microsoft.EntityFrameworkCore;
using Ysa14.Data.Models.YSA;

namespace Ysa14.DataAccess;

public partial interface IUnitOfWork
{
    /// <summary>YSA.vwDirectory (read-only): current callings with contact details. The only data Members read.</summary>
    IQueryable<DirectoryView> Directory { get; }

    /// <summary>YSA.vwSpeakerStats (read-only): last talk and recent count per active member. Admins only.</summary>
    IQueryable<SpeakerStatsView> SpeakerStats { get; }
}

public partial class UnitOfWork
{
    /// <inheritdoc />
    public IQueryable<DirectoryView> Directory => _context.DirectoryViews.AsNoTracking();

    /// <inheritdoc />
    public IQueryable<SpeakerStatsView> SpeakerStats => _context.SpeakerStats.AsNoTracking();
}
