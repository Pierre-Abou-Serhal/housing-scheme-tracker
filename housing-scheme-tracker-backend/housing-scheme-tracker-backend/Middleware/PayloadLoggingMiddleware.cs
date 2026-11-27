using System.Text;
using Common.Settings;
using Microsoft.Extensions.Options;

namespace housing_scheme_tracker_backend.Middleware;

/// <summary>
/// Logs the request and response bodies of API calls when <c>Logging:LogPayloads</c> is <c>true</c>
/// (TSD §6.2). Secrets are masked by <see cref="PayloadRedactor"/>. Swagger UI and health checks are
/// never logged, and only the first <c>Logging:PayloadMaxBytes</c> of each body are kept.
/// </summary>
public sealed class PayloadLoggingMiddleware(
    RequestDelegate next,
    IOptionsMonitor<LoggingSettings> settings,
    ILogger<PayloadLoggingMiddleware> logger)
{
    private static readonly PathString ApiPath = new("/api");
    private static readonly PathString DocsPath = new("/api/docs");

    public async Task InvokeAsync(HttpContext context)
    {
        LoggingSettings current = settings.CurrentValue;

        if (!current.LogPayloads
            || !context.Request.Path.StartsWithSegments(ApiPath)
            || context.Request.Path.StartsWithSegments(DocsPath))
        {
            await next(context);
            return;
        }

        Int32 maxBytes = Math.Max(current.PayloadMaxBytes, 0);
        String method = context.Request.Method;
        String path = context.Request.Path;

        await LogRequestBodyAsync(context.Request, method, path, maxBytes);

        Stream originalBody = context.Response.Body;
        await using CapturingStream capture = new(originalBody, maxBytes);
        context.Response.Body = capture;

        try
        {
            await next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
            LogResponseBody(context.Response, method, path, capture);
        }
    }

    private async Task LogRequestBodyAsync(HttpRequest request, String method, String path, Int32 maxBytes)
    {
        Boolean noBodyExpected = request.ContentLength is null
                                 && (HttpMethods.IsGet(method) || HttpMethods.IsHead(method));
        if (request.ContentLength is 0 || noBodyExpected)
        {
            return;
        }

        request.EnableBuffering();

        Byte[] buffer = new Byte[maxBytes + 1];
        Int32 read = 0;
        Int32 count;
        while (read < buffer.Length
               && (count = await request.Body.ReadAsync(buffer.AsMemory(read, buffer.Length - read))) > 0)
        {
            read += count;
        }

        request.Body.Position = 0;

        if (read == 0)
        {
            return;
        }

        Boolean truncated = read > maxBytes;
        String body = DescribeBody(request.ContentType, buffer.AsSpan(0, Math.Min(read, maxBytes)), truncated);

        logger.LogInformation(
            "HTTP {RequestMethod} {RequestPath} request body:{RequestBody:l}",
            method, path, Indent(body));
    }

    /// <summary>Puts the body on its own lines, indented under the log entry.</summary>
    private static String Indent(String body)
    {
        IEnumerable<String> lines = body.Split('\n').Select(line => "        " + line.TrimEnd('\r'));
        return Environment.NewLine + String.Join(Environment.NewLine, lines);
    }

    private void LogResponseBody(HttpResponse response, String method, String path, CapturingStream capture)
    {
        String body = capture.TotalBytes == 0
            ? "(empty)"
            : DescribeBody(response.ContentType, capture.Captured, capture.TotalBytes > capture.Captured.Length);

        logger.LogInformation(
            "HTTP {RequestMethod} {RequestPath} response {StatusCode} body:{ResponseBody:l}",
            method, path, response.StatusCode, Indent(body));
    }

    private static String DescribeBody(String? contentType, ReadOnlySpan<Byte> bytes, Boolean truncated)
    {
        String type = contentType ?? String.Empty;
        Boolean isJson = type.Contains("json", StringComparison.OrdinalIgnoreCase);
        Boolean isText = isJson || type.StartsWith("text/", StringComparison.OrdinalIgnoreCase);

        if (!isText)
        {
            return $"({bytes.Length}{(truncated ? "+" : "")} bytes of '{(type.Length == 0 ? "unknown type" : type)}'; not logged)";
        }

        return PayloadRedactor.Format(Encoding.UTF8.GetString(bytes), isJson, truncated);
    }

    /// <summary>
    /// Passes the response straight through to the client while keeping a copy of its first bytes,
    /// so even large responses (such as CSV exports) are never held in memory.
    /// </summary>
    private sealed class CapturingStream(Stream inner, Int32 limit) : Stream
    {
        private readonly MemoryStream copy = new();

        public Int64 TotalBytes { get; private set; }

        public ReadOnlySpan<Byte> Captured => copy.GetBuffer().AsSpan(0, (Int32)copy.Length);

        public override Boolean CanRead => false;
        public override Boolean CanSeek => false;
        public override Boolean CanWrite => true;
        public override Int64 Length => TotalBytes;

        public override Int64 Position
        {
            get => TotalBytes;
            set => throw new NotSupportedException();
        }

        public override void Write(Byte[] buffer, Int32 offset, Int32 count)
        {
            Keep(buffer.AsSpan(offset, count));
            inner.Write(buffer, offset, count);
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<Byte> buffer, CancellationToken cancellationToken = default)
        {
            Keep(buffer.Span);
            await inner.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(Byte[] buffer, Int32 offset, Int32 count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush() => inner.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override Int32 Read(Byte[] buffer, Int32 offset, Int32 count) => throw new NotSupportedException();

        public override Int64 Seek(Int64 offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(Int64 value) => throw new NotSupportedException();

        private void Keep(ReadOnlySpan<Byte> bytes)
        {
            TotalBytes += bytes.Length;
            Int32 room = limit - (Int32)copy.Length;
            if (room > 0)
            {
                copy.Write(bytes[..Math.Min(room, bytes.Length)]);
            }
        }

        protected override void Dispose(Boolean disposing)
        {
            if (disposing)
            {
                copy.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
