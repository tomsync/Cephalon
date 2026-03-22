namespace Cephalon.Extensions;

/// <summary>
/// Marks a model property as filterable and/or sortable by sieve-style query operations.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class SieveAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the external query name used by clients. When omitted, the property name is used.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether the property can be used in filters.
    /// </summary>
    public bool CanFilter { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the property can be used in sorts.
    /// </summary>
    public bool CanSort { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the property participates in free-text search.
    /// </summary>
    public bool CanSearch { get; init; }
}
