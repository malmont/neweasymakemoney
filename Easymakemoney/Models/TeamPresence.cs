using System.Globalization;

namespace Easymakemoney.Models
{
    /// <summary>
    /// « Qui est là » (route GET site/equipe/presents, lot backend EQ-6d, docs/equipe.md § 16.1) : les personnes pointées en ce moment.
    /// Lecture seule ; jamais de coordonnées, de taux, de brut, de motif ni de code de pointage sur le téléphone. Le directeur ne voit
    /// que les prénoms (memberId absent).
    /// </summary>
    public class TeamPresents
    {
        /// <summary>Heure du serveur (UTC, ATOM).</summary>
        public string? at { get; set; }

        public List<TeamPresent> presents { get; set; } = new();
    }

    public class TeamPresent
    {
        public int? memberId { get; set; }
        public string? firstName { get; set; }

        /// <summary>Dernière arrivée, à l'heure du magasin (ATOM), ou null.</summary>
        public string? since { get; set; }

        public bool onBreak { get; set; }

        public string Name => string.IsNullOrWhiteSpace(firstName) ? "Sans prénom" : firstName.Trim();

        public string StateText => onBreak ? "En pause" : "Présent";

        /// <summary>L'heure telle que le serveur l'écrit (heure du magasin), sans conversion vers le fuseau du téléphone.</summary>
        public string SinceText => DateTimeOffset.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.None, out var arrival)
            ? $"Arrivé à {arrival.ToString("HH:mm", CultureInfo.InvariantCulture)}"
            : string.Empty;

        public bool HasSince => SinceText.Length > 0;
    }
}
