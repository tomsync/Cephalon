using System.Text.Json.Serialization;

namespace Cephalon.Extensions.Models;

/// <summary>
/// Represents a paginated result set.
/// </summary>
[Serializable]
public class PaginatedResult<T> : PaginatedResultBase<T>
{
    [JsonConstructor]
    public PaginatedResult()
    {
        list = [];
    }

    public PaginatedResult(IEnumerable<T>? items)
    {
        list = items?.ToArray() ?? [];
    }

    public PaginatedResult(IEnumerable<T>? items, int totalItems, int pageNumber, int pageSize)
        : base(totalItems, pageNumber, pageSize)
    {
        list = items?.ToArray() ?? [];
    }
}
