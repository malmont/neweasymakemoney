using System.Globalization;
using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// « Proposez-moi des budgets » (lot backend PREV-6, contrat docs/prev-gestion.md § 7) : trois scénarios calculés par le serveur
    /// (forte, moyenne, prudente) et un commentaire de l'IA lu par la console. L'IA ne valide jamais : le gérant choisit et confirme.
    /// </summary>
    public class PrevProposalResponse
    {
        public string? notice { get; set; }
        public List<PrevScenario> scenarios { get; set; } = new();
        public PrevCommentaryRef? commentary { get; set; }

        /// <summary>Mises en garde générales (codes), forme libre ; lues par PrevProposalRules.Caveats.</summary>
        [JsonConverter(typeof(RawJTokenConverter))]
        public JToken? caveats { get; set; }
    }

    public class PrevCommentaryRef
    {
        public int conversationId { get; set; }
        public int messageId { get; set; }
        public string? state { get; set; }
    }

    public class PrevScenario
    {
        public string key { get; set; } = string.Empty;
        public PrevBounds? bounds { get; set; }

        /// <summary>Entrées du scénario, renvoyées telles quelles à la validation (jamais reconstruites ici) : les dates restent du texte.</summary>
        [JsonConverter(typeof(RawJObjectConverter))]
        public JObject? inputs { get; set; }

        public PrevSimulation? simulation { get; set; }

        /// <summary>
        /// Deux repères du serveur sur le scénario : {"cashSafe": true|false|null, "enoughStock": true|false}. Gardé brut et
        /// lu par PrevProposalRules.CandidateBadge : une forme absente ou illisible ne donne aucune pastille.
        /// </summary>
        [JsonConverter(typeof(RawJTokenConverter))]
        public JToken? candidates { get; set; }

        [JsonIgnore]
        public string? Currency { get; set; }

        public string Title => PrevProposalRules.ScenarioTitle(key);

        /// <summary>« Trésorerie sûre » : vert si oui, orange si non ; aucune pastille sans solde de trésorerie (null).</summary>
        public PrevBadge? CashSafeBadge => PrevProposalRules.CandidateBadge(candidates, "cashSafe");

        /// <summary>« Assez de stock » : vert si oui, orange si non.</summary>
        public PrevBadge? EnoughStockBadge => PrevProposalRules.CandidateBadge(candidates, "enoughStock");

        public string BoundsText => bounds == null
            ? string.Empty
            : $"Publicité ×{PrevProposalRules.Factor(bounds.ads)} · achats ×{PrevProposalRules.Factor(bounds.purchases)} · promotions {(bounds.promotions ? "gardées" : "retirées")}";

        public string PeriodText => simulation == null ? string.Empty : $"Du {PrevRules.Range(simulation.from, simulation.to)}";

        /// <summary>« Hiver 2026-2027 et Printemps 2027 » : périodes couvertes (vide pour un plan libre).</summary>
        public string PeriodsText => PrevPeriodRules.Names(simulation?.periods);

        public bool HasPeriods => PeriodsText.Length > 0;

        /// <summary>Comparaison à l'an dernier rédigée par le serveur, seulement si elle est à montrer.</summary>
        public string VsLastYearText => simulation?.vsLastYear?.ShownText ?? string.Empty;

        public bool HasVsLastYear => VsLastYearText.Length > 0;

        /// <summary>Ce que valider ce scénario reprend aux plans suivis (replaces[]) ; vide si rien n'est touché.</summary>
        public string ReplacesText => PrevPeriodRules.ReplacesText(simulation?.replaces);

        public bool HasReplaces => ReplacesText.Length > 0;

        public string SalesText => simulation == null ? string.Empty : PrevProposalRules.Range("Ventes", simulation.months.Select(month => month.sales), Currency);

        public string ResultText => simulation == null ? string.Empty : PrevProposalRules.Range("Résultat", simulation.months.Select(month => month.result), Currency);

        public string TreasuryText => simulation == null ? string.Empty : PrevProposalRules.LowestTreasury(simulation, Currency);

        public string ChargesText => simulation == null
            ? string.Empty
            : $"Achats {SiteCurrency.FormatCents(simulation.months.Sum(month => month.purchases), null, Currency)} · dépenses {SiteCurrency.FormatCents(simulation.months.Sum(month => month.charges?.total ?? 0), null, Currency)}";

        public bool CanChoose => inputs != null && !string.IsNullOrEmpty(simulation?.previewHash);
    }

    /// <summary>
    /// Lit un objet JSON sans transformer ses dates : par défaut Newtonsoft change « 2026-12-03 » en date, qui repartirait
    /// en « 2026-12-03T00:00:00 » et ne correspondrait plus aux entrées calculées par le serveur.
    /// </summary>
    public class RawJObjectConverter : JsonConverter<JObject?>
    {
        public override JObject? ReadJson(JsonReader reader, Type objectType, JObject? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;
            var previous = reader.DateParseHandling;
            reader.DateParseHandling = DateParseHandling.None;
            try
            {
                return JObject.Load(reader);
            }
            finally
            {
                reader.DateParseHandling = previous;
            }
        }

        public override void WriteJson(JsonWriter writer, JObject? value, JsonSerializer serializer)
        {
            if (value == null)
                writer.WriteNull();
            else
                value.WriteTo(writer);
        }
    }

    /// <summary>Comme RawJObjectConverter, pour un objet ou un tableau : les dates restent du texte.</summary>
    public class RawJTokenConverter : JsonConverter<JToken?>
    {
        public override JToken? ReadJson(JsonReader reader, Type objectType, JToken? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;
            var previous = reader.DateParseHandling;
            reader.DateParseHandling = DateParseHandling.None;
            try
            {
                return JToken.Load(reader);
            }
            finally
            {
                reader.DateParseHandling = previous;
            }
        }

        public override void WriteJson(JsonWriter writer, JToken? value, JsonSerializer serializer)
        {
            if (value == null)
                writer.WriteNull();
            else
                value.WriteTo(writer);
        }
    }

    public class PrevBounds
    {
        public double ads { get; set; }
        public double purchases { get; set; }
        public bool promotions { get; set; }
    }

    /// <summary>Simulation d'un scénario (même forme que POST gestion/prev/simulation) ; previewHash est exigé pour valider.</summary>
    public class PrevSimulation
    {
        public string? notice { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public List<PrevSimulationMonth> months { get; set; } = new();
        public List<string> caveats { get; set; } = new();
        public string? previewHash { get; set; }

        /// <summary>Périodes couvertes (§ 19.3) ; null pour un plan libre.</summary>
        public List<PrevPeriodRef>? periods { get; set; }

        /// <summary>Plans suivis touchés par la validation (§ 19.4) ; vide si rien.</summary>
        public List<PrevReplace>? replaces { get; set; }

        public PrevVsLastYear? vsLastYear { get; set; }
    }

    public class PrevSimulationMonth
    {
        public int index { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public PrevRange? sales { get; set; }
        public long grossMargin { get; set; }
        public PrevCharges? charges { get; set; }
        public long purchases { get; set; }
        public PrevRange? result { get; set; }
        public long? breakEvenSales { get; set; }
        public long stockEnd { get; set; }

        /// <summary>Null sans solde de trésorerie connu.</summary>
        public PrevRange? treasury { get; set; }
    }

    /// <summary>Valeur centrale et fourchette prudente (low) – favorable (high), en cents.</summary>
    public class PrevRange
    {
        public long central { get; set; }
        public long low { get; set; }
        public long high { get; set; }
    }

    public class PrevCharges
    {
        public long @fixed { get; set; }
        public long ads { get; set; }
        public long trip { get; set; }
        public long expenseNotes { get; set; }
        public long total { get; set; }
    }

    /// <summary>201 de POST gestion/prev/plans : le plan écrit et les périodes fermées laissées telles quelles.</summary>
    public class PrevPlanCreated
    {
        public PrevCurrentPlan? plan { get; set; }
        public List<PrevSkippedPeriod> skipped { get; set; } = new();
    }

    public class PrevSkippedPeriod
    {
        public int periodId { get; set; }
        public string? periodKey { get; set; }
        public string? reason { get; set; }
    }

    /// <summary>Échange de la console (GET gestion/console/conversations/{id}) : seul ce qui sert au commentaire est lu.</summary>
    public class ConsoleConversation
    {
        public int id { get; set; }
        public List<ConsoleMessage> messages { get; set; } = new();
    }

    public class ConsoleMessage
    {
        public int messageId { get; set; }
        public string? role { get; set; }

        /// <summary>pending, done ou failed.</summary>
        public string? state { get; set; }

        public List<ConsoleBlock> blocks { get; set; } = new();

        /// <summary>Le texte des blocs « text », dans l'ordre ; les autres blocs (chiffres, liens) restent pour le web.</summary>
        public string Text => string.Join("\n\n", blocks
            .Where(block => block.type == "text" && !string.IsNullOrWhiteSpace(block.text))
            .Select(block => block.text!.Trim()));
    }

    public class ConsoleBlock
    {
        public string? type { get; set; }
        public string? text { get; set; }
    }

    public static class PrevProposalRules
    {
        public const int Cost = 2;

        /// <summary>Délais de relecture du commentaire : 2, 4, 8 puis 15 s, au plus 12 relectures (environ 2 min 30).</summary>
        public static readonly IReadOnlyList<TimeSpan> PollDelays = new[]
        {
            TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(15),
        };

        public const int MaxPolls = 12;

        public static TimeSpan PollDelay(int polls) => polls < PollDelays.Count ? PollDelays[polls] : PollDelays[^1];

        public static string ScenarioTitle(string? key) => key switch
        {
            "strong" => "Hypothèse forte",
            "medium" => "Hypothèse moyenne",
            "cautious" => "Hypothèse prudente",
            _ => "Autre hypothèse",
        };

        /// <summary>Codes de mises en garde montrés sur l'écran des budgets proposés.</summary>
        public static readonly IReadOnlyList<string> ShownCaveats = new[]
        {
            "TARGET_EXCEEDS_STOCK", "UNKNOWN_COST", "AVERAGE_MISSING_USED_PACE", "TAXES_ESTIMATED", "TAXES_EXCLUDED", "ITEMS_AFTER_END",
        };

        /// <summary>
        /// Corps de POST gestion/prev/propositions : la langue à la racine ; dans « inputs », la plage de périodes
        /// (periods {fromId, toId}) et la méthode des ventes si le gérant en a choisi une. Jamais de mois ni de dates.
        /// </summary>
        public static Dictionary<string, object> ProposeBody(PrevPlanInputs? inputs)
        {
            var body = new Dictionary<string, object> { ["locale"] = "fr" };
            if (inputs is not { FromId: > 0, ToId: > 0 })
                return body;
            var values = new Dictionary<string, object> { ["periods"] = PrevPeriodRules.PeriodsValue(inputs.FromId, inputs.ToId) };
            if (!string.IsNullOrWhiteSpace(inputs.SalesMethod))
                values["salesMethod"] = inputs.SalesMethod;
            body["inputs"] = values;
            return body;
        }

        /// <summary>
        /// Pastille d'un repère du scénario (cashSafe, enoughStock) : true = vert « … : oui », false = orange « … : non » ;
        /// null, absent ou d'une autre forme = pas de pastille.
        /// </summary>
        public static PrevBadge? CandidateBadge(JToken? candidates, string key)
        {
            if (candidates is not JObject values || values[key] is not JValue { Type: JTokenType.Boolean } flag)
                return null;

            var yes = flag.Value<bool>();
            var name = key == "cashSafe" ? "Trésorerie sûre" : "Assez de stock";
            return new PrevBadge
            {
                Key = key,
                state = yes ? "on_track" : "watch",
                label = $"{name} : {(yes ? "oui" : "non")}",
            };
        }

        /// <summary>
        /// Mises en garde à montrer (ShownCaveats) : celles de la racine et de chaque scénario, en clair, sans doublon.
        /// Une forme inattendue est ignorée.
        /// </summary>
        public static List<string> Caveats(PrevProposalResponse response)
        {
            var codes = Codes(response.caveats)
                .Concat(response.scenarios.SelectMany(scenario => scenario.simulation?.caveats ?? new List<string>()));
            return codes
                .Where(code => ShownCaveats.Contains(code))
                .Distinct()
                .Select(PrevRules.CaveatText)
                .ToList();
        }

        private static IEnumerable<string> Codes(JToken? token) => token switch
        {
            JArray list => list.OfType<JValue>().Where(value => value.Type == JTokenType.String).Select(value => value.Value<string>()!),
            JValue { Type: JTokenType.String } single => new[] { single.Value<string>()! },
            _ => Enumerable.Empty<string>(),
        };

        public static string Factor(double value) => value.ToString("0.##", CultureInfo.CurrentCulture);

        /// <summary>« Ventes 1 200 € (900 € à 1 500 €) » : sommes des mois, valeur centrale puis fourchette.</summary>
        public static string Range(string label, IEnumerable<PrevRange?> values, string? currency)
        {
            var list = values.Where(value => value != null).Select(value => value!).ToList();
            if (list.Count == 0)
                return $"{label} : non calculable";
            string Money(long cents) => SiteCurrency.FormatCents(cents, null, currency);
            return $"{label} {Money(list.Sum(value => value.central))} ({Money(list.Sum(value => value.low))} à {Money(list.Sum(value => value.high))})";
        }

        public static string LowestTreasury(PrevSimulation simulation, string? currency)
        {
            var values = simulation.months.Where(month => month.treasury != null).Select(month => month.treasury!.low).ToList();
            return values.Count == 0
                ? "Trésorerie : non calculée (aucun solde saisi)"
                : $"Trésorerie la plus basse (prudente) {SiteCurrency.FormatCents(values.Min(), null, currency)}";
        }

        /// <summary>Corps de POST gestion/prev/plans : les entrées du scénario telles quelles, plus le previewHash.</summary>
        public static JObject ValidationBody(JObject inputs, string previewHash)
        {
            var body = (JObject)inputs.DeepClone();
            body["previewHash"] = previewHash;
            return body;
        }

        /// <summary>
        /// La simulation à jour renvoyée avec PREVIEW_CHANGED. Le corps d'erreur a déjà été lu avec les dates converties :
        /// on les réécrit en jours (yyyy-MM-dd), seule forme de date d'une simulation.
        /// </summary>
        public static PrevSimulation? SimulationFromBody(JObject? body)
        {
            if (body?["simulation"] is not JObject simulation)
                return null;
            var json = JsonConvert.SerializeObject(simulation, new JsonSerializerSettings { DateFormatString = "yyyy-MM-dd" });
            return JsonConvert.DeserializeObject<PrevSimulation>(json, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
        }

        /// <summary>
        /// Texte de la fenêtre avant « Valider ce plan » : le scénario, ses périodes, ce qu'il reprend aux plans suivis (replaces[]),
        /// puis ce qui sera écrit.
        /// </summary>
        public static string ConfirmText(PrevScenario scenario) =>
            $"{scenario.Title}, {scenario.PeriodText.ToLowerInvariant()}"
            + (scenario.HasPeriods ? $" ({scenario.PeriodsText})" : string.Empty) + ".\n\n"
            + (scenario.HasReplaces ? scenario.ReplacesText + "\n\n" : string.Empty)
            + "Le plan sera écrit : les budgets des périodes concernées seront remplacés par ceux du plan"
            + (scenario.inputs?["trip"] is JObject ? ", et le voyage d'achat sera créé" : string.Empty)
            + ". Une période déjà clôturée n'est pas touchée.\n\nVous pourrez valider un autre plan plus tard.";

        /// <summary>Périodes laissées telles quelles : fermées, ou qui gardent leur propre plan (PERIOD_HAS_OWN_PLAN).</summary>
        public static string SkippedText(IReadOnlyCollection<PrevSkippedPeriod> skipped)
        {
            var own = skipped.Where(period => period.reason == "PERIOD_HAS_OWN_PLAN").ToList();
            var closed = skipped.Count - own.Count;
            var sentences = new List<string>();
            if (closed > 0)
                sentences.Add($"{closed} période{(closed > 1 ? "s" : string.Empty)} déjà clôturée{(closed > 1 ? "s" : string.Empty)} n'{(closed > 1 ? "ont" : "a")} pas été touchée{(closed > 1 ? "s" : string.Empty)}.");
            if (own.Count > 0)
                sentences.Add($"{own.Count} période{(own.Count > 1 ? "s gardent leur" : " garde son")} propre plan.");
            return string.Join(" ", sentences);
        }

        public static string? RefusalText(string? code) => code switch
        {
            "TRIP_OVERLAP" => "Les dates du voyage de ce scénario chevauchent un autre voyage. Changez le voyage dans la gestion web, puis recommencez.",
            "PREVIEW_CHANGED" => "Vos chiffres ont changé depuis le calcul : le scénario a été mis à jour. Vérifiez-le, puis confirmez à nouveau.",
            _ => PrevPeriodRules.CodeText(null, code) ?? PrevRules.RefusalText(code),
        };

        /// <summary>Comme RefusalText, en lisant d'abord un refus de champ des périodes dans le corps (422 fields.periods…).</summary>
        public static string? RefusalText(string? code, JObject? body) =>
            PrevPeriodRules.RefusalText(body, code) ?? RefusalText(code);
    }
}
