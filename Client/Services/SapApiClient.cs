using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Client.Services;

/// <summary>
/// SAP master data and prices for the validation editor, read live through the on-premise connector by the app's server
/// (api/sap). A <see cref="DocumentApiException"/> with IsSapUnavailable means the connector can't be reached: the pickers
/// say "SAP cannot be reached right now", prices show "SAP: unavailable" and Approve refuses to send anything.
/// </summary>
public class SapApiClient : ApiClientBase
{
    private const string Root = "api/sap";

    public SapApiClient(HttpClient http) : base(http) { }

    public Task<PagedResult<BusinessPartnerRef>> SearchCustomersAsync(string? search, int skip, int take, CancellationToken ct = default)
        => GetAsync<PagedResult<BusinessPartnerRef>>($"{Root}/customers{Query(search, skip, take)}", ct);

    public Task<CustomerAddresses> GetAddressesAsync(string cardCode, CancellationToken ct = default)
        => GetAsync<CustomerAddresses>($"{Root}/customers/{Uri.EscapeDataString(cardCode)}/addresses", ct);

    public Task<List<string>> GetCurrenciesAsync(string cardCode, CancellationToken ct = default)
        => GetAsync<List<string>>($"{Root}/customers/{Uri.EscapeDataString(cardCode)}/currencies", ct);

    public Task<PagedResult<ItemRef>> SearchItemsAsync(string? search, int skip, int take, CancellationToken ct = default)
        => GetAsync<PagedResult<ItemRef>>($"{Root}/items{Query(search, skip, take)}", ct);

    /// <summary>Description and UoMs for a list of item codes, in one call.</summary>
    public Task<List<ItemRef>> GetItemsAsync(IEnumerable<string> itemCodes, CancellationToken ct = default)
        => PostForAsync<List<string>, List<ItemRef>>($"{Root}/items/details", itemCodes.Distinct().ToList(), ct);

    public Task<CodeCheckResult> CheckCodesAsync(CodeCheckRequest request, CancellationToken ct = default)
        => PostForAsync<CodeCheckRequest, CodeCheckResult>($"{Root}/check", request, ct);

    /// <summary>Prices a list of lines in one batched request.</summary>
    public Task<List<SapPriceResult>> GetPricesAsync(List<SapPriceRequest> lines, CancellationToken ct = default)
        => PostForAsync<List<SapPriceRequest>, List<SapPriceResult>>($"{Root}/prices", lines, ct);

    private static string Query(string? search, int skip, int take)
        => $"?skip={skip}&take={take}" + (string.IsNullOrWhiteSpace(search) ? "" : $"&search={Uri.EscapeDataString(search)}");
}
