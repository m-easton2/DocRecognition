using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StratusDocRecognition.Server.DocumentRecognition;
using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.Controllers
{

    [ApiController]
    [Authorize(Policy = "policy.user")]
    [Route("api/recognition")]
    [ServiceFilter(typeof(DocumentRecognitionExceptionFilter))]
    public class DocumentRecognitionController : ControllerBase
    {
        private readonly IDocumentRecognitionService _service;
        private readonly ICurrentUser _currentUser;
        private readonly IOptions<DocumentRecognitionSettings> _settings;
        private readonly IOptions<WebSyncServiceSettings> _webSyncSettings;

        public DocumentRecognitionController(
            IDocumentRecognitionService service, ICurrentUser currentUser,
            IOptions<DocumentRecognitionSettings> settings, IOptions<WebSyncServiceSettings> webSyncSettings)
        {
            _service = service;
            _currentUser = currentUser;
            _settings = settings;
            _webSyncSettings = webSyncSettings;
        }

        // ---- UI configuration ----

        /// <summary>
        /// The few settings the browser needs (upload limits, badge refresh interval). Only these fields are returned:
        /// the channel and the WebSync connection settings stay on the server.
        /// </summary>
        [HttpGet("config")]
        public ActionResult<DocumentRecognitionUiConfig> GetConfig()
        {
            var s = _settings.Value;
            return new DocumentRecognitionUiConfig
            {
                CountsRefreshSeconds = s.CountsRefreshSeconds,
                MaxUploadFileSizeBytes = s.MaxUploadFileSizeBytes,
                // Default ".pdf" when nothing is stored; stored values are de-duplicated.
                AllowedFileExtensions = s.AllowedFileExtensions.Count > 0
                    ? s.AllowedFileExtensions.Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList()
                    : new List<string> { ".pdf" },
                MaxParallelUploads = s.MaxParallelUploads,
                UsingSampleData = UsingSampleData,
                MissingSettings = MissingSettings()
            };
        }

        private bool UsingSampleData => _service is SampleDocumentRecognitionClient;

        /// <summary>
        /// The required settings that haven't been supplied (names only, never values), so the UI can show a clear message.
        /// Not checked while the sample client is in use, since it needs none of them.
        /// </summary>
        private List<string> MissingSettings()
        {
            var missing = new List<string>();
            if (UsingSampleData) return missing;

            var ws = _webSyncSettings.Value;
            if (string.IsNullOrWhiteSpace(ws.BaseUrl)) missing.Add("WebSyncService:BaseUrl");
            if (string.IsNullOrWhiteSpace(ws.CompanyGUID)) missing.Add("WebSyncService:CompanyGUID");
            if (string.IsNullOrWhiteSpace(ws.ConnectorSecret)) missing.Add("WebSyncService:ConnectorSecret");
            if (string.IsNullOrWhiteSpace(_settings.Value.Channel)) missing.Add("DocumentRecognition:Channel");
            return missing;
        }

        // ---- navigation badges ----

        [HttpGet("counts")]
        public async Task<ActionResult<DocumentCounts>> GetCounts(CancellationToken ct)
            => await _service.GetCountsAsync(ct);

        // ---- list screens: server-side paging, sorting and filtering (the grid's OnRead) ----

        [HttpGet("in-progress")]
        public async Task<ActionResult<PagedResult<InProgressRow>>> GetInProgress([FromQuery] DocumentQuery query, CancellationToken ct)
            => await _service.GetInProgressAsync(query, ct);

        [HttpGet("requires-validation")]
        public async Task<ActionResult<PagedResult<RequiresValidationRow>>> GetRequiresValidation([FromQuery] DocumentQuery query, CancellationToken ct)
            => await _service.GetRequiresValidationAsync(query, ct);

        [HttpGet("failed")]
        public async Task<ActionResult<PagedResult<FailedRow>>> GetFailed([FromQuery] DocumentQuery query, CancellationToken ct)
            => await _service.GetFailedAsync(query, ct);

        [HttpGet("complete")]
        public async Task<ActionResult<PagedResult<CompleteRow>>> GetComplete([FromQuery] DocumentQuery query, CancellationToken ct)
            => await _service.GetCompleteAsync(query, ct);

        [HttpGet("abandoned")]
        public async Task<ActionResult<PagedResult<AbandonedRow>>> GetAbandoned([FromQuery] DocumentQuery query, CancellationToken ct)
            => await _service.GetAbandonedAsync(query, ct);

        // ---- detail panel ----

        [HttpGet("{documentId}/history")]
        public async Task<ActionResult<DocumentHistory>> GetHistory(string documentId, CancellationToken ct)
            => await _service.GetHistoryAsync(documentId, ct);

        /// <summary>
        /// Streams the original file, inline, so the PDF viewer (and an "Open in new tab" link) can show it. The browser
        /// never holds the service credentials. A missing file gives 404 (the Document tab shows "no longer stored").
        /// </summary>
        [HttpGet("{documentId}/file")]
        public async Task<IActionResult> GetFile(string documentId, CancellationToken ct)
        {
            var file = await _service.GetFileAsync(documentId, ct);

            // FileStreamResult disposes the stream once the response has been written. No file name is passed, so the
            // response is inline rather than a download.
            return File(file.Content, file.ContentType);
        }

        // ---- validation editor ----

        [HttpGet("{documentId}/validation")]
        public async Task<ActionResult<ValidationDetail>> GetValidation(string documentId, CancellationToken ct)
            => await _service.GetValidationAsync(documentId, ct);

        [HttpPost("{documentId}/approve")]
        public async Task<IActionResult> Approve(string documentId, [FromBody] ValidationApproval approval, CancellationToken ct)
        {
            await _service.ApproveAsync(documentId, approval, ct);
            return NoContent();
        }

        [HttpPost("{documentId}/reject")]
        public async Task<IActionResult> Reject(string documentId, [FromBody] ValidationRejection rejection, CancellationToken ct)
        {
            // The user name is always taken from the signed-in user on the server, never from the request body.
            var sapUser = await _currentUser.GetSapUserAsync();
            rejection.UserName = sapUser?.UserCode ?? "";

            await _service.RejectAsync(documentId, rejection, ct);
            return NoContent();
        }

        // ---- actions ----

        [HttpPost("{documentId}/retry")]
        public async Task<IActionResult> Retry(string documentId, CancellationToken ct)
        {
            await _service.RetryAsync(documentId, ct);
            return NoContent();
        }

        [HttpPost("{documentId}/reopen")]
        public async Task<IActionResult> Reopen(string documentId, CancellationToken ct)
        {
            await _service.ReopenAsync(documentId, ct);
            return NoContent();
        }

        /// <summary>
        /// Upload one file (the UI sends one request per file, at most MaxParallelUploads at a time). Each file becomes a
        /// new document that then appears under In Progress.
        /// </summary>
        [HttpPost("upload")]
        public async Task<ActionResult<UploadResult>> Upload(IFormFile file, CancellationToken ct)
        {
            if (file == null || file.Length == 0)
                throw new DocumentRecognitionValidationException("No file was received.");

            await using var stream = file.OpenReadStream();
            return await _service.UploadAsync(stream, file.FileName, file.ContentType, ct);
        }
    }
}
