using Cephalon.Extensions.Classes;
using Cephalon.Extensions.Helpers;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace Cephalon.Extensions.Models;

/// <summary>
/// Represents the standard API response envelope returned to clients.
/// </summary>
public class ResultModel<TData>
{
    // ลบ ConfigureLocalizer method ออก - ไม่ต้องใช้แล้ว
    // จะใช้ ILocalizationService ผ่าน HttpStatusCodeHelper แทน

    [JsonConstructor]
    public ResultModel()
    {
        data = default!;
    }

    public ResultModel(TData data, string? message = null, string? title = null)
    {
        this.data = data;
        SetStatus(StatusCodes.Status200OK, title, message);
    }

    public ResultModel(TData data, int statusCode = StatusCodes.Status200OK, string? message = null, string? title = null)
    {
        this.data = data;
        SetStatus(statusCode, title, message);
    }

    public void SetStatus(int statusCode = StatusCodes.Status200OK, string? message = null, string? title = null)
    {
        this.status_code = statusCode;
        
        if (title == null || message == null)
        {
            var (defaultTitle, defaultMessage) = GetDefaultTitleAndMessage(statusCode);
            this.title = title ?? defaultTitle;
            this.message = message ?? defaultMessage;
        }
        else
        {
            this.title = title;
            this.message = message;
        }
    }

    public void AddError(Error error, int statusCode = StatusCodes.Status400BadRequest)
    {
        errors ??= new List<Error>();
        errors.Add(error);
        status_code = statusCode;
    }

    public void Fail(string? message = null, string? title = null)
    {
        SetStatus(StatusCodes.Status400BadRequest, title, message);
    }

    public void Fail(int statusCode = StatusCodes.Status400BadRequest, string? message = null, string? title = null)
    {
        SetStatus(statusCode, title, message);
    }

    public void Error(List<Error> errors, string? message = null, string? title = null)
    {
        this.errors = errors;
        SetStatus(StatusCodes.Status400BadRequest, title, message);
    }

    public void Error(List<Error> errors, int statusCode = StatusCodes.Status400BadRequest, string? message = null, string? title = null)
    {
        this.errors = errors;
        SetStatus(statusCode, title, message);
    }

    private static (string title, string message) GetDefaultTitleAndMessage(int statusCode)
    {
        return HttpStatusCodeHelper.GetTitleAndMessage(statusCode);
    }

    //----------------------------- Attributes -----------------------------

    /// <summary>
    /// Gets or sets the payload returned to the client.
    /// </summary>
    public TData data { get; set; }

    private string _title = string.Empty;
    private string _message = string.Empty;
    private int _statusCode = StatusCodes.Status200OK;
    private bool _titleExplicitlySet = false;
    private bool _messageExplicitlySet = false;

    /// <summary>
    /// Gets or sets the HTTP status code represented by this response payload.
    /// </summary>
    public int status_code 
    { 
        get => _statusCode;
        set
        {
            _statusCode = value;
            var (defaultTitle, defaultMessage) = GetDefaultTitleAndMessage(value);
            
            if (!_titleExplicitlySet)
            {
                _title = defaultTitle;
            }
            if (!_messageExplicitlySet)
            {
                _message = defaultMessage;
            }
        }
    }

    /// <summary>
    /// Gets or sets the user-facing message for the current response.
    /// </summary>
    [StringLength(1000)]
    public string message 
    { 
        get => _message;
        set
        {
            _message = value ?? string.Empty;
            _messageExplicitlySet = true;
        }
    }

    /// <summary>
    /// Gets or sets the short title describing the current response outcome.
    /// </summary>
    [StringLength(200)]
    public string title 
    { 
        get => _title;
        set
        {
            _title = value ?? string.Empty;
            _titleExplicitlySet = true;
        }
    }

    /// <summary>
    /// Gets or sets the trace identifier used to correlate the response with logs and telemetry.
    /// </summary>
    [StringLength(100)]
    public string trace_id { get; set; } = AppEnvironment.Version + "x" + (Activity.Current?.TraceId.ToString() ?? string.Empty);

    /// <summary>
    /// Gets or sets validation or business errors for non-success responses.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Error>? errors { get; set; }
}


/// <summary>
/// Represents a standard API response envelope that also carries metadata.
/// </summary>
public class ResultModelMetadata<TData, TMeta> : ResultModel<TData>
{
    /// <summary>
    /// Gets or sets additional metadata associated with the response payload.
    /// </summary>
    public TMeta? metadata { get; set; }
}
