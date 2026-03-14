using System.Buffers;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Cephalon.Core.Middleware;

public sealed class CaptureHttpBodiesMiddleware
{
    private readonly RequestDelegate _next;
    private readonly int _maxCaptureBytes;
    private readonly ILogger<CaptureHttpBodiesMiddleware> _logger;
    private static readonly string[] TextContentTypes = new[] { "application/json", "application/xml", "text/", "application/javascript" };

    public const string RequestBodyItemKey = "Logging:RequestBody";
    public const string ResponseBodyItemKey = "Logging:ResponseBody";

    // Note: constructor accepts ILogger - UseMiddleware will pass maxCaptureBytes and DI resolves ILogger.
    public CaptureHttpBodiesMiddleware(RequestDelegate next, ILogger<CaptureHttpBodiesMiddleware> logger, int maxCaptureBytes = 8 * 1024)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _maxCaptureBytes = Math.Max(0, maxCaptureBytes);
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        // Capture request body only for likely-text content and non-empty - keep cost low
        if (ShouldCaptureRequestBody(ctx))
        {
            try
            {
                ctx.Request.EnableBuffering();

                var toRead = (int)Math.Min(ctx.Request.ContentLength.GetValueOrDefault(), _maxCaptureBytes);
                var buffer = ArrayPool<byte>.Shared.Rent(toRead == 0 ? _maxCaptureBytes : toRead);
                try
                {
                    var read = await ctx.Request.Body.ReadAsync(buffer.AsMemory(0, toRead)).ConfigureAwait(false);
                    if (read > 0)
                    {
                        var text = Encoding.UTF8.GetString(buffer, 0, read);
                        if (ctx.Request.ContentLength.GetValueOrDefault() > _maxCaptureBytes)
                            text += "...(truncated)";
                        ctx.Items[RequestBodyItemKey] = text;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "CaptureHttpBodiesMiddleware: request capture failed");
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                    try { ctx.Request.Body.Position = 0; } catch { /* ignore */ }
                }
            }
            catch
            {
                // swallow - do not break pipeline
            }
        }

        // Always wrap response body so we can capture it for any HTTP method
        var originalResponseBody = ctx.Response.Body;
        await using var captureStream = new CappedResponseBodyStream(originalResponseBody, _maxCaptureBytes);
        ctx.Response.Body = captureStream;

        try
        {
            await _next(ctx).ConfigureAwait(false);
        }
        finally
        {
            // Flush to ensure captured bytes are written to the capture buffer
            try { await ctx.Response.Body.FlushAsync().ConfigureAwait(false); } catch { }

            // Get captured response string (may be null or truncated)
            var captured = captureStream.GetCapturedString();
            if (!string.IsNullOrEmpty(captured))
            {
                ctx.Items[ResponseBodyItemKey] = captured;
            }

            // Restore original stream (captureStream already wrote through to original)
            ctx.Response.Body = originalResponseBody;
        }
    }

    private static bool ShouldCaptureRequestBody(HttpContext ctx)
    {
        if (ctx == null) return false;
        if (string.Equals(ctx.Request.Method, HttpMethods.Get, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ctx.Request.Method, HttpMethods.Head, StringComparison.OrdinalIgnoreCase) ||
            ctx.Request.ContentLength.GetValueOrDefault() == 0)
            return false;

        var ct = ctx.Request.ContentType ?? string.Empty;
        return TextContentTypes.Any(t => ct.StartsWith(t, StringComparison.OrdinalIgnoreCase));
    }

    // minimal capped capture stream (for response) - writes through and stores up to maxCapture bytes
    private sealed class CappedResponseBodyStream : Stream
    {
        private readonly Stream _inner;
        private readonly MemoryStream _capture = new MemoryStream();
        private readonly int _maxCapture;

        public CappedResponseBodyStream(Stream inner, int maxCapture)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _maxCapture = Math.Max(0, maxCapture);
        }

        public string GetCapturedString()
        {
            if (_capture.Length == 0) return null;
            _capture.Seek(0, SeekOrigin.Begin);
            using var sr = new StreamReader(_capture, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var text = sr.ReadToEnd();
            if (_capture.Length >= _maxCapture) text += "...(truncated)";
            return text;
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => _inner.CanWrite;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => throw new NotSupportedException(); }

        public override void Flush() => _inner.Flush();
        public override Task FlushAsync(System.Threading.CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => _inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count)
        {
            _inner.Write(buffer, offset, count);
            if (_capture.Length < _maxCapture)
            {
                var toCopy = (int)Math.Min(count, _maxCapture - _capture.Length);
                _capture.Write(buffer, offset, toCopy);
            }
        }

        public override async Task WriteAsync(byte[] buffer, int offset, int count, System.Threading.CancellationToken cancellationToken)
        {
            await _inner.WriteAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            if (_capture.Length < _maxCapture)
            {
                var toCopy = (int)Math.Min(count, _maxCapture - _capture.Length);
                await _capture.WriteAsync(buffer, offset, toCopy, cancellationToken).ConfigureAwait(false);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _capture?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

public static class CaptureHttpBodiesExtensions
{
    public static IApplicationBuilder UseCaptureHttpBodies(this IApplicationBuilder app, int maxCaptureBytes = 8 * 1024)
    {
        return app.UseMiddleware<CaptureHttpBodiesMiddleware>(maxCaptureBytes);
    }

    public static WebApplication UseCaptureHttpBodies(this WebApplication app, int maxCaptureBytes = 8 * 1024)
    {
        app.UseMiddleware<CaptureHttpBodiesMiddleware>(maxCaptureBytes);
        return app;
    }
}