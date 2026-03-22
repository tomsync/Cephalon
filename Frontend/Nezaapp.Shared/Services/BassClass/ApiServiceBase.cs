using Cephalon.Extensions;
using Cephalon.Extensions.Definations;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Nezaapp.Shared.Services.BassClass;

public abstract class ApiServiceBase : IRestServiceCollection
{
    private readonly IServiceProvider _serviceProvider;

    protected HttpClient _httpClient;

    protected ApiServiceBase(HttpClient httpClient, IServiceProvider serviceProvider)
    {
        _httpClient = httpClient;
        _serviceProvider = serviceProvider;
    }

    public Dictionary<string, string> RequestHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);
    public JsonSerializerOptions SerializerOptions { get; set; } = new(JsonSerializerDefaults.Web);
    public bool UseHttpOriginal { get; set; }
    public bool NoCache { get; set; }
    public AuthenticationHeaderValue? AuthenticationHeader { get; set; }
    public ApiBearerMode BearerMode { get; set; } = ApiBearerMode.None;
    public TimeZoneInfo Timezone { get; set; } = TimeZoneInfo.Local;
    public string ContentType { get; set; } = "application/json";

    public virtual void SetBaseAddress(Uri uri, bool createNewClient = true)
    {
        if (createNewClient)
            _httpClient = new HttpClient { BaseAddress = uri };
        else
            _httpClient.BaseAddress = uri;
    }

    public Uri? GetBaseUrl() => _httpClient.BaseAddress;

    public Task<HttpResponseMessage> Get(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, endpoint, null, requestOptions, cancellationToken);

    public async Task<T?> Get<T>(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Get(endpoint, requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public async Task<T?> Get<T>(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Get(BuildEndpointWithKey(endpoint, key), requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public Task<HttpResponseMessage> Post(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Post, endpoint, data, requestOptions, cancellationToken);

    public async Task<T?> Post<T>(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Post(endpoint, data, requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public Task<HttpResponseMessage> Put(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Put, endpoint, data, requestOptions, cancellationToken);

    public async Task<T?> Put<T>(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Put(endpoint, data, requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public Task<HttpResponseMessage> Delete(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, endpoint, null, requestOptions, cancellationToken);

    public async Task<T?> Delete<T>(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Delete(endpoint, requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public Task<HttpResponseMessage> Delete(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, BuildEndpointWithKey(endpoint, key), $"\"{key}\"", requestOptions, cancellationToken);

    public async Task<T?> Delete<T>(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await Delete(endpoint, key, requestOptions, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public virtual async Task<T?> Upload<T>(
        string endpoint,
        MultipartFormDataContent data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        using var request = await CreateRequestAsync(HttpMethod.Post, endpoint, data, requestOptions, cancellationToken);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await HandleResponse(response, cancellationToken);
        return await ReadContentAsync<T>(response, cancellationToken);
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string endpoint,
        object? data = null,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default)
    {
        var response = await SendCoreAsync(method, endpoint, data, requestOptions, cancellationToken);
        await HandleResponse(response, cancellationToken);
        return response;
    }

    public void SetRequestHeaders(IReadOnlyDictionary<string, string>? headers)
    {
        RequestHeaders.Clear();

        if (headers is null)
            return;

        foreach (var header in headers)
        {
            RequestHeaders[header.Key] = header.Value;
        }
    }

    protected virtual Task HandleResponse(HttpResponseMessage response, CancellationToken cancellationToken)
        => Task.CompletedTask;

    private async Task<HttpResponseMessage> SendCoreAsync(
        HttpMethod method,
        string endpoint,
        object? data,
        ApiRequestOptions? requestOptions,
        CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(method, endpoint, data, requestOptions, cancellationToken);
        var response = await _httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        var resolvedOptions = requestOptions ?? new ApiRequestOptions();
        if (!ShouldRetryWithRefresh(resolvedOptions))
            return response;

        var authService = _serviceProvider.GetService(typeof(INezaappAuthenticationService)) as INezaappAuthenticationService;
        if (authService is null)
            return response;

        var refreshed = await authService.TryRefreshSessionAsync(false, cancellationToken);
        if (!refreshed)
            return response;

        response.Dispose();
        using var retryRequest = await CreateRequestAsync(method, endpoint, data, requestOptions, cancellationToken);
        return await _httpClient.SendAsync(retryRequest, cancellationToken);
    }

    private bool ShouldRetryWithRefresh(ApiRequestOptions requestOptions)
    {
        var bearerMode = requestOptions.BearerMode == ApiBearerMode.ServiceDefault
            ? BearerMode
            : requestOptions.BearerMode;

        return requestOptions.RetryOnUnauthorizedWithRefresh
            && bearerMode == ApiBearerMode.AuthenticatedUser;
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(
        HttpMethod method,
        string endpoint,
        object? data,
        ApiRequestOptions? requestOptions,
        CancellationToken cancellationToken)
    {
        var resolvedOptions = requestOptions ?? new ApiRequestOptions();
        var request = new HttpRequestMessage(method, endpoint);
        var contentType = resolvedOptions.ContentType ?? ContentType;

        ApplyHeaders(request, contentType, resolvedOptions);
        await ApplyAuthorizationAsync(request, resolvedOptions, cancellationToken);

        if (data is not null)
            request.Content = BuildHttpContent(data, contentType);

        return request;
    }

    private void ApplyHeaders(HttpRequestMessage request, string contentType, ApiRequestOptions requestOptions)
    {
        request.Headers.Accept.Clear();
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(contentType));

        var currentCulture = CultureInfo.CurrentCulture.Name;
        if (!string.IsNullOrWhiteSpace(currentCulture))
            request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(currentCulture));

        foreach (var header in RequestHeaders)
        {
            request.Headers.Remove(header.Key);
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (requestOptions.Headers is not null)
        {
            foreach (var header in requestOptions.Headers)
            {
                request.Headers.Remove(header.Key);
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        if (Timezone is not null)
        {
            request.Headers.Remove(ApiHeaders.x_timezone);
            request.Headers.TryAddWithoutValidation(ApiHeaders.x_timezone, Timezone.Id);
        }

        if (requestOptions.NoCache ?? NoCache)
        {
            request.Headers.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true,
                MustRevalidate = true,
                MaxAge = TimeSpan.Zero
            };

            request.Headers.Pragma.Add(new NameValueHeaderValue("no-cache"));
        }
    }

    private async Task ApplyAuthorizationAsync(
        HttpRequestMessage request,
        ApiRequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        var bearerMode = requestOptions.BearerMode == ApiBearerMode.ServiceDefault
            ? BearerMode
            : requestOptions.BearerMode;

        switch (bearerMode)
        {
            case ApiBearerMode.None:
                return;

            case ApiBearerMode.Custom:
                request.Headers.Authorization = requestOptions.AuthenticationHeader ?? AuthenticationHeader;
                return;

            case ApiBearerMode.AuthenticatedUser:
            {
                var authService = _serviceProvider.GetService(typeof(INezaappAuthenticationService)) as INezaappAuthenticationService;
                var accessToken = authService is null
                    ? null
                    : await authService.GetAccessTokenAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(accessToken))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                return;
            }
        }
    }

    private HttpContent BuildHttpContent(object data, string contentType)
    {
        if (data is HttpContent httpContent)
            return httpContent;

        if (data is string stringPayload)
            return new StringContent(stringPayload, System.Text.Encoding.UTF8, contentType);

        var mediaType = MediaTypeHeaderValue.Parse(contentType);

        if (UseHttpOriginal)
            return JsonContent.Create(
                AttributeExtensions.ExcludedToSubmit(data, SerializerOptions),
                mediaType: mediaType,
                options: SerializerOptions);

        var content = AttributeExtensions.ExcludedToSubmit(data, SerializerOptions, mediaType);
        content.Headers.ContentType = mediaType;
        return content;
    }

    private async Task<T?> ReadContentAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content is null)
            return default;

        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload))
            return default;

        return JsonSerializer.Deserialize<T>(payload, SerializerOptions);
    }

    private string BuildEndpointWithKey(string endpoint, string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return endpoint;

        if (!endpoint.EndsWith(key, StringComparison.Ordinal))
            endpoint = endpoint.Contains('?', StringComparison.Ordinal)
                ? $"{endpoint}{key}"
                : endpoint.TrimEnd('/') + $"/{key}";

        if (_httpClient.BaseAddress?.ToString().StartsWith("/", StringComparison.Ordinal) == true)
            endpoint = endpoint.TrimStart('/');

        return endpoint;
    }
}
