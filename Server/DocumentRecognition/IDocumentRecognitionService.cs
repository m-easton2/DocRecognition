using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// The app's own interface over the DocumentRecognition client library. Same method names and signatures as
    /// DocumentRecognitionClient, so swapping the stand-in for the real client is a one-line change in Program.cs
    /// </summary>
    public interface IDocumentRecognitionService
    {
        Task<DocumentCounts> GetCountsAsync(CancellationToken ct = default);

        Task<PagedResult<InProgressRow>> GetInProgressAsync(DocumentQuery query, CancellationToken ct = default);
        Task<PagedResult<RequiresValidationRow>> GetRequiresValidationAsync(DocumentQuery query, CancellationToken ct = default);
        Task<PagedResult<FailedRow>> GetFailedAsync(DocumentQuery query, CancellationToken ct = default);
        Task<PagedResult<CompleteRow>> GetCompleteAsync(DocumentQuery query, CancellationToken ct = default);
        Task<PagedResult<AbandonedRow>> GetAbandonedAsync(DocumentQuery query, CancellationToken ct = default);

        Task<UploadResult> UploadAsync(Stream file, string fileName, string contentType, CancellationToken ct = default);

        Task<DocumentHistory> GetHistoryAsync(string documentId, CancellationToken ct = default);
        /// <summary>The caller disposes the returned stream.</summary>
        Task<DocumentFile> GetFileAsync(string documentId, CancellationToken ct = default);
        Task<ValidationDetail> GetValidationAsync(string documentId, CancellationToken ct = default);

        Task ApproveAsync(string documentId, ValidationApproval approval, CancellationToken ct = default);
        Task RejectAsync(string documentId, ValidationRejection rejection, CancellationToken ct = default);
        Task RetryAsync(string documentId, CancellationToken ct = default);
        Task ReopenAsync(string documentId, CancellationToken ct = default);
    }

    /// <summary>Returned by GetFileAsync. Content must be disposed by the caller.</summary>
    public class DocumentFile
    {
        public Stream Content { get; set; } = Stream.Null;
        public string ContentType { get; set; } = "application/pdf";
        public string FileName { get; set; } = "";
    }
}
