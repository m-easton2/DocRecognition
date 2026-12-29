using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// Everything the validation editor needs from SAP, read live through the on-premise connector (the specification's
    /// "SAP data through the on-premise connector"). WebSyncService is not involved: it has no SAP access.
    ///
    /// Each member corresponds to one connector task. The real implementation calls those tasks (from the server project,
    /// in the framework's usual way) and keeps lookups efficient: lists rather than single values (one query for every
    /// item on a document, in chunks of up to 50 codes), and one batched price request.
    ///
    /// Until the connector tasks exist, <see cref="SampleSapLookupService"/> stands in for it.
    /// If the connector can't be reached, implementations throw <see cref="SapUnavailableException"/>.
    /// </summary>
    public interface ISapLookupService
    {
        /// <summary>Customer picker: customers whose code or name contains the text (not frozen), paged.</summary>
        Task<PagedResult<BusinessPartnerRef>> SearchCustomersAsync(string? search, int skip, int take, CancellationToken ct = default);

        /// <summary>Bill-to and ship-to lists: the customer's addresses, split by type.</summary>
        Task<CustomerAddresses> GetAddressesAsync(string cardCode, CancellationToken ct = default);

        /// <summary>
        /// Currency list: the currencies SAP allows on a sales order for the customer, the customer's own currency first
        /// (applying SAP's rules: only the customer's currency for a fixed-currency customer, every active currency for one
        /// set to all currencies).
        /// </summary>
        Task<List<string>> GetCurrenciesAsync(string cardCode, CancellationToken ct = default);

        /// <summary>Item picker: active sales items whose code or description contains the text, paged.</summary>
        Task<PagedResult<ItemRef>> SearchItemsAsync(string? search, int skip, int take, CancellationToken ct = default);

        /// <summary>Line item details: description and sales UoMs (with UoMEntry) for a list of item codes, in one query.</summary>
        Task<List<ItemRef>> GetItemsAsync(IReadOnlyCollection<string> itemCodes, CancellationToken ct = default);

        /// <summary>Typed codes: checks customer and item codes exist and are valid, and that the currency is allowed.</summary>
        Task<CodeCheckResult> CheckCodesAsync(CodeCheckRequest request, CancellationToken ct = default);

        /// <summary>
        /// SAP price: prices a list of lines in one batched request (CompanyService_GetItemPrice, dated today). A line whose
        /// price fails is returned as unavailable without failing the others.
        /// </summary>
        Task<List<SapPriceResult>> GetPricesAsync(IReadOnlyCollection<SapPriceRequest> lines, CancellationToken ct = default);
    }

    /// <summary>The on-premise connector (or SAP behind it) could not be reached.</summary>
    public class SapUnavailableException : Exception
    {
        public SapUnavailableException(string message = "SAP cannot be reached right now") : base(message) { }
        public SapUnavailableException(string message, Exception inner) : base(message, inner) { }
    }
}
