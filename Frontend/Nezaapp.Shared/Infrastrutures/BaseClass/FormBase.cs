using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Logging;
using MudBlazor;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nezaapp.Shared.Infrastrutures.BaseClass;

/// <summary>
/// Reusable CRUD-oriented base class for Blazor forms backed by <see cref="IRestServiceCollection"/>.
/// </summary>
/// <remarks>
/// <para>
/// Always provide an explicit response contract for <typeparamref name="TResponse"/>. Do not use <see cref="object"/>;
/// declare a dedicated response model even when the API only returns a minimal payload.
/// </para>
/// Recommended usage is to keep logic in a dedicated class and let the Razor file focus on UI:
/// <code>
/// public class CreateUserForm : FormBase&lt;CreateUserFormModel, UserResponseModel, ApiNezaService&gt;
/// {
///     protected override void OnInitialized()
///     {
///         Endpoint = "users";
///         SubmitType = SubmitType.Create;
///         base.OnInitialized();
///     }
/// }
/// 
/// // CreateUserForm.razor
/// @inherits CreateUserForm
///
/// &lt;EditForm EditContext="@EditContext"&gt;
///     &lt;DataAnnotationsValidator /&gt;
///     ...
/// &lt;/EditForm&gt;
/// </code>
/// </remarks>
public abstract class FormBase<TModel, TResponse, TApi> : ComponentBase, IDisposable
    where TApi : class, IRestServiceCollection
{
    private EditContext? _editContext;
    private ValidationMessageStore? _validationMessageStore;
    private TModel? _initialModel;

    [Parameter]
    public string Endpoint { get; set; } = string.Empty;

    [Parameter]
    public string? EndpointPost { get; set; }

    [Parameter]
    public string? EndpointPut { get; set; }

    [Parameter]
    public string? EndpointGet { get; set; }

    [Parameter]
    public bool GetFromServer { get; set; }

    [Parameter]
    public SubmitType SubmitType { get; set; } = SubmitType.Auto;

    [Parameter]
    public string ModelKeyName { get; set; } = "id";

    [Parameter]
    public bool NoKeyPath { get; set; }

    [Parameter]
    public EventCallback<ResultModel<TResponse>> OnAfterSubmitted { get; set; }

    [Parameter]
    public EventCallback<bool> OnAfterRendered { get; set; }

    [Parameter]
    public EventCallback OnAfterInitialized { get; set; }

    [Parameter]
    public EventCallback OnAfterReset { get; set; }

    [Parameter]
    public bool DisplaySnackbar { get; set; } = true;

    [Parameter]
    public string? Key { get; set; }

    [Parameter]
    public string[]? KeyIgnoreDefaults { get; set; }

    [Parameter]
    public bool ReadOnly { get; set; }

    [Parameter]
    public TModel Model { get; set; } = default!;

    [Parameter]
    public string? DisplayMessage { get; set; }

    [Parameter]
    public bool ClearModelAfterSubmit { get; set; }

    [Inject]
    protected TApi Api { get; private set; } = default!;

    [Inject]
    protected ISnackbar Snackbar { get; private set; } = default!;

    [Inject]
    protected ILogger<FormBase<TModel, TResponse, TApi>> Logger { get; private set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; private set; } = default!;

    protected EditContext? EditContext
    {
        get => _editContext;
        private set
        {
            DetachEditContext();
            _editContext = value;

            if (_editContext is null)
            {
                _validationMessageStore = null;
                return;
            }

            _validationMessageStore = new ValidationMessageStore(_editContext);
            _editContext.OnFieldChanged += HandleFieldChanged;
        }
    }

    protected IReadOnlyList<Error> ServerErrors { get; private set; } = [];
    protected bool Loading { get; private set; } = true;
    protected bool Disabled { get; private set; } = true;
    protected bool IsSubmitting { get; private set; }
    protected bool IsDirty { get; private set; }
    protected bool IsBlocked { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        EnsureResponseModelType();
        await InitializeModelAsync();
        InitializeEditContext();
        UpdateDisabledState();

        Loading = false;
        await OnAfterInitialized.InvokeAsync();
        await base.OnInitializedAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await OnAfterRendered.InvokeAsync(firstRender);
    }

    protected virtual void NavigateTo(string endpoint)
        => Navigation.NavigateTo(endpoint);

    protected virtual Task<bool> ValidateAsync()
        => Task.FromResult(ReadOnly || EditContext?.Validate() != false);

    protected virtual object GetSubmitModel()
        => Model!;

    protected virtual ApiRequestOptions? CreateRequestOptions()
        => null;

    protected virtual Task OnSubmitSucceededAsync(ResultModel<TResponse> result, CancellationToken cancellationToken)
        => Task.CompletedTask;

    protected virtual Task OnSubmitFailedAsync(ResultModel<TResponse>? result, CancellationToken cancellationToken)
        => Task.CompletedTask;

    protected async Task ResetAsync()
    {
        if (_initialModel is null)
            return;

        Model = CloneModel(_initialModel);
        InitializeEditContext();
        ClearServerErrors();
        IsDirty = false;
        UpdateDisabledState();
        await OnAfterReset.InvokeAsync();
        await InvokeAsync(StateHasChanged);
    }

    protected void BlockSubmit(bool blocked)
    {
        IsBlocked = blocked;
        UpdateDisabledState();
    }

    protected virtual async Task<ResultModel<TResponse>?> SubmitAsync(CancellationToken cancellationToken = default)
    {
        return await HandleSubmitAsync(cancellationToken); 
    }

    protected virtual async Task<ResultModel<TResponse>?> HandleSubmitAsync(CancellationToken cancellationToken = default)
    {
        if (Loading || IsSubmitting || ReadOnly || IsBlocked)
            return null;

        ClearServerErrors();

        var isValid = await ValidateAsync();
        if (!isValid)
        {
            UpdateDisabledState();
            return null;
        }

        IsSubmitting = true;
        Loading = true;
        UpdateDisabledState();

        try
        {
            var result = await SubmitCoreAsync(cancellationToken);
            if (IsSuccessResult(result))
            {
                HandleSuccessfulSubmit();
                await OnAfterSubmitted.InvokeAsync(result!);
                await OnSubmitSucceededAsync(result!, cancellationToken);

                if (DisplaySnackbar)
                    Snackbar.Add(DisplayMessage ?? result!.message, Severity.Success);
            }
            else
            {
                HandleFailedSubmit(result);
                await OnSubmitFailedAsync(result, cancellationToken);
            }

            return result;
        }
        finally
        {
            IsSubmitting = false;
            Loading = false;
            UpdateDisabledState();
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task InitializeModelAsync()
    {
        var endpointWithKey = BuildEndpointWithResolvedKey(EndpointGet ?? Endpoint);
        var hasKey = HasResolvedKey(out _);

        if (GetFromServer)
        {
            if (SubmitType == SubmitType.Update || hasKey)
            {
                Model = await LoadModelFromServerAsync(endpointWithKey) ?? CreateSafeInstance<TModel>();
            }
            else
            {
                Model = CreateSafeInstance<TModel>();
            }
        }
        else if (SubmitType == SubmitType.Create)
        {
            Model = CreateSafeInstance<TModel>();
        }
        else if (Model is null && hasKey)
        {
            Model = await LoadModelFromServerAsync(endpointWithKey) ?? CreateSafeInstance<TModel>();

            if (SubmitType == SubmitType.Auto)
                SubmitType = SubmitType.Update;
        }
        else if (Model is null)
        {
            Model = CreateSafeInstance<TModel>();
        }

        _initialModel = CloneModel(Model);
    }

    private async Task<TModel?> LoadModelFromServerAsync(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return default;

        var result = await Api.Get<ResultModel<TModel>>(endpoint, CreateRequestOptions());
        return IsSuccessResult(result) ? result!.data : default;
    }

    private async Task<ResultModel<TResponse>?> SubmitCoreAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Endpoint) &&
            string.IsNullOrWhiteSpace(EndpointPost) &&
            string.IsNullOrWhiteSpace(EndpointPut))
        {
            HandleNoEndpointConfigured();
            return null;
        }

        var payload = GetSubmitModel();
        var requestOptions = CreateRequestOptions();
        var shouldUsePut = ShouldUsePut();
        var endpoint = shouldUsePut
            ? ResolveSubmitEndpoint(EndpointPut ?? Endpoint, includeResolvedKey: !NoKeyPath)
            : ResolveSubmitEndpoint(EndpointPost ?? Endpoint, includeResolvedKey: false);

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            HandleNoEndpointConfigured();
            return null;
        }

        return shouldUsePut
            ? await Api.Put<ResultModel<TResponse>>(endpoint, payload, requestOptions, cancellationToken)
            : await Api.Post<ResultModel<TResponse>>(endpoint, payload, requestOptions, cancellationToken);
    }

    private void InitializeEditContext()
    {
        if (ReadOnly || Model is null)
        {
            EditContext = null;
            return;
        }

        EditContext = new EditContext(Model!);
        ClearServerErrors();
    }

    private void HandleFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        IsDirty = true;
        ClearServerErrors();
        UpdateDisabledState();
    }

    private void HandleSuccessfulSubmit()
    {
        ClearServerErrors();
        IsDirty = false;

        if (ClearModelAfterSubmit)
            Model = CreateSafeInstance<TModel>();

        _initialModel = CloneModel(Model);
        InitializeEditContext();
    }

    private void HandleFailedSubmit(ResultModel<TResponse>? result)
    {
        if (result?.errors?.Count > 0)
            ApplyServerErrors(result.errors);

        if (!DisplaySnackbar)
        {
            if (result is not null)
                Logger.LogError("Form submit failed with status code {status_code}: {message}", result.status_code, result.message);
            else
                Logger.LogError("Form submit failed without a server response.");

            return;
        }

        if (result is null)
        {
            Snackbar.Add(DisplayMessage ?? "Unhandled, no response from server", Severity.Error);
            return;
        }

        var severity = result.status_code >= 500 ? Severity.Error : Severity.Warning;
        Snackbar.Add(DisplayMessage ?? result.message, severity);
    }

    private void HandleNoEndpointConfigured()
    {
        if (DisplaySnackbar)
            Snackbar.Add("Form endpoint is not configured.", Severity.Warning);
        else
            Logger.LogWarning("Form endpoint is not configured for {form_type}.", GetType().Name);
    }

    private void ApplyServerErrors(IReadOnlyList<Error> errors)
    {
        ServerErrors = errors;

        if (EditContext is null || _validationMessageStore is null)
            return;

        _validationMessageStore.Clear();

        foreach (var error in errors)
        {
            var fieldName = ResolveFieldName(error.key);
            _validationMessageStore.Add(
                new FieldIdentifier(Model!, fieldName ?? string.Empty),
                error.message);
        }

        EditContext.NotifyValidationStateChanged();
    }

    private string? ResolveFieldName(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || Model is null)
            return string.Empty;

        var modelType = Model.GetType();
        var properties = modelType.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        foreach (var property in properties)
        {
            if (string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase))
                return property.Name;

            var jsonName = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                ?? Api.SerializerOptions.PropertyNamingPolicy?.ConvertName(property.Name);

            if (!string.IsNullOrWhiteSpace(jsonName) &&
                string.Equals(jsonName, key, StringComparison.OrdinalIgnoreCase))
            {
                return property.Name;
            }
        }

        return string.Empty;
    }

    private void ClearServerErrors()
    {
        ServerErrors = [];

        if (_validationMessageStore is null || EditContext is null)
            return;

        _validationMessageStore.Clear();
        EditContext.NotifyValidationStateChanged();
    }

    private bool ShouldUsePut()
    {
        return SubmitType switch
        {
            SubmitType.Update => true,
            SubmitType.Create => false,
            _ => HasResolvedKey(out _)
        };
    }

    private string ResolveSubmitEndpoint(string endpoint, bool includeResolvedKey)
    {
        if (!includeResolvedKey || !HasResolvedKey(out var keyValue))
            return endpoint;

        return AppendKey(endpoint, keyValue);
    }

    private string BuildEndpointWithResolvedKey(string endpoint)
    {
        if (!HasResolvedKey(out var keyValue))
            return endpoint;

        return AppendKey(endpoint, keyValue);
    }

    private bool HasResolvedKey(out string keyValue)
    {
        keyValue = string.Empty;

        if (TryGetModelKey(out var modelKey))
        {
            keyValue = modelKey;
            return true;
        }

        if (!string.IsNullOrWhiteSpace(Key) && !IsDefaultKey(Key))
        {
            keyValue = Key;
            return true;
        }

        return false;
    }

    private bool TryGetModelKey(out string keyValue)
    {
        keyValue = string.Empty;

        if (Model is null || string.IsNullOrWhiteSpace(ModelKeyName))
            return false;

        var property = Model.GetType().GetProperty(ModelKeyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        if (property is null || !property.CanRead)
            return false;

        var rawValue = property.GetValue(Model);
        if (rawValue is null || IsDefaultValue(rawValue, property.PropertyType))
            return false;

        keyValue = rawValue.ToString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(keyValue);
    }

    private bool IsDefaultKey(string? key)
        => string.IsNullOrWhiteSpace(key) || (KeyIgnoreDefaults?.Contains(key, StringComparer.Ordinal) ?? false);

    private bool IsDefaultValue(object value, Type valueType)
    {
        var stringValue = value.ToString();
        if (!string.IsNullOrWhiteSpace(stringValue) &&
            KeyIgnoreDefaults?.Contains(stringValue, StringComparer.Ordinal) == true)
        {
            return true;
        }

        if (valueType == typeof(string))
            return string.IsNullOrWhiteSpace(stringValue);

        if (!valueType.IsValueType)
            return false;

        var defaultValue = Activator.CreateInstance(valueType);
        return Equals(value, defaultValue);
    }

    private static bool IsSuccessResult<TResult>(ResultModel<TResult>? result)
        => result is not null && result.status_code is >= 200 and < 300;

    private static void EnsureResponseModelType()
    {
        if (typeof(TResponse) == typeof(object))
        {
            throw new InvalidOperationException(
                $"{typeof(FormBase<TModel, TResponse, TApi>).Name} requires an explicit response model for {typeof(TResponse).Name}. " +
                "Replace object with a defined contract type.");
        }
    }

    private static string AppendKey(string endpoint, string key)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key))
            return endpoint;

        return endpoint.Contains('?', StringComparison.Ordinal)
            ? $"{endpoint}{key}"
            : $"{endpoint.TrimEnd('/')}/{key}";
    }

    private TModel CloneModel(TModel model)
    {
        if (model is null)
            return default!;

        if (typeof(TModel) == typeof(string) || typeof(TModel).IsValueType)
            return model;

        var json = JsonSerializer.Serialize(model, Api.SerializerOptions);
        return JsonSerializer.Deserialize<TModel>(json, Api.SerializerOptions)!;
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

    private void UpdateDisabledState()
    {
        Disabled = ReadOnly || Loading || IsSubmitting || IsBlocked;
    }

    private void DetachEditContext()
    {
        if (_editContext is not null)
            _editContext.OnFieldChanged -= HandleFieldChanged;
    }

    public void Dispose()
    {
        DetachEditContext();
        GC.SuppressFinalize(this);
    }
}

public enum SubmitType
{
    Auto,
    Create,
    Update
}
