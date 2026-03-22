using Nezaapp.Shared.Models;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Nezaapp.Shared.Interfaces;

public interface IRestServiceCollection
{
    bool UseHttpOriginal { get; set; }
    bool NoCache { get; set; }
    string ContentType { get; set; }
    Dictionary<string, string> RequestHeaders { get; }
    AuthenticationHeaderValue? AuthenticationHeader { get; set; }
    ApiBearerMode BearerMode { get; set; }
    JsonSerializerOptions SerializerOptions { get; set; }
    TimeZoneInfo Timezone { get; set; }

    Uri? GetBaseUrl();
    void SetBaseAddress(Uri uri, bool createNewClient = true);
    void SetRequestHeaders(IReadOnlyDictionary<string, string>? headers);

    Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string endpoint,
        object? data = null,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);

    Task<HttpResponseMessage> Get(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<HttpResponseMessage> Post(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<HttpResponseMessage> Put(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<HttpResponseMessage> Delete(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<HttpResponseMessage> Delete(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);

    Task<T?> Get<T>(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<T?> Get<T>(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<T?> Post<T>(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<T?> Put<T>(
        string endpoint,
        object data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<T?> Delete<T>(
        string endpoint,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
    Task<T?> Delete<T>(
        string endpoint,
        string key,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);

    Task<T?> Upload<T>(
        string endpoint,
        MultipartFormDataContent data,
        ApiRequestOptions? requestOptions = null,
        CancellationToken cancellationToken = default);
}
