namespace Ysa14.Data;

/// <summary>
/// Interface for entities that track historical/audit information.
/// </summary>
public interface IHistoricalEntity
{
    /// <summary>
    /// Gets or sets whether the entity is active (soft delete).
    /// </summary>
    bool IsActive { get; set; }

    /// <summary>
    /// Gets or sets the date when the entity was last modified.
    /// </summary>
    DateTimeOffset ModifiedDate { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who last modified the entity.
    /// </summary>
    Guid ModifiedById { get; set; }

    /// <summary>
    /// Gets or sets the date when the entity was created.
    /// </summary>
    DateTimeOffset CreatedDate { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who created the entity.
    /// </summary>
    Guid CreatedById { get; set; }
}
