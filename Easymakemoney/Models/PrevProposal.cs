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

        /// <summary>Propositions en plus (cashSafe, enoughStock), objet ou tableau ; lues par PrevProposalRules.Candidates.</summary>
        [JsonConverter(typeof(RawJTokenConverter))]
        public JToken? candidates { get; set; }

        /// <summary>Mises en garde générales (codes), forme libre ; lues par PrevProposalRules.Caveats.</summary>
        [JsonConverter(typeof(RawJTokenConverter))]
        public JToken? caveats { get; set; }
    }

    /// <summary>
    /// Entrées données à « Me faire proposer des budgets » par le raccourci « Préparer une période » : début, durée en mois,
    /// méthode des ventes, avec la méthode conseillée par le serveur et sa raison (affichées seulement).
    /// </summary>
    public class PrevProposalInputs
    {
        public string? StartDate { get; set; }
        public int? Months { get; set; }
        public string? SalesMethod { get; set; }
        public string? RecommendedMethod { get; set; }
        public string? RecommendedReason { get; set; }
        public string? PeriodText { get; set; }

        public string RecommendationText => string.IsNullOrWhiteSpace(RecommendedMethod)
            ? string.Empty
            : $"Méthode conseillée : {PreparationRules.MethodLabel(RecommendedMethod)}"
              + (string.IsNullOrWhiteSpace(RecommendedReason) ? string.Empty : $". {RecommendedReason.Trim()}");

        public bool HasRecommendation => RecommendationText.Length > 0;

        public string SummaryText => string.Join(" · ", new[]
        {
            StartDate != null ? $"À partir du {PrevRules.Day(StartDate)}" : null,
            Months is { } months ? $"sur {months} mois" : null,
            SalesMethod != null ? $"ventes : {PreparationRules.MethodLabel(SalesMethod).ToLowerInvariant()}" : null,
        }.Where(part => part != null));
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

        /// <summary>Propositions en plus servies dans le scénario (même lecture que celles de la racine).</summary>
        [JsonConverter(typeof(RawJTokenConverter))]
        public JToken? candidates { get; set; }

        [JsonIgnore]
        public string? Currency { get; set; }

        public string Title => PrevProposalRules.ScenarioTitle(key);

        /// <summary>Ce que fait une proposition en plus (« Trésorerie sûre », « Assez de stock ») ; vide pour les trois hypothèses.</summary>
        public string Description => PrevProposalRules.ScenarioDescription(key);

        public bool HasDescription => Description.Length > 0;

        public string BoundsText => bounds == null
            ? string.Empty
            : $"Publicité ×{PrevProposalRules.Factor(bounds.ads)} · achats ×{PrevProposalRules.Factor(bounds.purchases)} · promotions {(bounds.promotions ? "gardées" : "retirées")}";

        public string PeriodText => simulation == null ? string.Empty : $"Du {PrevRules.Range(simulation.from, simulation.to)}";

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
            "cashSafe" => "Trésorerie sûre",
            "enoughStock" => "Assez de stock",
            _ => "Autre hypothèse",
        };

        public static string ScenarioDescription(string? key) => key switch
        {
            "cashSafe" => "Achats réduits pour rester au-dessus du seuil de trésorerie.",
            "enoughStock" => "Assez de stock pour les ventes visées : stock disponible + 20 %.",
            _ => string.Empty,
        };

        /// <summary>Propositions en plus reconnues, dans l'ordre d'affichage.</summary>
        public static readonly IReadOnlyList<string> CandidateKeys = new[] { "cashSafe", "enoughStock" };

        /// <summary>Codes de mises en garde montrés sur l'écran des budgets proposés.</summary>
        public static readonly IReadOnlyList<string> ShownCaveats = new[]
        {
            "TARGET_EXCEEDS_STOCK", "UNKNOWN_COST", "AVERAGE_MISSING_USED_PACE", "TAXES_ESTIMATED", "TAXES_EXCLUDED",
        };

        /// <summary>Corps de POST gestion/prev/propositions : la langue, plus les entrées du raccourci quand il y en a.</summary>
        public static Dictionary<string, object> ProposeBody(PrevProposalInputs? inputs)
        {
            var body = new Dictionary<string, object> { ["locale"] = "fr" };
            if (inputs?.StartDate is { } start)
                body["startDate"] = start;
            if (inputs?.Months is { } months)
                body["months"] = months;
            if (inputs?.SalesMethod is { } method)
                body["salesMethod"] = method;
            return body;
        }

        /// <summary>
        /// Propositions « Trésorerie sûre » et « Assez de stock », lues avec tolérance : objet indexé par clé ou tableau
        /// d'objets portant « key », à la racine puis dans chaque scénario. La première trouvée pour une clé l'emporte ;
        /// une clé inconnue ou une forme illisible est ignorée. Aucune : liste vide, rien ne change.
        /// </summary>
        public static List<PrevScenario> Candidates(PrevProposalResponse response)
        {
            var found = new Dictionary<string, PrevScenario>();
            foreach (var source in new[] { response.candidates }.Concat(response.scenarios.Select(scenario => scenario.candidates)))
            {
                foreach (var (key, value) in CandidateEntries(source))
                {
                    if (!CandidateKeys.Contains(key) || found.ContainsKey(key))
                        continue;
                    if (ReadCandidate(key, value) is { } candidate)
                        found[key] = candidate;
                }
            }

            return CandidateKeys.Where(found.ContainsKey).Select(key => found[key]).ToList();
        }

        private static IEnumerable<(string Key, JObject Value)> CandidateEntries(JToken? source)
        {
            switch (source)
            {
                case JObject byKey:
                    foreach (var property in byKey.Properties())
                        if (property.Value is JObject value)
                            yield return (property.Name, value);
                    break;
                case JArray list:
                    foreach (var item in list.OfType<JObject>())
                        if (item["key"] is JValue { Type: JTokenType.String } key)
                            yield return (key.Value<string>()!, item);
                    break;
            }
        }

        private static PrevScenario? ReadCandidate(string key, JObject value)
        {
            try
            {
                var serializer = JsonSerializer.Create(new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
                var candidate = value.ToObject<PrevScenario>(serializer);
                if (candidate == null)
                    return null;
                candidate.key = key;
                candidate.candidates = null;
                return candidate;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Mises en garde à montrer (ShownCaveats) : celles de la racine, de chaque scénario et des propositions en plus,
        /// en clair, sans doublon. Une forme inattendue est ignorée.
        /// </summary>
        public static List<string> Caveats(PrevProposalResponse response)
        {
            var codes = Codes(response.caveats)
                .Concat(response.scenarios.Concat(Candidates(response))
                    .SelectMany(scenario => scenario.simulation?.caveats ?? new List<string>()));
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

        public static string ConfirmText(PrevScenario scenario) =>
            $"{scenario.Title}, {scenario.PeriodText.ToLowerInvariant()}.\n\n"
            + "Le plan sera écrit : les budgets des périodes concernées seront remplacés par ceux du plan"
            + (scenario.inputs?["trip"] is JObject ? ", et le voyage d'achat sera créé" : string.Empty)
            + ". Une période déjà fermée n'est pas touchée.\n\nVous pourrez valider un autre plan plus tard.";

        public static string SkippedText(IReadOnlyCollection<PrevSkippedPeriod> skipped) => skipped.Count == 0
            ? string.Empty
            : $"{skipped.Count} période{(skipped.Count > 1 ? "s" : string.Empty)} déjà fermée{(skipped.Count > 1 ? "s" : string.Empty)} n'{(skipped.Count > 1 ? "ont" : "a")} pas été touchée{(skipped.Count > 1 ? "s" : string.Empty)}.";

        public static string? RefusalText(string? code) => code switch
        {
            "TRIP_OVERLAP" => "Les dates du voyage de ce scénario chevauchent un autre voyage. Changez le voyage dans la gestion web, puis recommencez.",
            "PREVIEW_CHANGED" => "Vos chiffres ont changé depuis le calcul : le scénario a été mis à jour. Vérifiez-le, puis confirmez à nouveau.",
            _ => PrevRules.RefusalText(code),
        };
    }
}
