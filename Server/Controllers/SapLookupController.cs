using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StratusDocRecognition.Server.DocumentRecognition;
using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.Controllers
{
    /// <summary>
    /// SAP master data and prices for the validation editor. The browser calls only these endpoints; the server calls the
    /// on-premise connector through <see cref="ISapLookupService"/>, so nothing SAP-related runs in the browser. If the
    /// connector can't be reached the response is 503 ("SAP cannot be reached right now").
    /// </summary>
    [ApiController]
    [Authorize(Policy = "policy.user")]
    [Route("api/sap")]
    [ServiceFilter(typeof(DocumentRecognitionExceptionFilter))]
    public class SapLookupController : ControllerBase
    {
        private readonly ISapLookupService _sap;

        public SapLookupController(ISapLookupService sap) => _sap = sap;

        /// <summary>Type-ahead lists show up to 10; the picker dialog pages 25 at a time.</summary>
        [HttpGet("customers")]
        public async Task<ActionResult<PagedResult<BusinessPartnerRef>>> SearchCustomers(
            [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken ct = default)
            => await _sap.SearchCustomersAsync(search, skip, take, ct);

        [HttpGet("customers/{cardCode}/addresses")]
        public async Task<ActionResult<CustomerAddresses>> GetAddresses(string cardCode, CancellationToken ct)
            => await _sap.GetAddressesAsync(cardCode, ct);

        [HttpGet("customers/{cardCode}/currencies")]
        public async Task<ActionResult<List<string>>> GetCurrencies(string cardCode, CancellationToken ct)
            => await _sap.GetCurrenciesAsync(cardCode, ct);

        [HttpGet("items")]
        public async Task<ActionResult<PagedResult<ItemRef>>> SearchItems(
            [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken ct = default)
            => await _sap.SearchItemsAsync(search, skip, take, ct);

        /// <summary>Description and UoMs for a list of item codes, answered in one query.</summary>
        [HttpPost("items/details")]
        public async Task<ActionResult<List<ItemRef>>> GetItems([FromBody] List<string> itemCodes, CancellationToken ct)
            => await _sap.GetItemsAsync(itemCodes ?? new List<string>(), ct);

        /// <summary>Confirms the customer, currency and item codes exist in SAP (the first Approve check).</summary>
        [HttpPost("check")]
        public async Task<ActionResult<CodeCheckResult>> Check([FromBody] CodeCheckRequest request, CancellationToken ct)
            => await _sap.CheckCodesAsync(request ?? new CodeCheckRequest(), ct);

        /// <summary>One batched price request for every line that needs a price.</summary>
        [HttpPost("prices")]
        public async Task<ActionResult<List<SapPriceResult>>> GetPrices([FromBody] List<SapPriceRequest> lines, CancellationToken ct)
            => await _sap.GetPricesAsync(lines ?? new List<SapPriceRequest>(), ct);
    }
}
