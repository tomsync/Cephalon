using System.ComponentModel.DataAnnotations;

namespace Cephalon.Extensions.Models;

/// <summary>
/// Represents a paginated payload returned by collection endpoints.
/// </summary>
public class PaginatedModel<T>
{
    /// <summary>
    /// Gets or sets the total number of items before paging.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int total_items { get; set; }

    /// <summary>
    /// Gets or sets the current page number.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int page_no { get; set; }

    /// <summary>
    /// Gets or sets the current page size.
    /// </summary>
    [Range(1, SieveModel.MaxPageSize)]
    public int page_size { get; set; }

    /// <summary>
    /// Gets or sets the current page items.
    /// </summary>
    public IReadOnlyList<T> list { get; set; } = [];

    /// <summary>
    /// Gets or sets the total number of pages.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int total_pages { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a previous page exists.
    /// </summary>
    public bool has_previous { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a next page exists.
    /// </summary>
    public bool has_next { get; set; }

    /// <summary>
    /// Gets or sets the next page number.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int next_page { get; set; }

    /// <summary>
    /// Gets or sets the previous page number.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int previous_page { get; set; }
}
