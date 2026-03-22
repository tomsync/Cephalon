using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Cephalon.Extensions.Models;

/// <summary>
/// Represents a query model for filtering, sorting, searching, and paging collection endpoints.
/// </summary>
public class SieveModel
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 250;

    /// <summary>
    /// Gets or sets the 1-based page number.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int page { get; set; } = DefaultPage;

    /// <summary>
    /// Gets or sets the page size.
    /// </summary>
    [Range(1, MaxPageSize)]
    public int page_size { get; set; } = DefaultPageSize;

    /// <summary>
    /// Gets or sets the filter expression.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? filters { get; set; }

    /// <summary>
    /// Gets or sets the sort expression.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? sorts { get; set; }

    /// <summary>
    /// Gets or sets a free-text search term.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? search { get; set; }

    /// <summary>
    /// Normalizes paging values to safe defaults.
    /// </summary>
    public SieveModel Normalize(int defaultPageSize = DefaultPageSize, int maxPageSize = MaxPageSize)
    {
        page = page < DefaultPage ? DefaultPage : page;

        if (page_size < 1)
            page_size = defaultPageSize;

        if (page_size > maxPageSize)
            page_size = maxPageSize;

        return this;
    }
}
