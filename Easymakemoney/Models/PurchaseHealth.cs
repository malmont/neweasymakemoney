using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// « Mes achats » (lot LISIBILITÉ-B, GET /api/gestion/achats/sante) : l'argent placé dans le stock, ce que devient chaque commande
    /// reçue, les articles qui dorment. Mots alignés sur la gestion web. Lecture tolérante : un champ absent, null ou cassé fait
    /// disparaître sa ligne, jamais la carte ni l'écran.
    /// </summary>
    public sealed class PurchaseHealth
    {
        public const string Title = "Mes achats";
        public const string StockTitle = "L'argent placé dans le stock";
        public const string OrdersTitle = "Mes commandes reçues";
        public const string OrdersHelp = "Les ventes vont d'abord aux plus vieilles commandes du même article.";
        public const string NoOrdersText = "Aucune commande reçue sur cette durée.";
        public const string DormantTitle = "Les articles qui dorment";
        public const string DormantHelp = "Aucune vente depuis 60 jours.";
        public const string NoDormantText = "Aucun article ne dort.";
        public const string ManagerOnlyText = "Réservé au gérant.";
        public const string TooManyRequestsText = "Trop de demandes en peu de temps : réessayez dans une minute.";

        /// <summary>Durées proposées, en mois ; 6 par défaut (comme le serveur).</summary>
        public static readonly IReadOnlyList<int> MonthChoices = new[] { 1, 3, 6, 12, 24 };
        public const int DefaultMonths = 6;

        public DateTime? From { get; init; }
        public DateTime? To { get; init; }
        public string? Currency { get; init; }
        public long? StockCostValue { get; init; }
        public int? UnknownCostItems { get; init; }
        public long? UnknownCostSaleValue { get; init; }
        public List<PurchaseOrderHealth> Orders { get; init; } = new();
        public int? DormantCount { get; init; }
        public long? DormantCostValue { get; init; }
        public int? DormantUnknownCostCount { get; init; }
        public List<DormantItem> DormantItems { get; init; } = new();
        public List<string> Caveats { get; init; } = new();

        /// <summary>« du 18/06/2026 au 17/12/2026 » ; vide sans les deux dates.</summary>
        public string RangeText => From is { } from && To is { } to ? $"du {FigureTexts.Day(from)} au {FigureTexts.Day(to)}" : string.Empty;
        public bool HasRangeText => RangeText.Length > 0;

        public string StockValueText => StockCostValue is { } value ? Money(value, Currency) : string.Empty;
        public bool HasStockValue => StockValueText.Length > 0;

        /// <summary>« 7 articles en stock sans coût (valeur au prix de vente 1 454,00 $) ».</summary>
        public string UnknownCostText
        {
            get
            {
                if (UnknownCostItems is not int count || count <= 0)
                    return string.Empty;
                var items = count == 1 ? "1 article en stock sans coût" : $"{count} articles en stock sans coût";
                return UnknownCostSaleValue is { } sale ? $"{items} (valeur au prix de vente {Money(sale, Currency)})" : items;
            }
        }
        public bool HasUnknownCost => UnknownCostText.Length > 0;

        public bool HasNoOrders => Orders.Count == 0;

        /// <summary>« 21 articles, 16 193,60 $ bloqués » ; sans coût connu : le nombre seul.</summary>
        public string DormantSummaryText
        {
            get
            {
                if (DormantCount is not int count)
                    return string.Empty;
                var items = count == 1 ? "1 article" : $"{count} articles";
                return DormantCostValue is { } cost ? $"{items}, {Money(cost, Currency)} bloqués" : items;
            }
        }
        public bool HasDormantSummary => DormantSummaryText.Length > 0;

        public string DormantUnknownCostText => DormantUnknownCostCount is int n && n > 0
            ? n == 1 ? "1 article qui dort n'a pas de coût connu : l'argent bloqué est incomplet." : $"{n} articles qui dorment n'ont pas de coût connu : l'argent bloqué est incomplet."
            : string.Empty;
        public bool HasDormantUnknownCost => DormantUnknownCostText.Length > 0;

        public bool HasNoDormant => DormantItems.Count == 0 && (DormantCount ?? 0) == 0;

        /// <summary>Les mises en garde traduites ; un code inconnu n'est pas montré.</summary>
        public List<string> CaveatTexts => Caveats.Select(CaveatText).Where(text => text.Length > 0).Distinct().ToList();

        public static string CaveatText(string? code) => code switch
        {
            "UNKNOWN_COST" => "Certains articles n'ont pas de coût d'achat : les valeurs et les marges sont incomplètes.",
            "STOCK_NOT_FROM_ORDERS" => "Une partie du stock ne vient d'aucune commande enregistrée.",
            "RECEPTION_DATE_APPROXIMATE" => "Certaines dates de réception sont approximatives.",
            "PRICES_INCLUDE_TAX" => "« Si tout est vendu » compte les prix affichés, taxes comprises ; les ventes sont hors taxes.",
            _ => string.Empty,
        };

        public static PurchaseHealth Read(JToken? json)
        {
            if (json is not JObject root)
                return new PurchaseHealth();

            var currency = InvoiceExtraction.Text(root["currency"]);
            var range = root["range"] as JObject;
            var stock = root["stock"] as JObject;
            var dormant = root["dormant"] as JObject;
            return new PurchaseHealth
            {
                From = TileScreenDates.Parse(range?["from"]),
                To = TileScreenDates.Parse(range?["to"]),
                Currency = currency,
                StockCostValue = InvoiceExtraction.Long(stock?["costValue"]),
                UnknownCostItems = InvoiceExtraction.Int(stock?["unknownCostItems"]),
                UnknownCostSaleValue = InvoiceExtraction.Long(stock?["unknownCostSaleValue"]),
                Orders = (root["orders"] as JArray)?.OfType<JObject>().Select(order => PurchaseOrderHealth.Read(order, currency)).ToList()
                    ?? new List<PurchaseOrderHealth>(),
                DormantCount = InvoiceExtraction.Int(dormant?["count"]),
                DormantCostValue = InvoiceExtraction.Long(dormant?["costValue"]),
                DormantUnknownCostCount = InvoiceExtraction.Int(dormant?["unknownCostCount"]),
                DormantItems = (dormant?["items"] as JArray)?.OfType<JObject>().Select(item => DormantItem.Read(item, currency))
                    .Where(item => item.Name.Length > 0).ToList() ?? new List<DormantItem>(),
                Caveats = (root["caveats"] as JArray)?.Select(InvoiceExtraction.Text).OfType<string>().ToList() ?? new List<string>(),
            };
        }

        internal static string Money(long cents, string? currency) => SiteCurrency.FormatCents(cents, null, currency ?? SiteCurrency.CurrentCurrency);

        internal static string Pieces(int count, string singular, string plural) => count is 0 or 1 ? $"{count} {singular}" : $"{count} {plural}";
    }

    /// <summary>Une commande fournisseur reçue dans la plage : une carte.</summary>
    public sealed class PurchaseOrderHealth
    {
        public int? Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Supplier { get; init; }
        public DateTime? ReceivedAt { get; init; }
        public bool ReceptionApproximate { get; init; }
        public long? Invested { get; init; }
        public int? Received { get; init; }
        public int? Sold { get; init; }
        public int? Remaining { get; init; }
        public double? SoldPercent { get; init; }
        public double? RecoveredPercent { get; init; }
        public long? MarginRealized { get; init; }
        public long? IfAllSoldRevenue { get; init; }
        public long? IfAllSoldMargin { get; init; }
        public DateTime? SellOutDate { get; init; }
        public bool SoldOut { get; init; }
        public string? State { get; init; }
        public string? WatchName { get; init; }
        public int? WatchRemaining { get; init; }
        public DateTime? WatchLastSaleAt { get; init; }
        public string? Currency { get; init; }

        public string Title => Name.Length > 0 ? Name : Supplier ?? (Id is int id ? $"Commande n° {id}" : "Commande");

        /// <summary>Le fournisseur, s'il n'est pas déjà dans le nom.</summary>
        public string SupplierText => !string.IsNullOrWhiteSpace(Supplier) && !Name.Contains(Supplier!, StringComparison.OrdinalIgnoreCase) ? Supplier! : string.Empty;
        public bool HasSupplier => SupplierText.Length > 0;

        public string StateText => StateLabel(State);
        public Color StateColor => StateColorFor(State);
        public Color StateBackground => StateBackgroundFor(State);
        public bool HasState => StateText.Length > 0;

        public static string StateLabel(string? state) => state switch
        {
            "new" => "Nouvelle",
            "selling" => "Se vend bien",
            "slow" => "Se vend lentement",
            "dormant" => "Dort",
            "sold_out" => "Tout vendu",
            _ => string.Empty,
        };

        public static Color StateColorFor(string? state) => state switch
        {
            "selling" or "sold_out" => PrevRules.ColorOf("green"),
            "slow" => PrevRules.ColorOf("orange"),
            "dormant" => PrevRules.ColorOf("red"),
            _ => PrevRules.ColorOf(null),
        };

        public static Color StateBackgroundFor(string? state) => state switch
        {
            "selling" or "sold_out" => SummaryRules.ToneBackground("good"),
            "slow" => SummaryRules.ToneBackground("watch"),
            "dormant" => SummaryRules.ToneBackground("bad"),
            _ => SummaryRules.ToneBackground(null),
        };

        /// <summary>« reçue le 15/12/2026 », « reçue environ le … ».</summary>
        public string ReceivedText => ReceivedAt is { } date
            ? ReceptionApproximate ? $"reçue environ le {FigureTexts.Day(date)}" : $"reçue le {FigureTexts.Day(date)}"
            : string.Empty;
        public bool HasReceived => ReceivedText.Length > 0;

        public string InvestedText => Invested is { } value ? $"Investi : {PurchaseHealth.Money(value, Currency)}" : string.Empty;
        public bool HasInvested => InvestedText.Length > 0;

        /// <summary>« Vendu 12,5 % (3 sur 24 pièces) ».</summary>
        public string SoldText
        {
            get
            {
                if (SoldPercent is not double percent)
                    return string.Empty;
                var text = $"Vendu {FigureTexts.Percent(percent)}";
                return Sold is int sold && Received is int received
                    ? $"{text} ({sold} sur {PurchaseHealth.Pieces(received, "pièce", "pièces")})"
                    : text;
            }
        }
        public bool HasSold => SoldText.Length > 0;

        /// <summary>« Remboursé 40 % (marge réalisée 120,00 $) ».</summary>
        public string RecoveredText
        {
            get
            {
                if (RecoveredPercent is not double percent)
                    return string.Empty;
                var text = $"Remboursé {FigureTexts.Percent(percent)}";
                return MarginRealized is { } margin ? $"{text} (marge réalisée {PurchaseHealth.Money(margin, Currency)})" : text;
            }
        }
        public bool HasRecovered => RecoveredText.Length > 0;

        public string IfAllSoldText => IfAllSoldRevenue is { } revenue
            ? IfAllSoldMargin is { } margin
                ? $"Si tout est vendu : ventes {PurchaseHealth.Money(revenue, Currency)}, marge {PurchaseHealth.Money(margin, Currency)}"
                : $"Si tout est vendu : ventes {PurchaseHealth.Money(revenue, Currency)}"
            : string.Empty;
        public bool HasIfAllSold => IfAllSoldText.Length > 0;

        public string SellOutText => SoldOut || State == "sold_out"
            ? "Tout vendu"
            : SellOutDate is { } date ? $"Tout vendu vers le {FigureTexts.Day(date)}" : "Pas de vente ces 30 derniers jours";

        public Color SellOutColor => SoldOut || State == "sold_out" || SellOutDate != null ? PrevRules.ColorOf(null) : PrevRules.ColorOf("orange");

        /// <summary>« À surveiller : Casquette brodée, 17 restantes, dernière vente le 29/10/2026 ».</summary>
        public string WatchText
        {
            get
            {
                if (string.IsNullOrWhiteSpace(WatchName))
                    return string.Empty;
                var parts = new List<string> { WatchName! };
                if (WatchRemaining is int remaining)
                    parts.Add(PurchaseHealth.Pieces(remaining, "restante", "restantes"));
                parts.Add(WatchLastSaleAt is { } last ? $"dernière vente le {FigureTexts.Day(last)}" : "jamais vendu");
                return "À surveiller : " + string.Join(", ", parts);
            }
        }
        public bool HasWatch => WatchText.Length > 0;

        public static PurchaseOrderHealth Read(JObject item, string? currency)
        {
            var ifAllSold = item["ifAllSold"] as JObject;
            var watch = item["watch"] as JObject;
            return new PurchaseOrderHealth
            {
                Id = InvoiceExtraction.Int(item["id"]),
                Name = InvoiceExtraction.Text(item["name"]) ?? string.Empty,
                Supplier = InvoiceExtraction.Text(item["supplier"]),
                ReceivedAt = TileScreenDates.Parse(item["receivedAt"]),
                ReceptionApproximate = TileScreenDates.Bool(item["receptionApproximate"]) == true,
                Invested = InvoiceExtraction.Long(item["invested"]),
                Received = InvoiceExtraction.Int(item["received"]),
                Sold = InvoiceExtraction.Int(item["sold"]),
                Remaining = InvoiceExtraction.Int(item["remaining"]),
                SoldPercent = InvoiceExtraction.Double(item["soldPercent"]),
                RecoveredPercent = InvoiceExtraction.Double(item["recoveredPercent"]),
                MarginRealized = InvoiceExtraction.Long(item["marginRealized"]),
                IfAllSoldRevenue = InvoiceExtraction.Long(ifAllSold?["revenue"]),
                IfAllSoldMargin = InvoiceExtraction.Long(ifAllSold?["margin"]),
                SellOutDate = TileScreenDates.Parse(item["sellOutDate"]),
                SoldOut = TileScreenDates.Bool(item["soldOut"]) == true,
                State = InvoiceExtraction.Text(item["state"]),
                WatchName = InvoiceExtraction.Text(watch?["name"]),
                WatchRemaining = InvoiceExtraction.Int(watch?["remaining"]),
                WatchLastSaleAt = TileScreenDates.Parse(watch?["lastSaleAt"]),
                Currency = currency,
            };
        }
    }

    /// <summary>Un article qui dort : en stock, aucune vente depuis 60 jours.</summary>
    public sealed class DormantItem
    {
        public string Name { get; init; } = string.Empty;
        public int? Stock { get; init; }
        public long? CostValue { get; init; }
        public DateTime? LastSaleAt { get; init; }
        public DateTime? FirstEntryAt { get; init; }
        public string? Currency { get; init; }

        public string StockText => Stock is int stock ? $"Stock : {stock}" : string.Empty;
        public bool HasStock => StockText.Length > 0;

        public string CostText => CostValue is { } cost ? $"Argent bloqué : {PurchaseHealth.Money(cost, Currency)}" : "Argent bloqué : coût inconnu";

        public string LastSaleText => LastSaleAt is { } last ? $"Dernière vente le {FigureTexts.Day(last)}" : "Jamais vendu";

        public string EntryText => FirstEntryAt is { } entry ? $"Entré le {FigureTexts.Day(entry)}" : string.Empty;
        public bool HasEntry => EntryText.Length > 0;

        public static DormantItem Read(JObject item, string? currency) => new()
        {
            Name = InvoiceExtraction.Text(item["name"]) ?? string.Empty,
            Stock = InvoiceExtraction.Int(item["stock"]),
            CostValue = InvoiceExtraction.Long(item["costValue"]),
            LastSaleAt = TileScreenDates.Parse(item["lastSaleAt"]),
            FirstEntryAt = TileScreenDates.Parse(item["firstEntryAt"]),
            Currency = currency,
        };
    }
}
