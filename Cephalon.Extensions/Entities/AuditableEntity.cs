namespace Cephalon.Extensions.Entities;

public interface IAuditableEntity
{
    DateTimeOffset created_at { get; set; }
    string? created_by { get; set; }
    DateTimeOffset? updated_at { get; set; }
    string? updated_by { get; set; }
    DateTimeOffset? deleted_at { get; set; }
    string? deleted_by { get; set; }
}

public abstract class AuditableEntity : IAuditableEntity
{
    public DateTimeOffset created_at { get; set; } = DateTimeOffset.UtcNow;
    public string? created_by { get; set; }
    public DateTimeOffset? updated_at { get; set; }
    public string? updated_by { get; set; }
    public DateTimeOffset? deleted_at { get; set; }
    public string? deleted_by { get; set; }

    public void MarkDeleted(string? actorId, DateTimeOffset? deletedAt = null)
    {
        deleted_at = deletedAt ?? DateTimeOffset.UtcNow;
        deleted_by = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim();
    }

    public void Restore()
    {
        deleted_at = null;
        deleted_by = null;
    }
}
