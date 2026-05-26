namespace TheatreERP.Domain.Entities;

/// <summary>
/// Abstract base class for all domain entities.
/// Provides audit trail fields and soft-delete support for every table.
/// </summary>
public abstract class BaseEntity
{
    /// <summary>Globally unique primary key.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>UTC timestamp set when the record is first persisted.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>UTC timestamp updated on every subsequent save.</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Identity user ID of the creator.</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Identity user ID of the last editor.</summary>
    public string? UpdatedBy { get; set; }

    /// <summary>
    /// Soft-delete flag. When <c>true</c> the row is excluded from all
    /// standard queries via a global EF Core query filter.
    /// </summary>
    public bool IsDeleted { get; set; } = false;
}
