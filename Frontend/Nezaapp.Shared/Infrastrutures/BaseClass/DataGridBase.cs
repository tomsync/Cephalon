using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using MudBlazor;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using Nezaapp.Shared.Utilities;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Nezaapp.Shared.Infrastrutures.BaseClass;

/// <summary>
/// Reusable MudBlazor data grid base class with server-side paging, filtering, sorting, and selection support.
/// </summary>
/// <remarks>
/// Recommended usage is to keep the logic in a dedicated class and let the Razor file focus on UI:
/// <code>
/// public class UsersGridBase : DataGridBase&lt;CreateUserFormModel, UserResponse, ApiNezaService&gt;
/// {
///     protected override Task&lt;ResultModel&lt;PaginatedResult&lt;UserResponse&gt;&gt;?&gt; RequestPageAsync(
///         SieveModel sieve,
///         CancellationToken cancellationToken)
///         =&gt; Api.ListUsersAsync(sieve, cancellationToken);
/// }
/// </code>
/// </remarks>
public abstract class DataGridBase<TModel, TGrid, TApi> : ComponentBase
    where TApi : class, IRestServiceCollection
{
    private bool _loadRequested;
    private string _searchText = string.Empty;

    [Parameter]
    public string Endpoint { get; set; } = string.Empty;

    [Parameter]
    public string? DisplayMessage { get; set; }

    [Parameter]
    public string SearchPlaceholder { get; set; } = "Search";

    [Parameter]
    public string? ActiveRowClass { get; set; }

    [Parameter]
    public bool AutoLoad { get; set; } = true;

    [Parameter]
    public EventCallback<TGrid?> SelectedItemChanged { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyList<TGrid>> Loaded { get; set; }

    [Inject]
    protected TApi Api { get; private set; } = default!;

    [Inject]
    protected ISnackbar Snackbar { get; private set; } = default!;

    [Inject]
    protected ILogger<DataGridBase<TModel, TGrid, TApi>> Logger { get; private set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; private set; } = default!;

    protected MudDataGrid<TGrid>? DataGrid { get; set; }
    protected IReadOnlyList<TGrid> Items { get; private set; } = [];
    protected HashSet<TGrid> SelectedItems { get; } = [];
    protected TGrid? SelectedItem { get; private set; }
    protected TModel FormContext { get; set; } = CreateSafeInstance<TModel>();
    protected SieveModel CurrentSieve { get; private set; } = new();
    protected bool IsLoading { get; private set; }
    protected bool VisibleModalForm { get; set; }
    protected bool VisibleModalView { get; set; }
    protected bool VisibleModalSimple { get; set; }
    protected SubmitType SubmitType { get; set; } = SubmitType.Auto;
    protected bool MultiSelection { get; set; }
    protected bool Dense { get; set; }
    protected bool Striped { get; set; }
    protected bool Bordered { get; set; } = true;
    protected bool Hover { get; set; } = true;
    protected DataGridFilterMode FilterMode { get; set; } = DataGridFilterMode.Simple;
    protected int[] PageSizeOptions { get; set; } = [10, 25, 50, 100];
    protected string LoadingMessage { get; set; } = "Loading data...";
    protected string NoRecordsMessage { get; set; } = "No records found.";
    protected int TotalItems { get; private set; }

    protected string SearchText
    {
        get => _searchText;
        set => _searchText = value ?? string.Empty;
    }

    protected override Task OnInitializedAsync()
    {
        _loadRequested = AutoLoad;
        return base.OnInitializedAsync();
    }

    public async Task ReloadAsync(
        bool clearSearch = false,
        bool clearFilters = false,
        CancellationToken cancellationToken = default)
    {
        if (clearSearch)
            SearchText = string.Empty;

        _loadRequested = true;

        if (clearFilters && DataGrid is not null)
            await DataGrid.ClearFiltersAsync();

        if (DataGrid is not null)
        {
            await DataGrid.ReloadServerData();
            return;
        }

        await InvokeAsync(StateHasChanged);
        await Task.CompletedTask;
    }

    protected virtual void NavigateTo(string endpoint)
        => Navigation.NavigateTo(endpoint);

    protected virtual void ShowSimpleDialog()
        => VisibleModalSimple = true;

    protected virtual void ShowCreateDialog()
    {
        SubmitType = SubmitType.Create;
        FormContext = CreateSafeInstance<TModel>();
        VisibleModalForm = true;
    }

    protected virtual async Task ShowEditDialogAsync(TGrid item, bool force = false)
    {
        if (item is null)
            return;

        SubmitType = SubmitType.Update;
        FormContext = MapToFormModel(item);
        VisibleModalForm = true;
        await SetSelectedItemAsync(item);
    }

    protected virtual async Task ShowViewDialogAsync(TGrid item)
    {
        if (item is null)
            return;

        FormContext = MapToFormModel(item);
        VisibleModalView = true;
        await SetSelectedItemAsync(item);
    }

    protected virtual async Task AfterDeleteAsync(ResultModel<bool>? response, CancellationToken cancellationToken = default)
    {
        if (response?.status_code is >= 200 and < 300 && response.data)
        {
            Snackbar.Add(DisplayMessage ?? "Delete completed.", Severity.Success);
            await ReloadAsync(cancellationToken: cancellationToken);
            return;
        }

        if (response is not null)
        {
            Snackbar.Add(DisplayMessage ?? response.message, MapSeverity(response.status_code));
            return;
        }

        Snackbar.Add(DisplayMessage ?? "Unhandled error, please try again.", Severity.Error);
    }

    protected virtual Task HandleSearchKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Code is "Enter" or "NumpadEnter")
            return SubmitSearchAsync();

        return Task.CompletedTask;
    }

    protected virtual Task SubmitSearchAsync()
        => ReloadAsync();

    protected virtual Task<ApiRequestOptions?> CreateRequestOptionsAsync(CancellationToken cancellationToken)
        => Task.FromResult<ApiRequestOptions?>(null);

    protected virtual async Task<ResultModel<PaginatedResult<TGrid>>?> RequestPageAsync(
        SieveModel sieve,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Endpoint))
            return ResultModel.Ok(new PaginatedResult<TGrid>([], 0, sieve.page, sieve.page_size));

        var requestOptions = await CreateRequestOptionsAsync(cancellationToken);
        var endpoint = SieveQueryStringBuilder.Build(Endpoint, sieve);
        return await Api.Get<ResultModel<PaginatedResult<TGrid>>>(endpoint, requestOptions, cancellationToken);
    }

    protected virtual Task BeforeLoadAsync(SieveModel sieve, CancellationToken cancellationToken)
        => Task.CompletedTask;

    protected virtual Task<PaginatedResult<TGrid>> AfterLoadAsync(
        PaginatedResult<TGrid> page,
        CancellationToken cancellationToken)
        => Task.FromResult(page);

    protected virtual TModel MapToFormModel(TGrid item)
    {
        if (item is TModel typedItem)
            return typedItem;

        return CreateSafeInstance<TModel>();
    }

    protected virtual string ResolveQueryPropertyName(string propertyName)
        => propertyName;

    protected virtual async Task HandleRowClickAsync(DataGridRowClickEventArgs<TGrid> args)
    {
        await SetSelectedItemAsync(args.Item);
        await OnRowClickedAsync(args.Item);
    }

    protected Task HandleSelectedItemChangedAsync(TGrid? item)
        => SetSelectedItemAsync(item);

    protected virtual Task OnRowClickedAsync(TGrid item)
        => Task.CompletedTask;

    protected virtual string GetRowClass(TGrid item, int rowNumber)
    {
        if (SelectedItem is null)
            return string.Empty;

        return EqualityComparer<TGrid>.Default.Equals(SelectedItem, item)
            ? ActiveRowClass ?? string.Empty
            : string.Empty;
    }

    protected virtual async Task<GridData<TGrid>> LoadServerDataAsync(
        GridState<TGrid> state,
        CancellationToken cancellationToken)
    {
        if (!_loadRequested)
            return new GridData<TGrid> { Items = Items, TotalItems = TotalItems };

        var sieve = BuildSieveModel(state);
        CurrentSieve = sieve;
        IsLoading = true;

        try
        {
            await BeforeLoadAsync(sieve, cancellationToken);

            var response = await RequestPageAsync(sieve, cancellationToken);
            if (response?.status_code is >= 200 and < 300 && response.data is not null)
            {
                var page = await AfterLoadAsync(response.data, cancellationToken);
                Items = page.list;
                TotalItems = page.total_items;
                await Loaded.InvokeAsync(Items);

                if (SelectedItem is not null && !Items.Contains(SelectedItem))
                    await SetSelectedItemAsync(default);

                return new GridData<TGrid>
                {
                    Items = Items,
                    TotalItems = TotalItems
                };
            }

            Items = [];
            TotalItems = 0;
            await OnLoadFailedAsync(response);
            return new GridData<TGrid> { Items = Items, TotalItems = TotalItems };
        }
        catch (Exception ex)
        {
            Items = [];
            TotalItems = 0;
            Logger.LogError(ex, "Unable to load grid data for {grid_type}.", GetType().Name);
            Snackbar.Add(DisplayMessage ?? "Unable to load data.", Severity.Error);
            return new GridData<TGrid> { Items = Items, TotalItems = TotalItems };
        }
        finally
        {
            IsLoading = false;
        }
    }

    protected static Severity MapSeverity(int statusCode)
    {
        if (statusCode is >= 200 and < 300)
            return Severity.Success;

        if (statusCode is >= 400 and < 500)
            return Severity.Warning;

        if (statusCode is >= 500 and < 600)
            return Severity.Error;

        return Severity.Info;
    }

    protected static T CreateSafeInstance<T>()
    {
        var type = typeof(T);

        if (type == typeof(string))
            return (T)(object)string.Empty;

        if (type.IsValueType)
            return default!;

        if (type.IsAbstract || type.IsInterface)
            return default!;

        if (type.GetConstructor(Type.EmptyTypes) is not null)
            return (T)Activator.CreateInstance(type)!;

        return default!;
    }

    private async Task OnLoadFailedAsync(ResultModel<PaginatedResult<TGrid>>? response)
    {
        if (response is null)
        {
            Snackbar.Add(DisplayMessage ?? "No response from server.", Severity.Error);
            return;
        }

        Logger.LogWarning(
            "Grid load failed for {grid_type} with status code {status_code}: {message}",
            GetType().Name,
            response.status_code,
            response.message);

        Snackbar.Add(DisplayMessage ?? response.message, MapSeverity(response.status_code));
        await Task.CompletedTask;
    }

    private SieveModel BuildSieveModel(GridState<TGrid> state)
    {
        return new SieveModel
        {
            page = state.Page + 1,
            page_size = state.PageSize < 1 ? SieveModel.DefaultPageSize : state.PageSize,
            sorts = BuildSortExpression(state),
            filters = BuildFilterExpression(state),
            search = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText
        }.Normalize();
    }

    private string? BuildSortExpression(GridState<TGrid> state)
    {
        if (state.SortDefinitions is null || state.SortDefinitions.Count == 0)
            return null;

        var parts = state.SortDefinitions
            .Select(definition =>
            {
                var sortBy = ResolveQueryPropertyName(definition.SortBy);
                if (string.IsNullOrWhiteSpace(sortBy))
                    return null;

                return definition.Descending ? $"-{sortBy}" : sortBy;
            })
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .ToArray();

        return parts.Length == 0 ? null : string.Join(",", parts);
    }

    private string? BuildFilterExpression(GridState<TGrid> state)
    {
        if (state.FilterDefinitions is null || state.FilterDefinitions.Count == 0)
            return null;

        var parts = state.FilterDefinitions
            .Select(BuildFilterExpression)
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .ToArray();

        return parts.Length == 0 ? null : string.Join(",", parts);
    }

    private string? BuildFilterExpression(IFilterDefinition<TGrid> filter)
    {
        if (filter.Column is null)
            return null;

        if (string.IsNullOrWhiteSpace(filter.Column.PropertyName))
            return null;

        var propertyName = ResolveQueryPropertyName(filter.Column.PropertyName);
        if (string.IsNullOrWhiteSpace(propertyName))
            return null;

        var operation = TranslateFilterOperator(filter.Operator, filter.Value);
        if (string.IsNullOrWhiteSpace(operation))
            return null;

        if (!TryFormatFilterValue(filter.Value, out var rawValue))
            return null;

        return $"{propertyName}{operation}{EscapeFilterValue(rawValue)}";
    }

    private static string? TranslateFilterOperator(object? operatorValue, object? rawValue)
    {
        var normalized = (operatorValue?.ToString() ?? string.Empty)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        var isString = rawValue is string;

        return normalized switch
        {
            "contains" => "@=*",
            "notcontains" => "!@=*",
            "startswith" => "_=*",
            "endswith" => "_-=*",
            "equal" or "equals" => isString ? "==*" : "==",
            "notequal" or "notequals" => isString ? "!=*" : "!=",
            "greaterthan" => ">",
            "greaterthanorequal" or "greaterthanorequalto" => ">=",
            "lessthan" => "<",
            "lessthanorequal" or "lessthanorequalto" => "<=",
            _ => null
        };
    }

    private static bool TryFormatFilterValue(object? value, out string formatted)
    {
        formatted = string.Empty;

        if (value is null)
            return false;

        switch (value)
        {
            case string stringValue when !string.IsNullOrWhiteSpace(stringValue):
                formatted = stringValue;
                return true;

            case DateTime dateTime:
                formatted = dateTime.ToString("O", CultureInfo.InvariantCulture);
                return true;

            case DateTimeOffset dateTimeOffset:
                formatted = dateTimeOffset.ToString("O", CultureInfo.InvariantCulture);
                return true;

            case DateOnly dateOnly:
                formatted = dateOnly.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return true;

            case TimeOnly timeOnly:
                formatted = timeOnly.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
                return true;

            case IFormattable formattable:
                formatted = formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty;
                return !string.IsNullOrWhiteSpace(formatted);

            default:
                formatted = value.ToString() ?? string.Empty;
                return !string.IsNullOrWhiteSpace(formatted);
        }
    }

    private static string EscapeFilterValue(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        var requiresBrackets = value.IndexOfAny(['|', ',', '[', ']', '(', ')']) >= 0;
        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("|", "\\|", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal)
            .Replace("]", "\\]", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);

        return requiresBrackets ? $"[{escaped}]" : escaped;
    }

    private async Task SetSelectedItemAsync(TGrid? item)
    {
        SelectedItem = item;
        SelectedItems.Clear();

        if (item is not null)
            SelectedItems.Add(item);

        await SelectedItemChanged.InvokeAsync(item);
        await InvokeAsync(StateHasChanged);
    }
}
