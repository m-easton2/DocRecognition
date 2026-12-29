using System.Net.Http.Headers;
using System.Net.Http.Json;
using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Client.Services;

/// <summary>
/// The browser's route to WebSync data: calls the app's own server API (api/recognition), which holds the credentials.
/// </summary>
public class DocumentApiClient : ApiClientBase
{
    private const string Root = "api/recognition";

    public DocumentApiClient(HttpClient http) : base(http) { }

    public Task<DocumentRecognitionUiConfig> GetConfigAsync(CancellationToken ct = default)
        => GetAsync<DocumentRecognitionUiConfig>($"{Root}/config", ct);

    public Task<DocumentCounts> GetCountsAsync(CancellationToken ct = default)
        => GetAsync<DocumentCounts>($"{Root}/counts", ct);

    /// <summary>screen: in-progress, requires-validation, failed, complete or abandoned.</summary>
    public Task<PagedResult<T>> GetListAsync<T>(string screen, DocumentQuery query, CancellationToken ct = default)
        => GetAsync<PagedResult<T>>($"{Root}/{screen}{ToQueryString(query)}", ct);

    public Task<DocumentHistory> GetHistoryAsync(string documentId, CancellationToken ct = default)
        => GetAsync<DocumentHistory>($"{Root}/{Uri.EscapeDataString(documentId)}/history", ct);

    public Task<ValidationDetail> GetValidationAsync(string documentId, CancellationToken ct = default)
        => GetAsync<ValidationDetail>($"{Root}/{Uri.EscapeDataString(documentId)}/validation", ct);

    /// <summary>The URL the server streams the original file from (used by "Open in new tab").</summary>
    public string FileUrl(string documentId) => $"{Root}/{Uri.EscapeDataString(documentId)}/file";

    /// <summary>Fetches the original file. Throws <see cref="DocumentApiException"/> (IsNotFound) if it is no longer stored.</summary>
    public async Task<(byte[] Bytes, string ContentType)> GetFileAsync(string documentId, CancellationToken ct = default)
    {
        using var response = await SendAsync(() => Http.GetAsync(FileUrl(documentId), ct));
        await EnsureSuccessAsync(response);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        return (bytes, response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");
    }

    public async Task<UploadResult> UploadAsync(byte[] data, string fileName, string contentType, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        form.Add(file, "file", fileName);

        using var response = await SendAsync(() => Http.PostAsync($"{Root}/upload", form, ct));
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<UploadResult>(cancellationToken: ct) ?? new UploadResult();
    }

    public Task ApproveAsync(string documentId, ValidationApproval approval, CancellationToken ct = default)
        => PostAsync($"{Root}/{Uri.EscapeDataString(documentId)}/approve", approval, ct);

    public Task RejectAsync(string documentId, ValidationRejection rejection, CancellationToken ct = default)
        => PostAsync($"{Root}/{Uri.EscapeDataString(documentId)}/reject", rejection, ct);

    public Task RetryAsync(string documentId, CancellationToken ct = default)
        => PostAsync<object?>($"{Root}/{Uri.EscapeDataString(documentId)}/retry", null, ct);

    public Task ReopenAsync(string documentId, CancellationToken ct = default)
        => PostAsync<object?>($"{Root}/{Uri.EscapeDataString(documentId)}/reopen", null, ct);

    private static string ToQueryString(DocumentQuery q)
    {
        var parts = new List<string> { $"skip={q.Skip}", $"take={q.Take}" };
        if (!string.IsNullOrWhiteSpace(q.Search)) parts.Add($"search={Uri.EscapeDataString(q.Search)}");
        if (!string.IsNullOrWhiteSpace(q.Sort)) parts.Add($"sort={Uri.EscapeDataString(q.Sort)}");
        if (q.From.HasValue) parts.Add($"from={Uri.EscapeDataString(ToUtcString(q.From.Value))}");
        if (q.To.HasValue) parts.Add($"to={Uri.EscapeDataString(ToUtcString(q.To.Value))}");
        return "?" + string.Join("&", parts);
    }

    /// <summary>Dates with no kind are treated as UTC, since the server and the samples work in UTC.</summary>
    private static string ToUtcString(DateTime d)
    {
        var utc = d.Kind == DateTimeKind.Local ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc);
        return utc.ToString("o");
    }
}
