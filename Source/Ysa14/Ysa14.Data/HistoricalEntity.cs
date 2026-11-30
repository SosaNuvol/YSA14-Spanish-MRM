using System.ComponentModel.DataAnnotations;

namespace Ysa14.Data;

/// <summary>
/// Base class for entities that track historical/audit information.
/// </summary>
public abstract class HistoricalEntity : IHistoricalEntity
{
    /// <inheritdoc />
    [Required]
    public bool IsActive { get; set; } = true;

    /// <inheritdoc />
    [Required]
    public DateTimeOffset ModifiedDate { get; set; }

    /// <inheritdoc />
    [Required]
    public Guid ModifiedById { get; set; }

    /// <inheritdoc />
    [Required]
    public DateTimeOffset CreatedDate { get; set; }

    /// <inheritdoc />
    [Required]
    public Guid CreatedById { get; set; }
}
