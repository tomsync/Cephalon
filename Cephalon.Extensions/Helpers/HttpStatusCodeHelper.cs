using Cephalon.Extensions.Resources;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Http;

namespace Cephalon.Extensions.Helpers;

/// <summary>
/// Provides helper methods for getting localized titles and messages for HTTP status codes.
/// </summary>
public static class HttpStatusCodeHelper
{
    private static ILocalizationService? _localizationService;

    /// <summary>
    /// Configure the static localization service used for localized messages.
    /// Must be called during application startup.
    /// </summary>
    public static void ConfigureLocalizationService(ILocalizationService localizationService)
    {
        _localizationService = localizationService;
    }

    /// <summary>
    /// Gets the localized or fallback title and message for the specified HTTP status code.
    /// </summary>
    public static (string title, string message) GetTitleAndMessage(int statusCode)
    {
        if (_localizationService == null)
            return GetFallbackTitleAndMessage(statusCode);

        var (titleKey, messageKey) = GetResourceKeys(statusCode);
        var (fallbackTitle, fallbackMessage) = GetFallbackTitleAndMessage(statusCode);

        // Use ILocalizationService with priority-based override support
        var localizedTitle = _localizationService.GetDefaultString(titleKey, fallbackTitle);
        var localizedMessage = _localizationService.GetDefaultString(messageKey, fallbackMessage);

        return (localizedTitle, localizedMessage);
    }

    /// <summary>
    /// Gets the resource keys for the specified HTTP status code.
    /// </summary>
    private static (string titleKey, string messageKey) GetResourceKeys(int statusCode)
    {
        return statusCode switch
        {
            // 1xx Informational
            100 => ("Response_100_Title", "Response_100_Message"),
            101 => ("Response_101_Title", "Response_101_Message"),
            102 => ("Response_102_Title", "Response_102_Message"),
            103 => ("Response_103_Title", "Response_103_Message"),
            
            // 2xx Success
            200 => ("Response_200_Title", "Response_200_Message"),
            201 => ("Response_201_Title", "Response_201_Message"),
            202 => ("Response_202_Title", "Response_202_Message"),
            203 => ("Response_203_Title", "Response_203_Message"),
            204 => ("Response_204_Title", "Response_204_Message"),
            205 => ("Response_205_Title", "Response_205_Message"),
            206 => ("Response_206_Title", "Response_206_Message"),
            207 => ("Response_207_Title", "Response_207_Message"),
            208 => ("Response_208_Title", "Response_208_Message"),
            226 => ("Response_226_Title", "Response_226_Message"),
            
            // 3xx Redirection
            300 => ("Response_300_Title", "Response_300_Message"),
            301 => ("Response_301_Title", "Response_301_Message"),
            302 => ("Response_302_Title", "Response_302_Message"),
            303 => ("Response_303_Title", "Response_303_Message"),
            304 => ("Response_304_Title", "Response_304_Message"),
            305 => ("Response_305_Title", "Response_305_Message"),
            307 => ("Response_307_Title", "Response_307_Message"),
            308 => ("Response_308_Title", "Response_308_Message"),
            
            // 4xx Client Errors
            400 => ("Response_400_Title", "Response_400_Message"),
            401 => ("Response_401_Title", "Response_401_Message"),
            402 => ("Response_402_Title", "Response_402_Message"),
            403 => ("Response_403_Title", "Response_403_Message"),
            404 => ("Response_404_Title", "Response_404_Message"),
            405 => ("Response_405_Title", "Response_405_Message"),
            406 => ("Response_406_Title", "Response_406_Message"),
            407 => ("Response_407_Title", "Response_407_Message"),
            408 => ("Response_408_Title", "Response_408_Message"),
            409 => ("Response_409_Title", "Response_409_Message"),
            410 => ("Response_410_Title", "Response_410_Message"),
            411 => ("Response_411_Title", "Response_411_Message"),
            412 => ("Response_412_Title", "Response_412_Message"),
            413 => ("Response_413_Title", "Response_413_Message"),
            414 => ("Response_414_Title", "Response_414_Message"),
            415 => ("Response_415_Title", "Response_415_Message"),
            416 => ("Response_416_Title", "Response_416_Message"),
            417 => ("Response_417_Title", "Response_417_Message"),
            418 => ("Response_418_Title", "Response_418_Message"),
            421 => ("Response_421_Title", "Response_421_Message"),
            422 => ("Response_422_Title", "Response_422_Message"),
            423 => ("Response_423_Title", "Response_423_Message"),
            424 => ("Response_424_Title", "Response_424_Message"),
            425 => ("Response_425_Title", "Response_425_Message"),
            426 => ("Response_426_Title", "Response_426_Message"),
            428 => ("Response_428_Title", "Response_428_Message"),
            429 => ("Response_429_Title", "Response_429_Message"),
            431 => ("Response_431_Title", "Response_431_Message"),
            451 => ("Response_451_Title", "Response_451_Message"),
            
            // 5xx Server Errors
            500 => ("Response_500_Title", "Response_500_Message"),
            501 => ("Response_501_Title", "Response_501_Message"),
            502 => ("Response_502_Title", "Response_502_Message"),
            503 => ("Response_503_Title", "Response_503_Message"),
            504 => ("Response_504_Title", "Response_504_Message"),
            505 => ("Response_505_Title", "Response_505_Message"),
            506 => ("Response_506_Title", "Response_506_Message"),
            507 => ("Response_507_Title", "Response_507_Message"),
            508 => ("Response_508_Title", "Response_508_Message"),
            510 => ("Response_510_Title", "Response_510_Message"),
            511 => ("Response_511_Title", "Response_511_Message"),
            
            // Default for unknown status codes
            _ => ($"Response_{statusCode}_Title", $"Response_{statusCode}_Message")
        };
    }

