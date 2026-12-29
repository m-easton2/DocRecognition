using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// Stand-in for the on-premise connector's SAP lookups, using the fictional SAP master data from the specification's
    /// mockup, so the validation editor can be built and tried before the connector tasks exist. It applies the same
    /// rules the real tasks must: minimum 2-character searches are the caller's job, results are paged, and the customer's
    /// own currency comes first.
    ///
    /// Replace with the real implementation (calling the connector) registered behind <see cref="ISapLookupService"/> in
    /// Program.cs, then delete this file.
    ///
    /// To try the "SAP cannot be reached right now" behaviour, set the SAMPLE_SAP_UNAVAILABLE environment variable to true.
    /// </summary>
    public class SampleSapLookupService : ISapLookupService
    {
        private record Customer(string Code, string Name, string Currency, string[] AllowedCurrencies,
                                (string Id, string Text)[] Bill, (string Id, string Text)[] Ship);

        private record Item(string Code, string Name, string[] UoMs, decimal Price);

        private static readonly Customer[] Customers =
        {
            new("C20000", "Northwind Joinery Ltd", "GBP", new[] { "GBP", "EUR" },
                new[] { ("BILL", "14 Mill Lane, Leeds LS2 7HQ") },
                new[] { ("WORKSHOP", "Unit 2, Kirkstall Road, Leeds LS4 2AZ"), ("HEADOFFICE", "14 Mill Lane, Leeds LS2 7HQ"), ("YARD", "Plot 9, Stourton Ind. Est., Leeds LS10 1SZ") }),
            new("C20010", "Northwind Joinery (Bradford) Ltd", "GBP", new[] { "GBP" },
                new[] { ("BILL", "3 Canal Road, Bradford BD1 4AA") }, new[] { ("MAIN", "3 Canal Road, Bradford BD1 4AA") }),
            new("C30010", "Harbour Fit-Out Ltd", "GBP", new[] { "GBP" },
                new[] { ("ACCOUNTS", "1 Quay Street, Hull HU1 1AA") }, new[] { ("SITE-A", "Marina Works, Hull HU1 2BB"), ("STORE", "Unit 14, Sutton Fields, Hull HU7 0XX") }),
            new("C41200", "Fenwick Interiors", "GBP", new[] { "GBP" },
                new[] { ("BILL", "22 High Street, York YO1 8AA") }, new[] { ("YORK", "22 High Street, York YO1 8AA"), ("SHOWROOM", "5 Walmgate, York YO1 9TX") }),
            new("C41250", "Fenwick Kitchens BV", "EUR", new[] { "EUR" },
                new[] { ("BILL", "Keizersgracht 120, Amsterdam") }, new[] { ("NL-DC", "Havenweg 4, Rotterdam") }),
            new("C10020", "Acme Shopfitting Ltd", "GBP", new[] { "GBP" },
                new[] { ("BILL", "8 Station Road, Derby DE1 2AB") }, new[] { ("MAIN", "8 Station Road, Derby DE1 2AB") }),
            new("C10100", "Beacon Carpentry", "GBP", new[] { "GBP" },
                new[] { ("BILL", "41 Beacon Hill, Halifax HX3 6AB") }, new[] { ("MAIN", "41 Beacon Hill, Halifax HX3 6AB") }),
            new("C10230", "Castle Doors & Windows", "GBP", new[] { "GBP" },
                new[] { ("BILL", "2 Castle Gate, Nottingham NG1 6AF") }, new[] { ("FACTORY", "Lenton Lane, Nottingham NG7 2PW") }),
            new("C11002", "Dale Furniture Makers", "GBP", new[] { "GBP" },
                new[] { ("BILL", "Dale Mill, Skipton BD23 1AA") }, new[] { ("MILL", "Dale Mill, Skipton BD23 1AA") }),
            new("C12040", "Eastgate Builders Merchants", "GBP", new[] { "GBP" },
                new[] { ("BILL", "77 Eastgate, Lincoln LN2 1QA") }, new[] { ("BRANCH1", "77 Eastgate, Lincoln LN2 1QA"), ("BRANCH2", "Tritton Road, Lincoln LN6 7QY") }),
            new("C13001", "Granite & Oak Ltd", "GBP", new[] { "GBP" },
                new[] { ("BILL", "9 Market Place, Ripon HG4 1BP") }, new[] { ("MAIN", "9 Market Place, Ripon HG4 1BP") }),
            new("C14500", "Highfield Cabinets", "GBP", new[] { "GBP" },
                new[] { ("BILL", "Highfield Works, Sheffield S2 4QA") }, new[] { ("MAIN", "Highfield Works, Sheffield S2 4QA") }),
            new("C15020", "Kestrel Bathrooms", "GBP", new[] { "GBP" },
                new[] { ("BILL", "17 Kestrel Way, Wakefield WF2 0XE") }, new[] { ("MAIN", "17 Kestrel Way, Wakefield WF2 0XE") }),
        };

        private static readonly Item[] Items =
        {
            new("HNG-075-SS", "Hinge 75mm stainless steel", new[] { "EA", "PK10", "BOX50" }, 1.92m),
            new("HNG-075-BR", "Hinge 75mm brass", new[] { "EA", "PK10" }, 2.35m),
            new("HNG-100-SS", "Hinge 100mm stainless steel", new[] { "EA", "PK10" }, 2.40m),
            new("HDL-BR-128", "Handle 128mm brushed nickel", new[] { "EA", "PK10" }, 2.40m),
            new("HDL-BL-128", "Handle 128mm matt black", new[] { "EA", "PK10" }, 2.55m),
            new("HDL-BR-160", "Handle 160mm brushed nickel", new[] { "EA", "PK10" }, 2.80m),
            new("RUN-450-SC", "Drawer runner 450mm soft-close", new[] { "PAIR", "EA" }, 7.10m),
            new("RUN-500-SC", "Drawer runner 500mm soft-close", new[] { "PAIR", "EA" }, 7.65m),
            new("RUN-450-ST", "Drawer runner 450mm standard", new[] { "PAIR" }, 4.20m),
            new("SCR-430-B200", "Wood screw 4x30 box 200", new[] { "BOX", "CTN10" }, 7.20m),
            new("SCR-440-B200", "Wood screw 4x40 box 200", new[] { "BOX", "CTN10" }, 7.80m),
            new("SCR-430-B1000", "Wood screw 4x30 box 1000", new[] { "BOX" }, 31.50m),
        };

        // UoMEntry values are made up but stable: item index * 10 + position in its UoM list + 1.
        private static ItemRef ToRef(Item item)
        {
            var itemIndex = Array.IndexOf(Items, item);
            return new ItemRef
            {
                ItemCode = item.Code,
                ItemName = item.Name,
                UoMs = item.UoMs.Select((u, i) => new UoMRef { UoMCode = u, UoMEntry = itemIndex * 10 + i + 1 }).ToList()
            };
        }

        private static Customer? FindCustomer(string? code)
            => Customers.FirstOrDefault(c => c.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

        private static Item? FindItem(string? code)
            => Items.FirstOrDefault(i => i.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

        private static void ThrowIfUnavailable()
        {
            if (string.Equals(Environment.GetEnvironmentVariable("SAMPLE_SAP_UNAVAILABLE"), "true", StringComparison.OrdinalIgnoreCase))
                throw new SapUnavailableException();
        }

        private static PagedResult<T> Page<T>(IEnumerable<T> rows, int skip, int take)
        {
            var all = rows.ToList();
            return new PagedResult<T>
            {
                Total = all.Count,
                Items = all.Skip(Math.Max(skip, 0)).Take(Math.Clamp(take <= 0 ? 25 : take, 1, 100)).ToList()
            };
        }

        public Task<PagedResult<BusinessPartnerRef>> SearchCustomersAsync(string? search, int skip, int take, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            var matches = Customers.Where(c => string.IsNullOrWhiteSpace(search)
                || c.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                || c.Name.Contains(search, StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(Page(matches.Select(c => new BusinessPartnerRef
            {
                CardCode = c.Code,
                CardName = c.Name,
                Currency = c.Currency,
                ShipToCount = c.Ship.Length
            }), skip, take));
        }

        public Task<CustomerAddresses> GetAddressesAsync(string cardCode, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            var customer = FindCustomer(cardCode);
            return Task.FromResult(new CustomerAddresses
            {
                BillTo = customer?.Bill.Select(a => new AddressRef { AddressID = a.Id, AddressType = "Bill", DisplayText = a.Text }).ToList() ?? new(),
                ShipTo = customer?.Ship.Select(a => new AddressRef { AddressID = a.Id, AddressType = "Ship", DisplayText = a.Text }).ToList() ?? new()
            });
        }

        public Task<List<string>> GetCurrenciesAsync(string cardCode, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            var customer = FindCustomer(cardCode);
            if (customer == null) return Task.FromResult(new List<string>());

            // The customer's own currency first, then the others SAP would allow.
            var list = new List<string> { customer.Currency };
            list.AddRange(customer.AllowedCurrencies.Where(c => !c.Equals(customer.Currency, StringComparison.OrdinalIgnoreCase)));
            return Task.FromResult(list);
        }

        public Task<PagedResult<ItemRef>> SearchItemsAsync(string? search, int skip, int take, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            var matches = Items.Where(i => string.IsNullOrWhiteSpace(search)
                || i.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                || i.Name.Contains(search, StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(Page(matches.Select(ToRef), skip, take));
        }

        public Task<List<ItemRef>> GetItemsAsync(IReadOnlyCollection<string> itemCodes, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            return Task.FromResult(itemCodes
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(FindItem)
                .Where(i => i != null)
                .Select(i => ToRef(i!))
                .ToList());
        }

        public Task<CodeCheckResult> CheckCodesAsync(CodeCheckRequest request, CancellationToken ct = default)
        {
            ThrowIfUnavailable();
            var customer = FindCustomer(request.CustomerCode);

            return Task.FromResult(new CodeCheckResult
            {
                CustomerFound = customer != null,
                CurrencyAllowed = customer != null && !string.IsNullOrWhiteSpace(request.Currency)
                    && customer.AllowedCurrencies.Contains(request.Currency, StringComparer.OrdinalIgnoreCase),
                ItemsFound = request.ItemCodes
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(code => code, code => FindItem(code) != null, StringComparer.OrdinalIgnoreCase)
            });
        }

        public Task<List<SapPriceResult>> GetPricesAsync(IReadOnlyCollection<SapPriceRequest> lines, CancellationToken ct = default)
        {
            ThrowIfUnavailable();

            // A line that can't be priced is returned as unavailable without failing the others.
            return Task.FromResult(lines.Select(line =>
            {
                var item = FindItem(line.ItemCode);
                var customer = FindCustomer(line.CardCode);
                return item == null || customer == null
                    ? new SapPriceResult { LineIndex = line.LineIndex, Available = false }
                    : new SapPriceResult
                    {
                        LineIndex = line.LineIndex,
                        Available = true,
                        Price = item.Price,
                        Currency = customer.Currency,
                        Discount = 0
                    };
            }).ToList());
        }
    }
}
