using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// « En bref » : deux ou trois phrases du serveur qui disent où en est le plan (clé « summary » du suivi du plan et du bloc
    /// « plan » du tableau de bord de la période). Forme : { tone, sentences: [{ key, tone, text }] } ou null. Les textes sont
    /// prêts à afficher : ni réécrits, ni traduits. Lu avec tolérance : une forme inattendue donne null, sans planter l'écran.
    /// </summary>
    [JsonConverter(typeof(PrevSummaryConverter))]
    public sealed class PrevSummary
    {
        /// <summary>Ton du bloc (le pire de ses phrases, servi par le serveur) : good, watch, bad ou none.</summary>
        public string Tone { get; init; } = SummaryRules.None;

        /// <summary>Trois phrases au plus, dans l'ordre du serveur.</summary>
        public IReadOnlyList<PrevSummarySentence> Sentences { get; init; } = Array.Empty<PrevSummarySentence>();

        public bool HasSentences => Sentences.Count > 0;

        /// <summary>Fond doux du bloc selon son ton.</summary>
        public Color Background => SummaryRules.ToneBackground(Tone);
    }

    public sealed class PrevSummarySentence
    {
        /// <summary>Clé stable (sales, purchases, profit…) ; vide si le serveur n'en donne pas.</summary>
        public string Key { get; init; } = string.Empty;

        /// <summary>good, watch, bad ou none.</summary>
        public string Tone { get; init; } = SummaryRules.None;

        /// <summary>Texte du serveur, tel quel.</summary>
        public string Text { get; init; } = string.Empty;

        /// <summary>Tracé de la petite icône (neutre pour une clé inconnue).</summary>
        public string Icon => SummaryRules.Icon(Key);

        /// <summary>Couleur de l'icône : celle du ton de la phrase. Le texte garde la couleur normale.</summary>
        public Color ToneColor => SummaryRules.ToneColor(Tone);
    }

    /// <summary>Lecture tolérante de « summary » : jamais d'exception, une forme cassée donne null.</summary>
    public sealed class PrevSummaryConverter : JsonConverter<PrevSummary?>
    {
        public override bool CanWrite => false;

        public override PrevSummary? ReadJson(JsonReader reader, Type objectType, PrevSummary? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            var previous = reader.DateParseHandling;
            reader.DateParseHandling = DateParseHandling.None;
            try
            {
                return SummaryRules.Read(JToken.Load(reader));
            }
            finally
            {
                reader.DateParseHandling = previous;
            }
        }

        public override void WriteJson(JsonWriter writer, PrevSummary? value, JsonSerializer serializer) =>
            throw new NotSupportedException();
    }

    /// <summary>Règles d'« En bref » : lecture, couleurs du ton (celles des pastilles des lots C et F) et icônes par clé.</summary>
    public static class SummaryRules
    {
        public const string Title = "En bref";

        public const string Good = "good";
        public const string Watch = "watch";
        public const string Bad = "bad";
        public const string None = "none";

        public const int MaxSentences = 3;

        public static readonly IReadOnlyList<string> Tones = new[] { Good, Watch, Bad, None };

        /// <summary>Icône neutre (un point dans un cercle), pour une clé inconnue ou absente.</summary>
        public const string NeutralIcon = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 12h.01";

        private static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>
        {
            // Courbe qui monte
            ["sales"] = "M3 17l6-6 4 4 8-8M15 7h6v6",
            // Carton
            ["purchases"] = "M21 8l-9-5-9 5 9 5 9-5zM3 8v8l9 5 9-5V8M12 13v8",
            // Signe dollar
            ["profit"] = "M12 2v20M17 6H9.5a3.5 3.5 0 000 7h5a3.5 3.5 0 010 7H6",
            ["profitability"] = "M12 2v20M17 6H9.5a3.5 3.5 0 000 7h5a3.5 3.5 0 010 7H6",
            // Repère de carte
            ["trip"] = "M12 21s-7-6-7-11a7 7 0 0114 0c0 5-7 11-7 11zM12 12a2 2 0 100-4 2 2 0 000 4z",
            // Porte-voix
            ["advertising"] = "M3 10v4h4l6 5V5l-6 5H3zM16 9a4 4 0 010 6M19 6a8 8 0 010 12",
            // Ticket
            ["other"] = "M6 2h12v20l-3-2-3 2-3-2-3 2V2zM9 7h6M9 11h6M9 15h4",
            // Camion
            ["shipping"] = "M2 6h12v11H2zM14 10h4l4 4v3h-8M6 20a2 2 0 100-4 2 2 0 000 4zM18 20a2 2 0 100-4 2 2 0 000 4z",

            // Autres écrans (lot E) : quelques icônes simples ; les autres clés gardent l'icône neutre.
            ["revenue"] = "M3 17l6-6 4 4 8-8M15 7h6v6",
            ["result"] = "M12 2v20M17 6H9.5a3.5 3.5 0 000 7h5a3.5 3.5 0 010 7H6",
            ["margin"] = "M12 2v20M17 6H9.5a3.5 3.5 0 000 7h5a3.5 3.5 0 010 7H6",
            ["gain"] = "M12 2v20M17 6H9.5a3.5 3.5 0 000 7h5a3.5 3.5 0 010 7H6",
            // Portefeuille
            ["balance"] = "M3 7h18v13H3zM3 7l3-4h12l3 4M16 14h2",
            // Courbe qui descend
            ["low_point"] = "M3 7l6 6 4-4 8 8M15 17h6v-6",
            // Horloge
            ["hours"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 7v5l3 3",
            ["late"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 7v5l3 3",
            // Pourcentage
            ["tax"] = "M19 5L5 19M7 9a2 2 0 100-4 2 2 0 000 4zM17 19a2 2 0 100-4 2 2 0 000 4z",
            // Calendrier
            ["due"] = "M4 5h16v16H4zM4 10h16M8 3v4M16 3v4",
        };

        /// <summary>
        /// « summary » lu tel quel : un objet avec un tableau « sentences », sinon null. Une phrase sans texte (ou qui n'est pas un
        /// objet) est écartée, un ton inconnu devient none, trois phrases au plus. Le ton du bloc est celui du serveur ; s'il manque
        /// ou est inconnu, le pire des phrases.
        /// </summary>
        public static PrevSummary? Read(JToken? token)
        {
            if (token is not JObject value || value["sentences"] is not JArray items)
                return null;

            var sentences = items
                .OfType<JObject>()
                .Select(item => (Key: Text(item["key"]), Tone: Text(item["tone"]), Text: Text(item["text"])))
                .Where(item => !string.IsNullOrWhiteSpace(item.Text))
                .Take(MaxSentences)
                .Select(item => new PrevSummarySentence
                {
                    Key = item.Key?.Trim() ?? string.Empty,
                    Tone = Normalize(item.Tone),
                    Text = item.Text!,
                })
                .ToList();

            var tone = Text(value["tone"]);
            return new PrevSummary
            {
                Tone = Tones.Contains(tone ?? string.Empty) ? tone! : Worst(sentences.Select(sentence => sentence.Tone)),
                Sentences = sentences,
            };
        }

        /// <summary>Le bloc ne s'affiche que s'il a au moins une phrase.</summary>
        public static bool IsShown(PrevSummary? summary) => summary?.HasSentences == true;

        public static string Normalize(string? tone) => Tones.Contains(tone ?? string.Empty) ? tone! : None;

        /// <summary>Pire ton : bad, puis watch, puis good ; none quand il n'y a rien.</summary>
        public static string Worst(IEnumerable<string> tones)
        {
            var list = tones.Select(Normalize).ToList();
            return list.Contains(Bad) ? Bad
                : list.Contains(Watch) ? Watch
                : list.Contains(Good) ? Good
                : None;
        }

        /// <summary>Couleur d'un ton (icône d'une phrase) : vert, orange, rouge des pastilles du plan ; gris pour none.</summary>
        public static Color ToneColor(string? tone) => Normalize(tone) switch
        {
            Good => PrevRules.ColorOf("green"),
            Watch => PrevRules.ColorOf("orange"),
            Bad => PrevRules.ColorOf("red"),
            _ => PrevRules.ColorOf(null),
        };

        /// <summary>Fond doux du bloc : les teintes claires déjà utilisées par l'appli (vert, ambre, rouge) ; gris clair pour none.</summary>
        public static Color ToneBackground(string? tone) => Normalize(tone) switch
        {
            Good => Color.FromArgb("#DCFCE7"),
            Watch => Color.FromArgb("#FEF3C7"),
            Bad => Color.FromArgb("#FEE2E2"),
            _ => Color.FromArgb("#F1F5F9"),
        };

        /// <summary>Tracé de l'icône d'une clé ; icône neutre pour une clé inconnue.</summary>
        public static string Icon(string? key) =>
            key != null && Icons.TryGetValue(key.Trim().ToLowerInvariant(), out var path) ? path : NeutralIcon;

        public static bool IsKnownKey(string? key) => key != null && Icons.ContainsKey(key.Trim().ToLowerInvariant());

        private static string? Text(JToken? token) => token is JValue { Type: JTokenType.String } value ? value.Value<string>() : null;
    }
}
