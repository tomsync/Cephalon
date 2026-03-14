using Cephalon.Extensions.Classes;
using Cephalon.Extensions.Helpers;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace Cephalon.Extensions.Models;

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
        Errors ??= new List<Error>();
        Errors.Add(error);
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
        this.Errors = errors;
        SetStatus(StatusCodes.Status400BadRequest, title, message);
    }

    public void Error(List<Error> errors, int statusCode = StatusCodes.Status400BadRequest, string? message = null, string? title = null)
    {
        this.Errors = errors;
        SetStatus(statusCode, title, message);
    }

    private static (string title, string message) GetDefaultTitleAndMessage(int statusCode)
    {
        return HttpStatusCodeHelper.GetTitleAndMessage(statusCode);
    }

    //----------------------------- Attributes -----------------------------

    public TData data { get; set; }

    private string _title = string.Empty;
    private string _message = string.Empty;
    private int _statusCode = StatusCodes.Status200OK;
    private bool _titleExplicitlySet = false;
    private bool _messageExplicitlySet = false;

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

    [StringLength(100)]
    public string trace_id { get; set; } = AppEnvironment.Version + "x" + (Activity.Current?.TraceId.ToString() ?? string.Empty);

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Error>? Errors { get; set; }
}


public class ResultModelMetadata<TData, TMeta> : ResultModel<TData>
{
    public TMeta? Metadata { get; set; }
}