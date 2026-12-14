namespace Tholana.Api.Models;

/// <summary>A photograph kept inside the database (used when PhotoStorage:Mode is "Database").</summary>
public sealed class StoredPhoto
{
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public byte[] Content { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
