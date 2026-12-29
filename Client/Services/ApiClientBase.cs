using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace StratusDocRecognition.Client.Services;

/// <summary>
/// An error from the app's server API. The server turns the DocumentRecognition client's exceptions (and SAP connector
/// failures) into HTTP statuses, and this carries the status and the readable message back to the screens.
/// </summary>
public class DocumentApiException : Exception
{
    public HttpStatusCode StatusCode { get; }

    /// <summary>Someone else has already handled the document (Approve, Reject, Retry, Reopen, validation load).</summary>
    public bool IsConflict => StatusCode == HttpStatusCode.Conflict;

    /// <summary>The original file is no longer stored.</summary>
    public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;

    /// <summary>The on-premise connector (or SAP behind it) could not be reached.</summary>
    public bool IsSapUnavailable => StatusCode == HttpStatusCode.ServiceUnavailable;

    public DocumentApiException(HttpStatusCode statusCode, string message) : base(message) => StatusCode = statusCode;
}

/// <summary>Shared HTTP plumbing for the clients of the app's own server API. All failures surface as <see cref="DocumentApiException"/>.</summary>
public abstract class ApiClientBase
{
    protected readonly HttpClient Http;

    protected ApiClientBase(HttpClient http) => Http = http;

    protected async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        using var response = await SendAsync(() => Http.GetAsync(url, ct));
        await EnsureSuccessAsync(response);
        return await ReadAsync<T>(response, ct);
    }

    protected async Task<TResponse> PostForAsync<TRequest, TResponse>(string url, TRequest body, CancellationToken ct)
    {
        using var response = await SendAsync(() => Http.PostAsJsonAsync(url, body, ct));
        await EnsureSuccessAsync(response);
        return await ReadAsync<TResponse>(response, ct);
    }

    protected async Task PostAsync<T>(string url, T body, CancellationToken ct)
    {
        using var response = await SendAsync(() => body is null
            ? Http.PostAsync(url, null, ct)
            : Http.PostAsJsonAsync(url, body, ct));
        await EnsureSuccessAsync(response);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
           ?? throw new DocumentApiException(HttpStatusCode.BadGateway, "The server returned an empty response.");

    /// <summary>Turns network failures into the same exception type as server errors.</summary>
    protected static async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            return await send();
        }
        catch (HttpRequestException ex)
        {
            throw new DocumentApiException(HttpStatusCode.BadGateway, $"The server could not be reached: {ex.Message}");
        }
    }

    /// <summary>Reads the server's problem details so the screen can show a readable message.</summary>
    protected static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;

        string? message = null;
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            message = TryGet(doc.RootElement, "detail") ?? TryGet(doc.RootElement, "title");
        }
        catch (JsonException)
        {
            // not problem details: fall through to the generic message
        }

        throw new DocumentApiException(response.StatusCode,
            string.IsNullOrWhiteSpace(message) ? $"The request failed ({(int)response.StatusCode})." : message);
    }

    private static string? TryGet(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;

        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                return property.Value.GetString();
        }
        return null;
    }
}
