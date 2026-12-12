using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>Un point vérifié de la caisse : { code, level, message, count }.</summary>
    public sealed class PosHealthCheck
    {
        public string Code { get; init; } = string.Empty;
        public string? Level { get; init; }
        public string? Message { get; init; }
        public int? Count { get; init; }

        /// <summary>Le message du serveur, sinon le code.</summary>
        public string Text => !string.IsNullOrWhiteSpace(Message) ? Message! : Code;

        public string LevelText => PosHealth.LevelLabel(Level);

        public Color LevelColor => PosHealth.LevelColorFor(Level);

        public string CountText => Count is int count ? $"Nombre : {count}" : string.Empty;

        public bool HasCount => CountText.Length > 0;

        public static PosHealthCheck Read(JObject item) => new()
        {
            Code = InvoiceExtraction.Text(item["code"]) ?? string.Empty,
            Level = InvoiceExtraction.Text(item["level"]),
            Message = InvoiceExtraction.Text(item["message"]),
            Count = InvoiceExtraction.Int(item["count"]),
        };
    }

    /// <summary>Dernier rapprochement de la caisse : { lastRunAt, lastOutcome, minutesAgo, stale, staleAfterMinutes }, chaque champ facultatif.</summary>
    public sealed class PosReconcile
    {
        public DateTime? LastRunAt { get; init; }
        public string? LastOutcome { get; init; }
        public int? MinutesAgo { get; init; }
        public bool Stale { get; init; }
        public int? StaleAfterMinutes { get; init; }

        /// <summary>« il y a 12 min », « il y a 2 h 05 » ; sans minutesAgo, la date du dernier ; jamais fait : « aucun pour l'instant ».</summary>
        public string WhenText
        {
            get
            {
                if (MinutesAgo is int minutes && minutes >= 0)
                    return minutes switch
                    {
                        0 => "à l'instant",
                        < 60 => $"il y a {minutes} min",
                        _ => $"il y a {minutes / 60} h {minutes % 60:00}",
                    };
                return LastRunAt is { } date ? $"le {TileScreenDates.DateTimeText(date)}" : "aucun pour l'instant";
            }
        }

        public string StaleText => Stale
            ? StaleAfterMinutes is int after and > 0 ? $"En retard (attendu au moins toutes les {after} min)" : "En retard"
            : string.Empty;

        public bool HasStaleText => StaleText.Length > 0;

        public string OutcomeText => LastOutcome switch
        {
            null or "" => string.Empty,
            "ok" or "success" or "succeeded" => "Résultat : réussi",
            "error" or "failed" or "failure" => "Résultat : en échec",
            "partial" => "Résultat : partiel",
            var other => $"Résultat : {other}",
        };

        public bool HasOutcomeText => OutcomeText.Length > 0;

        public static PosReconcile? Read(JToken? token) => token is JObject item
            ? new PosReconcile
            {
                LastRunAt = TileScreenDates.Parse(item["lastRunAt"]),
                LastOutcome = InvoiceExtraction.Text(item["lastOutcome"]),
                MinutesAgo = InvoiceExtraction.Int(item["minutesAgo"]),
                Stale = TileScreenDates.Bool(item["stale"]) == true,
                StaleAfterMinutes = InvoiceExtraction.Int(item["staleAfterMinutes"]),
            }
            : null;
    }

    /// <summary>
    /// Santé de la caisse (GET /api/pos/health) : { status ok|info|warning|critical, checkedAt, usesTerminal, reconcile{…}, checks[…] }.
    /// Tout sauf status et checks peut manquer (version réduite servie au directeur) : la lecture est tolérante.
    /// </summary>
    public sealed class PosHealth
    {
        public string Status { get; init; } = string.Empty;
        public DateTime? CheckedAt { get; init; }
        public bool? UsesTerminal { get; init; }
        public PosReconcile? Reconcile { get; init; }
        public List<PosHealthCheck> Checks { get; init; } = new();

        public string StatusText => LevelLabel(Status);

        public Color StatusColor => LevelColorFor(Status);

        public string CheckedText => CheckedAt is { } date ? $"Vérifiée le {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasCheckedText => CheckedText.Length > 0;

        public static string LevelLabel(string? level) => level switch
        {
            "ok" => "OK",
            "info" => "Information",
            "warning" => "Attention",
            "critical" => "Critique",
            null or "" => "Inconnu",
            var other => other,
        };

        public static Color LevelColorFor(string? level) => level switch
        {
            "ok" => Color.FromArgb("#15803D"),
            "info" => Color.FromArgb("#1D4ED8"),
            "warning" => Color.FromArgb("#B45309"),
            "critical" => Color.FromArgb("#B91C1C"),
            _ => Color.FromArgb("#6B7280"),
        };

        public static PosHealth Read(JToken? json)
        {
            if (json is not JObject root)
                return new PosHealth();

            return new PosHealth
            {
                Status = InvoiceExtraction.Text(root["status"]) ?? string.Empty,
                CheckedAt = TileScreenDates.Parse(root["checkedAt"]),
                UsesTerminal = TileScreenDates.Bool(root["usesTerminal"]),
                Reconcile = PosReconcile.Read(root["reconcile"]),
                Checks = (root["checks"] as JArray)?.OfType<JObject>().Select(PosHealthCheck.Read)
                    .Where(check => check.Code.Length > 0 || !string.IsNullOrWhiteSpace(check.Message)).ToList()
                    ?? new List<PosHealthCheck>(),
            };
        }
    }

    /// <summary>Refus de GET /api/pos/health.</summary>
    public static class PosHealthErrors
    {
        public const string ManagerOnlyText = "Réservé au gérant.";
    }
}