    /// <summary>
    /// Gets the fallback (non-localized) title and message for the specified HTTP status code.
    /// </summary>
    public static (string title, string message) GetFallbackTitleAndMessage(int statusCode)
    {
        return statusCode switch
        {
            // 1xx Informational
            100 => ("Continue", "The server has received the request headers and the client should proceed to send the request body."),
            101 => ("Switching Protocols", "The server is switching protocols as requested by the client."),
            102 => ("Processing", "The server has received and is processing the request, but no response is available yet."),
            103 => ("Early Hints", "The server is likely to send a final response with the header fields included in the informational response."),
            
            // 2xx Success
            200 => ("Success", "The operation completed successfully."),
            201 => ("Created", "The resource was successfully created."),
            202 => ("Accepted", "The request has been accepted for processing, but the processing has not been completed."),
            203 => ("Non-Authoritative Information", "The request was successful but the enclosed payload has been modified by a transforming proxy."),
            204 => ("No Content", "The request was successful but there is no content to return."),
            205 => ("Reset Content", "The request was successful and the client should reset the document view."),
            206 => ("Partial Content", "The server is delivering only part of the resource due to a range header sent by the client."),
            207 => ("Multi-Status", "The message body contains status information for multiple resources."),
            208 => ("Already Reported", "The members of a DAV binding have already been enumerated and are not being included again."),
            226 => ("IM Used", "The server has fulfilled a request for the resource and the response is a representation of the result."),
            
            // 3xx Redirection
            300 => ("Multiple Choices", "The request has more than one possible response."),
            301 => ("Moved Permanently", "The requested resource has been permanently moved to a new location."),
            302 => ("Found", "The requested resource has been temporarily moved to a different location."),
            303 => ("See Other", "The response to the request can be found under a different URI."),
            304 => ("Not Modified", "The resource has not been modified since the last request."),
            305 => ("Use Proxy", "The requested resource must be accessed through the proxy specified in the Location header."),
            307 => ("Temporary Redirect", "The request should be repeated with another URI but future requests should still use the original URI."),
            308 => ("Permanent Redirect", "The request and all future requests should be repeated using another URI."),
            
            // 4xx Client Errors
            400 => ("Bad Request", "The request could not be understood or was missing required parameters."),
            401 => ("Unauthorized", "Authentication is required to access this resource."),
            402 => ("Payment Required", "Payment is required to access this resource."),
            403 => ("Forbidden", "You do not have permission to access this resource."),
            404 => ("Not Found", "The requested resource could not be found."),
            405 => ("Method Not Allowed", "The HTTP method used is not allowed for this resource."),
            406 => ("Not Acceptable", "The requested resource is capable of generating only content not acceptable according to the Accept headers."),
            407 => ("Proxy Authentication Required", "Authentication with the proxy is required."),
            408 => ("Request Timeout", "The server timed out waiting for the request."),
            409 => ("Conflict", "The request conflicts with the current state of the resource."),
            410 => ("Gone", "The requested resource is no longer available and will not be available again."),
            411 => ("Length Required", "The request did not specify the length of its content, which is required by the resource."),
            412 => ("Precondition Failed", "One or more conditions given in the request header fields evaluated to false."),
            413 => ("Payload Too Large", "The request entity is larger than limits defined by the server."),
            414 => ("URI Too Long", "The URI provided was too long for the server to process."),
            415 => ("Unsupported Media Type", "The request entity has a media type which the server or resource does not support."),
            416 => ("Range Not Satisfiable", "The client has asked for a portion of the file, but the server cannot supply that portion."),
            417 => ("Expectation Failed", "The server cannot meet the requirements of the Expect request-header field."),
            418 => ("I'm a teapot", "The server refuses to brew coffee because it is, permanently, a teapot."),
            421 => ("Misdirected Request", "The request was directed at a server that is not able to produce a response."),
            422 => ("Unprocessable Entity", "The request was well-formed but contains invalid data."),
            423 => ("Locked", "The resource that is being accessed is locked."),
            424 => ("Failed Dependency", "The request failed due to failure of a previous request."),
            425 => ("Too Early", "The server is unwilling to risk processing a request that might be replayed."),
            426 => ("Upgrade Required", "The client should switch to a different protocol."),
            428 => ("Precondition Required", "The origin server requires the request to be conditional."),
            429 => ("Too Many Requests", "You have sent too many requests in a given amount of time."),
            431 => ("Request Header Fields Too Large", "The server is unwilling to process the request because its header fields are too large."),
            451 => ("Unavailable For Legal Reasons", "The resource is unavailable due to legal reasons."),
            
            // 5xx Server Errors
            500 => ("Internal Server Error", "An unexpected error occurred on the server."),
            501 => ("Not Implemented", "The server does not support the functionality required to fulfill the request."),
            502 => ("Bad Gateway", "The server received an invalid response from an upstream server."),
            503 => ("Service Unavailable", "The service is temporarily unavailable. Please try again later."),
            504 => ("Gateway Timeout", "The server did not receive a timely response from an upstream server."),
            505 => ("HTTP Version Not Supported", "The server does not support the HTTP protocol version used in the request."),
            506 => ("Variant Also Negotiates", "The server has an internal configuration error."),
            507 => ("Insufficient Storage", "The server is unable to store the representation needed to complete the request."),
            508 => ("Loop Detected", "The server detected an infinite loop while processing the request."),
            510 => ("Not Extended", "Further extensions to the request are required for the server to fulfill it."),
            511 => ("Network Authentication Required", "The client needs to authenticate to gain network access."),
            
            // Default for unknown status codes
            _ when statusCode >= 100 && statusCode < 200 => ("Informational", "The request was received, continuing process."),
            _ when statusCode >= 200 && statusCode < 300 => ("Success", "The operation completed successfully."),
            _ when statusCode >= 300 && statusCode < 400 => ("Redirection", "Further action needs to be taken in order to complete the request."),
            _ when statusCode >= 400 && statusCode < 500 => ("Client Error", "An error occurred while processing your request."),
            _ when statusCode >= 500 => ("Server Error", "An unexpected error occurred on the server."),
            _ => ("Unknown Status", "An unexpected status code was returned.")
        };
    }
}
