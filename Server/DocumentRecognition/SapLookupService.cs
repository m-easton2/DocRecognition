using System.Text.Json;
using plugin_SharedRPC.Common.Interfaces;
using Stratus.Cloud.DataInterfaces.B1ServiceLayer.FuncLib;
using StratusDocRecognition.Shared.DocumentRecognition;
using Rpc = plugin_SharedRPC.Common.Models.DocRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// The real SAP lookups for the validation editor.
    ///
    /// Master data (customers, addresses, currencies, items) is read by our on-premise plugin through
    /// <see cref="IDocRecognitionRPC"/>. Prices come from SAP itself through Service Layer (CompanyService_GetItemPrice),
    /// so SAP's own price lists, special prices and discounts apply.
    ///
    /// If the connector can't be reached, the master-data methods throw <see cref="SapUnavailableException"/>
    /// (the error filter turns it into 503 and the editor shows "SAP cannot be reached"). A price that fails only
    /// marks that line as unavailable.
    /// </summary>
    public class SapLookupService : ISapLookupService
    {
        /// <summary>The most price calls sent to SAP at the same time.</summary>
        private const int MaxParallelPriceCalls = 5;

        private readonly IDocRecognitionRPC _connector;
        private readonly IServiceLayerFuncLib _serviceLayer;
        private readonly ILogger<SapLookupService> _logger;

        public SapLookupService(IDocRecognitionRPC connector, IServiceLayerFuncLib serviceLayer, ILogger<SapLookupService> logger)
        {
            _connector = connector;
            _serviceLayer = serviceLayer;
            _logger = logger;
        }

        // ---- master data, read by the on-premise plugin ----

        public async Task<PagedResult<BusinessPartnerRef>> SearchCustomersAsync(string? search, int skip, int take, CancellationToken ct = default)
        {
            var page = await CallConnectorAsync("customer search", () => _connector.SearchCustomersAsync(search, skip, take));
            return new PagedResult<BusinessPartnerRef> { Total = page.Total, Items = page.Items.Select(ToShared).ToList() };
        }

        public async Task<CustomerAddresses> GetAddressesAsync(string cardCode, CancellationToken ct = default)
        {
            var addresses = await CallConnectorAsync("addresses", () => _connector.GetAddressesAsync(cardCode));
            return new CustomerAddresses
            {
                BillTo = addresses.BillTo.Select(ToShared).ToList(),
                ShipTo = addresses.ShipTo.Select(ToShared).ToList()
            };
        }

        public Task<List<string>> GetCurrenciesAsync(string cardCode, CancellationToken ct = default)
            => CallConnectorAsync("currencies", () => _connector.GetCurrenciesAsync(cardCode));

        public async Task<PagedResult<ItemRef>> SearchItemsAsync(string? search, int skip, int take, CancellationToken ct = default)
        {
            var page = await CallConnectorAsync("item search", () => _connector.SearchItemsAsync(search, skip, take));
            return new PagedResult<ItemRef> { Total = page.Total, Items = page.Items.Select(ToShared).ToList() };
        }

        public async Task<List<ItemRef>> GetItemsAsync(IReadOnlyCollection<string> itemCodes, CancellationToken ct = default)
        {
            var items = await CallConnectorAsync("item details", () => _connector.GetItemsAsync(itemCodes.ToList()));
            return items.Select(ToShared).ToList();
        }

        public async Task<CodeCheckResult> CheckCodesAsync(CodeCheckRequest request, CancellationToken ct = default)
        {
            var rpcRequest = new Rpc.CodeCheckRequest
            {
                CustomerCode = request.CustomerCode,
                Currency = request.Currency,
                ItemCodes = request.ItemCodes
            };

            var result = await CallConnectorAsync("code check", () => _connector.CheckCodesAsync(rpcRequest));

            return new CodeCheckResult
            {
                CustomerFound = result.CustomerFound,
                CurrencyAllowed = result.CurrencyAllowed,
                ItemsFound = new Dictionary<string, bool>(result.ItemsFound, StringComparer.OrdinalIgnoreCase)
            };
        }

        private static BusinessPartnerRef ToShared(Rpc.BusinessPartnerRef customer) => new()
        {
            CardCode = customer.CardCode,
            CardName = customer.CardName,
            Currency = customer.Currency,
            ShipToCount = customer.ShipToCount
        };

        private static AddressRef ToShared(Rpc.AddressRef address) => new()
        {
            AddressID = address.AddressID,
            AddressType = address.AddressType,
            DisplayText = address.DisplayText
        };

        private static ItemRef ToShared(Rpc.ItemRef item) => new()
        {
            ItemCode = item.ItemCode,
            ItemName = item.ItemName,
            UoMs = item.UoMs.Select(u => new UoMRef { UoMCode = u.UoMCode, UoMEntry = u.UoMEntry }).ToList()
        };

        /// <summary>Any failure reaching the connector becomes SapUnavailableException, logged with the real cause.</summary>
        private async Task<T> CallConnectorAsync<T>(string lookup, Func<Task<T>> call)
        {
            try
            {
                return await call();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "SAP {Lookup} through the on-premise connector failed", lookup);
                throw new SapUnavailableException("SAP cannot be reached right now", ex);
            }
        }

        // ---- prices, from SAP through Service Layer ----

        /// <summary>
        /// Prices every line, at most 5 calls at a time. (The specification prefers one $batch request, but $batch needs
        /// a multipart body the Service Layer RPC call can't send, so this uses the specification's fallback.)
        /// </summary>
        public async Task<List<SapPriceResult>> GetPricesAsync(IReadOnlyCollection<SapPriceRequest> lines, CancellationToken ct = default)
        {
            using var gate = new SemaphoreSlim(MaxParallelPriceCalls);

            var calls = lines.Select(async line =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    return await GetPriceAsync(line);
                }
                finally
                {
                    gate.Release();
                }
            });

            return (await Task.WhenAll(calls)).ToList();
        }

        /// <summary>One line's price, dated today. If SAP can't price it, the line comes back unavailable.</summary>
        private async Task<SapPriceResult> GetPriceAsync(SapPriceRequest line)
        {
            var unavailable = new SapPriceResult { LineIndex = line.LineIndex, Available = false };

            var priceParams = new Dictionary<string, object>
            {
                ["CardCode"] = line.CardCode,
                ["ItemCode"] = line.ItemCode,
                ["UoMQuantity"] = line.UoMQuantity,
                ["Date"] = DateTime.Today.ToString("yyyy-MM-dd")
            };

            // -1 is a manual unit of measure, which SAP prices without a UoMEntry.
            if (line.UoMEntry > 0)
                priceParams["UoMEntry"] = line.UoMEntry;

            try
            {
                var body = JsonSerializer.Serialize(new { ItemPriceParams = priceParams });
                var response = await _serviceLayer.ServiceLayerCall("POST", "CompanyService_GetItemPrice", body);

                if (response == null || (int)response.HttpStatusCode >= 400 || string.IsNullOrWhiteSpace(response.Response))
                {
                    _logger.LogWarning("SAP could not price item {ItemCode} for {CardCode}: {Status} {Message}",
                        line.ItemCode, line.CardCode, response?.HttpStatusCode, response?.Response);
                    return unavailable;
                }

                using var json = JsonDocument.Parse(response.Response);
                var price = json.RootElement;

                return new SapPriceResult
                {
                    LineIndex = line.LineIndex,
                    Available = true,
                    Price = price.GetProperty("Price").GetDecimal(),
                    Currency = price.TryGetProperty("Currency", out var currency) ? currency.GetString() : null,
                    Discount = price.TryGetProperty("Discount", out var discount) ? discount.GetDecimal() : 0
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "SAP price lookup failed for item {ItemCode} and customer {CardCode}", line.ItemCode, line.CardCode);
                return unavailable;
            }
        }
    }
}
