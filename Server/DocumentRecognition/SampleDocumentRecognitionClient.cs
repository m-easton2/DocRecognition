using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// Stand-in for the real DocumentRecognition client. Reads the JSON files in the SampleData folder and applies
    /// DocumentQuery (search, sort, from/to, skip/take) in memory so the grids' paging and search can be tried.
    ///
    /// Reading only. Upload, Approve, Reject, Retry and Reopen change data, so there is nothing to sample: they
    /// validate their input, log, and report success so the UI can show its notification.
    ///
    /// To use the real client, register the library's client behind <see cref="IDocumentRecognitionService"/> in
    /// Program.cs instead of this class, and delete this file and SampleData.
    /// </summary>
    public class SampleDocumentRecognitionClient : IDocumentRecognitionService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            IncludeFields = true,                         // the real library's models use public fields
            Converters = { new JsonStringEnumConverter() } // enums are written as names ("Done", "InProgress")
        };

        private readonly string _folder;
        private readonly ILogger<SampleDocumentRecognitionClient> _logger;

        // Each sample file is read once, on first use.
        private readonly Lazy<DocumentCounts> _counts;
        private readonly Lazy<PagedResult<InProgressRow>> _inProgress;
        private readonly Lazy<PagedResult<RequiresValidationRow>> _requiresValidation;
        private readonly Lazy<PagedResult<FailedRow>> _failed;
        private readonly Lazy<PagedResult<CompleteRow>> _complete;
        private readonly Lazy<PagedResult<AbandonedRow>> _abandoned;
        private readonly Lazy<DocumentHistory> _history;
        private readonly Lazy<ValidationDetail> _validation;

        public SampleDocumentRecognitionClient(ILogger<SampleDocumentRecognitionClient> logger)
            : this(Path.Combine(AppContext.BaseDirectory, "SampleData"), logger) { }

        public SampleDocumentRecognitionClient(string sampleFolder, ILogger<SampleDocumentRecognitionClient> logger)
        {
            _folder = sampleFolder;
            _logger = logger;

            _counts = new(() => Read<DocumentCounts>("counts.json"));
            _inProgress = new(() => Read<PagedResult<InProgressRow>>("in-progress.json"));
            _requiresValidation = new(() => Read<PagedResult<RequiresValidationRow>>("requires-validation.json"));
            _failed = new(() => Read<PagedResult<FailedRow>>("failed.json"));
            _complete = new(() => Read<PagedResult<CompleteRow>>("complete.json"));
            _abandoned = new(() => Read<PagedResult<AbandonedRow>>("abandoned.json"));
            _history = new(() => Read<DocumentHistory>("history.json"));
            _validation = new(() => Read<ValidationDetail>("validation.json"));
        }

        // ---- reads ----

        public Task<DocumentCounts> GetCountsAsync(CancellationToken ct = default) => Task.FromResult(_counts.Value);

        public Task<PagedResult<InProgressRow>> GetInProgressAsync(DocumentQuery query, CancellationToken ct = default)
            => Task.FromResult(Apply(_inProgress.Value.Items, query, nameof(InProgressRow.UploadedAtUTC) + " desc"));

        public Task<PagedResult<RequiresValidationRow>> GetRequiresValidationAsync(DocumentQuery query, CancellationToken ct = default)
            => Task.FromResult(Apply(_requiresValidation.Value.Items, query, nameof(RequiresValidationRow.HeldSinceUTC) + " asc"));

        public Task<PagedResult<FailedRow>> GetFailedAsync(DocumentQuery query, CancellationToken ct = default)
            => Task.FromResult(Apply(_failed.Value.Items, query, nameof(FailedRow.FailedAtUTC) + " desc"));

        public Task<PagedResult<CompleteRow>> GetCompleteAsync(DocumentQuery query, CancellationToken ct = default)
            => Task.FromResult(Apply(_complete.Value.Items, query, nameof(CompleteRow.CompletedAtUTC) + " desc", r => r.CompletedAtUTC));

        public Task<PagedResult<AbandonedRow>> GetAbandonedAsync(DocumentQuery query, CancellationToken ct = default)
            => Task.FromResult(Apply(_abandoned.Value.Items, query, nameof(AbandonedRow.AbandonedAtUTC) + " desc", r => r.AbandonedAtUTC));

        public Task<DocumentHistory> GetHistoryAsync(string documentId, CancellationToken ct = default)
        {
            var sample = _history.Value;
            if (sample.DocumentId == documentId)
                return Task.FromResult(sample);

            return Task.FromResult(new DocumentHistory
            {
                DocumentId = documentId,
                FileName = FileNameFor(documentId) ?? ""
            });
        }

        public Task<DocumentFile> GetFileAsync(string documentId, CancellationToken ct = default)
        {
            var path = Path.Combine(_folder, "sample.pdf");
            if (_history.Value.DocumentId != documentId || !File.Exists(path))
                throw new DocumentRecognitionFileNotFoundException();

            return Task.FromResult(new DocumentFile
            {
                Content = File.OpenRead(path),
                ContentType = "application/pdf",
                FileName = _history.Value.FileName
            });
        }

        public Task<ValidationDetail> GetValidationAsync(string documentId, CancellationToken ct = default)
        {
            var validation = _validation.Value;
            var history = _history.Value;

            var belongsToDocument = history.DocumentId == documentId
                && history.Entries.Any(e => e.TransactionId == validation.ValidationTransactionId);

            if (!belongsToDocument)
                throw new DocumentRecognitionConflictException("This document is not waiting for validation.");

            return Task.FromResult(validation);
        }

        // ---- writes: nothing to sample, so pretend they succeeded ----

        public Task<UploadResult> UploadAsync(Stream file, string fileName, string contentType, CancellationToken ct = default)
        {
            _logger.LogInformation("Sample client: pretending to upload {FileName} ({ContentType})", fileName, contentType);
            return Task.FromResult(new UploadResult { DocumentId = Guid.NewGuid().ToString() });
        }

        public Task ApproveAsync(string documentId, ValidationApproval approval, CancellationToken ct = default)
        {
            // Mirror the library's documented validation so the UI's error handling can be exercised.
            var e = approval?.Editor;
            if (string.IsNullOrWhiteSpace(e?.Customer?.Value))
                throw new DocumentRecognitionValidationException("A customer is required.");
            if (string.IsNullOrWhiteSpace(e.Currency))
                throw new DocumentRecognitionValidationException("A currency is required.");
            if (e.DeliveryDate is null)
                throw new DocumentRecognitionValidationException("A delivery date is required.");
            if (e.Lines.Any(l => string.IsNullOrWhiteSpace(l.ItemCode?.Value)))
                throw new DocumentRecognitionValidationException("Every line needs an item code.");

            _logger.LogInformation("Sample client: pretending to approve {DocumentId}", documentId);
            return Task.CompletedTask;
        }

        public Task RejectAsync(string documentId, ValidationRejection rejection, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(rejection?.Reason))
                throw new DocumentRecognitionValidationException("A reason is required to reject a document.");

            _logger.LogInformation("Sample client: pretending to reject {DocumentId} as {User}", documentId, rejection.UserName);
            return Task.CompletedTask;
        }

        public Task RetryAsync(string documentId, CancellationToken ct = default)
        {
            _logger.LogInformation("Sample client: pretending to retry {DocumentId}", documentId);
            return Task.CompletedTask;
        }

        public Task ReopenAsync(string documentId, CancellationToken ct = default)
        {
            _logger.LogInformation("Sample client: pretending to reopen {DocumentId}", documentId);
            return Task.CompletedTask;
        }

        // ---- helpers ----

        private T Read<T>(string fileName)
        {
            var path = Path.Combine(_folder, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException(
                    $"Sample data file not found: {path}. Copy the SampleData folder into the server project and set its files to copy to the output directory.");

            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
                   ?? throw new InvalidDataException($"Sample data file is empty: {path}");
        }

        /// <summary>Looks a document's file name up across the list samples.</summary>
        private string? FileNameFor(string documentId)
            => _inProgress.Value.Items.FirstOrDefault(r => r.DocumentId == documentId)?.FileName
               ?? _requiresValidation.Value.Items.FirstOrDefault(r => r.DocumentId == documentId)?.FileName
               ?? _failed.Value.Items.FirstOrDefault(r => r.DocumentId == documentId)?.FileName
               ?? _complete.Value.Items.FirstOrDefault(r => r.DocumentId == documentId)?.FileName
               ?? _abandoned.Value.Items.FirstOrDefault(r => r.DocumentId == documentId)?.FileName;

        /// <summary>Applies search, date range, sort and paging, in that order. Total counts every matching row.</summary>
        private static PagedResult<T> Apply<T>(
            IEnumerable<T> all, DocumentQuery? query, string defaultSort, Func<T, DateTime>? dateSelector = null)
        {
            query ??= new DocumentQuery();
            IEnumerable<T> rows = all;

            // File name contains, case-insensitive. Every row type has a FileName.
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var fileName = Property<T>("FileName");
                rows = rows.Where(r => ((string?)fileName?.GetValue(r) ?? "")
                    .Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            // From/To apply to CompletedAtUTC / AbandonedAtUTC only (selector supplied for those screens).
            if (dateSelector != null)
            {
                if (query.From.HasValue) rows = rows.Where(r => dateSelector(r) >= query.From.Value);
                if (query.To.HasValue) rows = rows.Where(r => dateSelector(r) <= query.To.Value);
            }

            rows = Sort(rows, string.IsNullOrWhiteSpace(query.Sort) ? defaultSort : query.Sort);

            var matching = rows.ToList();
            var take = Math.Clamp(query.Take <= 0 ? 25 : query.Take, 1, DocumentQuery.MaxTake);

            return new PagedResult<T>
            {
                Total = matching.Count,
                Items = matching.Skip(Math.Max(query.Skip, 0)).Take(take).ToList()
            };
        }

        /// <summary>"ColumnName asc|desc". An unknown column falls back to the default order rather than failing.</summary>
        private static IEnumerable<T> Sort<T>(IEnumerable<T> rows, string sort)
        {
            var parts = sort.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var property = Property<T>(parts[0]);
            if (property == null) return rows;

            var descending = parts.Length > 1 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
            return descending
                ? rows.OrderByDescending(r => property.GetValue(r))
                : rows.OrderBy(r => property.GetValue(r));
        }

        private static PropertyInfo? Property<T>(string name)
            => typeof(T).GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
    }
}
