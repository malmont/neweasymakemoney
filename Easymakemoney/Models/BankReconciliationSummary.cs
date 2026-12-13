using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Utilities;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Compteurs du rapprochement des relevés bancaires (GET gestion/tresorerie/releves/rapprochement).
    /// Le rapprochement lui-même se fait dans la gestion web ; le mobile n'affiche que les compteurs.
    /// À ne pas confondre avec <see cref="Reconciliation"/> : rapprochement d'un solde saisi à la main.
    /// </summary>
    public class BankReconciliationSummary
    {
        public const string TooManyLinesCaveat = "TOO_MANY_LINES";
        public const string EmptyText = "Aucun relevé importé pour l'instant. Importez vos relevés depuis la gestion web.";
        public const string TooManyLinesText = "Trop d'opérations pour tout compter ici : voyez le détail dans la gestion web.";
        public const string FooterText = "Le rapprochement se fait dans la gestion web.";

        public string? currency { get; set; }
        public BankStatementsInfo statements { get; set; } = new();
        public BankLinesInfo lines { get; set; } = new();
        public BankToProcessInfo toProcess { get; set; } = new();

        /// <summary>Nombre de propositions sûres ; null quand il y a trop de lignes pour compter (TOO_MANY_LINES).</summary>
        public int? safeProposals { get; set; }

        public List<string> caveats { get; set; } = new();

        /// <summary>403 (directeur, agence : MODE_FORBIDDEN) : la carte est cachée, sans message d'erreur.</summary>
        public static bool HidesCard(Exception exception) =>
            exception is ApiException { StatusCode: HttpStatusCode.Forbidden };

        public bool HasStatements => statements.count > 0;
        public bool HasNoStatements => !HasStatements;
        public bool HasTooManyLines => caveats.Contains(TooManyLinesCaveat);

        /// <summary>none (aucun relevé), ok (rien à traiter), warning (à traiter), late (à traiter depuis plus de 30 jours).</summary>
        public string Level => !HasStatements ? "none"
            : toProcess.over30Days > 0 ? "late"
            : toProcess.count > 0 ? "warning"
            : "ok";

        public string StatusText => Level switch
        {
            "late" => "Opérations en retard",
            "warning" => "Opérations à traiter",
            "ok" => "À jour",
            _ => "Aucun relevé",
        };

        /// <summary>Couleur de la pastille (mêmes teintes que l'état de la trésorerie).</summary>
        public string DotColor => Level switch
        {
            "late" => "#B91C1C",
            "warning" => "#B45309",
            "ok" => "#047857",
            _ => "#64748B",
        };

        public Microsoft.Maui.Graphics.Color StatusColor => Microsoft.Maui.Graphics.Color.FromArgb(DotColor);

        public string PeriodText
        {
            get
            {
                if (!HasStatements)
                    return string.Empty;
                var count = Plural(statements.count, "relevé", "relevés");
                if (statements.firstPeriodStart != null && statements.lastPeriodEnd != null)
                    return $"Relevés du {TreasuryDates.Short(statements.firstPeriodStart)} au {TreasuryDates.Short(statements.lastPeriodEnd)} ({count})";
                if (statements.lastPeriodEnd != null)
                    return $"Dernier relevé : jusqu'au {TreasuryDates.Short(statements.lastPeriodEnd)} ({count})";
                return count;
            }
        }

        public string ToProcessText => toProcess.count switch
        {
            0 => "À traiter : aucune opération",
            1 => "À traiter : 1 opération",
            var n => $"À traiter : {n} opérations",
        };

        public bool HasToProcessMoves => toProcess.count > 0;

        /// <summary>Entrées et sorties à traiter ; les sorties arrivent en valeur absolue.</summary>
        public string ToProcessMovesText => $"Entrées +{Money(toProcess.inCents)} · sorties −{Money(Math.Abs(toProcess.outCents))}";

        public bool HasOverdue => toProcess.over30Days > 0;

        public string OverdueText
        {
            get
            {
                if (!HasOverdue)
                    return string.Empty;
                var text = $"dont {toProcess.over30Days} depuis plus de 30 jours";
                return toProcess.oldestDate != null ? $"{text} (la plus ancienne du {TreasuryDates.Short(toProcess.oldestDate)})" : text;
            }
        }

        /// <summary>
        /// Compteurs affichés : « Rapprochées » toujours (sauf s'il est inconnu), les autres seulement au-dessus de zéro.
        /// Un compteur null (trop de lignes) est masqué au lieu d'afficher 0.
        /// </summary>
        public List<BankCounter> Counters
        {
            get
            {
                var counters = new List<BankCounter>();
                if (!HasStatements)
                    return counters;
                if (lines.matched is { } matched)
                    counters.Add(new BankCounter("Rapprochées", matched));
                AddIfPositive(counters, "Sans pièce", lines.noDocument);
                AddIfPositive(counters, "Propositions à vérifier", lines.suggested);
                AddIfPositive(counters, "Inconnues", lines.unknown);
                AddIfPositive(counters, "Pièce disparue", lines.targetGone);
                AddIfPositive(counters, "Virements Stripe à part", lines.stripePayouts);
                return counters;
            }
        }

        public bool HasSafeProposals => safeProposals > 0;

        public string SafeProposalsText => safeProposals switch
        {
            null or <= 0 => string.Empty,
            1 => "1 proposition sûre peut être confirmée en un geste dans la gestion web.",
            var n => $"{n} propositions sûres peuvent être confirmées en un geste dans la gestion web.",
        };

        private static void AddIfPositive(List<BankCounter> counters, string label, int? value)
        {
            if (value is > 0)
                counters.Add(new BankCounter(label, value.Value));
        }

        private static string Plural(int count, string one, string many) => $"{count} {(count > 1 ? many : one)}";

        private string Money(long cents) => SiteCurrency.FormatCents(cents, null, currency);
    }

    public class BankStatementsInfo
    {
        public int count { get; set; }
        public string? firstPeriodStart { get; set; }
        public string? lastPeriodEnd { get; set; }

        /// <summary>ISO 8601 avec décalage : lu comme une date, pour ne pas dépendre de la conversion des chaînes de Newtonsoft.</summary>
        public DateTimeOffset? lastConfirmedAt { get; set; }
    }

    /// <summary>Lignes des relevés ; matched, suggested, unknown et targetGone valent null au-delà de 5 000 lignes.</summary>
    public class BankLinesInfo
    {
        public int? matched { get; set; }
        public int noDocument { get; set; }
        public int? suggested { get; set; }
        public int? unknown { get; set; }
        public int? targetGone { get; set; }
        public int stripePayouts { get; set; }
    }

    /// <summary>Opérations à traiter (suggested + unknown + targetGone) ; montants en centimes, toujours positifs.</summary>
    public class BankToProcessInfo
    {
        public int count { get; set; }
        public long inCents { get; set; }
        public long outCents { get; set; }
        public int over30Days { get; set; }
        public string? oldestDate { get; set; }
    }

    public sealed class BankCounter
    {
        public BankCounter(string label, int value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public int Value { get; }
        public string ValueText => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
