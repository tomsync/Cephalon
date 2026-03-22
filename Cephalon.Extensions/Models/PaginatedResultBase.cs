using System.Text.Json.Serialization;

namespace Cephalon.Extensions.Models;

/// <summary>
/// Provides common calculation helpers for paginated payloads.
/// </summary>
public class PaginatedResultBase<T> : PaginatedModel<T>
{
    [JsonConstructor]
    public PaginatedResultBase()
    {
    }

    public PaginatedResultBase(int totalItems, int pageNumber, int pageSize)
    {
        Calculate(totalItems, pageNumber, pageSize);
    }

    public void Calculate()
    {
        if (page_size < 1)
            page_size = SieveModel.DefaultPageSize;

        total_pages = total_items == 0
            ? 0
            : (int)Math.Ceiling(total_items / (double)page_size);

        has_previous = page_no > 1;
        has_next = total_pages > 0 && page_no < total_pages;
        next_page = has_next ? page_no + 1 : Math.Max(page_no, total_pages == 0 ? 1 : total_pages);
        previous_page = has_previous ? page_no - 1 : 1;
    }

    public void Calculate(int totalItems, int pageNumber, int pageSize)
    {
        total_items = totalItems < 0 ? 0 : totalItems;
        page_no = pageNumber < 1 ? SieveModel.DefaultPage : pageNumber;
        page_size = pageSize < 1 ? SieveModel.DefaultPageSize : pageSize;
        Calculate();
    }
}
