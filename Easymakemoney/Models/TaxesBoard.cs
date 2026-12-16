using System.Globalization;
using Easymakemoney.Utilities;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Impôts et taxes (lot FIS-5b mobile, en lecture seule) : GET gestion/taux/impots-et-taxes?locale=fr, la même route que l'écran
    /// web (src/components/Gestion/model/impotsModel.js). { notice, exercise, currency, items[3], corporateTax, salesTaxes, caveats } :
    /// trois estimations de l'exercice en cours, JAMAIS de total (bases et échéances différentes). Montants en cents (devise du site).
    /// Gérant seul : 403 MODE_FORBIDDEN au directeur d'un groupe entré et à l'agence, sans aucun chiffre.
    /// Des estimations, jamais un avis fiscal : messages, mentions et réserves rédigés par le serveur, affichés tels quels.
    /// </summary>
    public class TaxesBoard
    {
        public string? notice { get; set; }
        public TaxExercise? exercise { get; set; }
        public string? currency { get; set; }
        public List<TaxBoardItem>? items { get; set; }

        /// <summary>L'estimation de l'impôt sur les bénéfices (même forme que GET gestion/taux/impot-benefices).</summary>
        public CorporateTaxEstimate? corporateTax { get; set; }

        public List<TaxCaveat>? caveats { get; set; }

        /// <summary>« En bref » (clé « summary »), lu en option : null quand le serveur ne le sert pas, en mode « Toutes les boutiques » ou sous une forme inattendue.</summary>
        public PrevSummary? summary { get; set; }

        /// <summary>Les cartes connues, dans l'ordre du serveur ; un genre inconnu est ignoré.</summary>
        public List<TaxBoardItem> Rows =>
            (items ?? new()).Where(i => i != null && TaxTexts.Kinds.Contains(i.kind)).ToList();

        /// <summary>« Exercice en cours · 2026 ».</summary>
        public string TableTitle =>
            string.IsNullOrWhiteSpace(exercise?.label) ? TaxTexts.BoardTitle : $"{TaxTexts.BoardTitle} · {exercise!.label!.Trim()}";

        /// <summary>Réserves du tableau, sans celles déjà dites sous l'impôt sur les bénéfices.</summary>
        public List<string> CaveatTexts
        {
            get
            {
                var shown = new HashSet<string>(corporateTax?.NoteTexts ?? new List<string>());
                return TaxTexts.CaveatTexts(caveats).Where(shown.Add).ToList();
            }
        }

        public bool HasCaveats => CaveatTexts.Count > 0;

        /// <summary>
        /// Prépare les cartes pour l'affichage : devise du site et message du serveur pour l'impôt non estimé. Sans bloc corporateTax,
        /// l'impôt est relu de sa carte (montants et échéance), sans rien inventer.
        /// </summary>
        public TaxesBoard Prepare()
        {
            foreach (var item in Rows)
            {
                item.Currency = currency;
                if (item.kind == TaxTexts.CorporateTax && corporateTax is { available: false } notEstimated)
                    item.ServerMessage = notEstimated.message;
            }

            if (corporateTax != null && string.IsNullOrWhiteSpace(corporateTax.currency))
                corporateTax.currency = currency;
            return this;
        }
    }

    /// <summary>Exercice : le contrat annonce finished ; le serveur sert status (finished | in_progress). Les deux sont lus.</summary>
    public class TaxExercise
    {
        public string? which { get; set; }
        public int? startYear { get; set; }
        public string? label { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public string? status { get; set; }
        public bool? finished { get; set; }
        public string? rateDate { get; set; }

        public bool IsFinished => finished == true || status == "finished";
    }

    /// <summary>Réserve du serveur : { code, text }, le texte affiché tel quel.</summary>
    public class TaxCaveat
    {
        public string? code { get; set; }
        public string? text { get; set; }
    }

    /// <summary>
    /// Une carte du tableau : corporate_tax (impôt sur les bénéfices), payroll_employer (charges patronales, une estimation, pas une
    /// paie) ou sales_tax (taxes à reverser). Non disponible : sa raison, jamais un zéro.
    /// </summary>
    public class TaxBoardItem
    {
        public string? kind { get; set; }
        public bool available { get; set; }
        public string? reason { get; set; }
        public long? toDateCents { get; set; }
        public long? projectedCents { get; set; }

        /// <summary>Impôt : échéance du solde (null : inconnue, aucune date n'est montrée).</summary>
        public string? dueOn { get; set; }

        // Taxes à reverser
        public string? from { get; set; }
        public string? to { get; set; }
        public bool overstated { get; set; }
        public string? nextDueOn { get; set; }

        /// <summary>Devise du site (posée par <see cref="TaxesBoard.Prepare"/>).</summary>
        [JsonIgnore]
        public string? Currency { get; set; }

        /// <summary>Message du serveur quand l'impôt n'est pas estimé (posé par <see cref="TaxesBoard.Prepare"/>).</summary>
        [JsonIgnore]
        public string? ServerMessage { get; set; }

        private bool IsSalesTax => kind == TaxTexts.SalesTax;

        public string Title => TaxTexts.KindLabel(kind);

        /// <summary>Le montant mis en avant : la projection de fin d'exercice, sinon « à ce jour » ; taxes : le collecté.</summary>
        public string AmountText
        {
            get
            {
                if (!available)
                    return string.Empty;
                if (IsSalesTax)
                    return TaxTexts.Money(toDateCents ?? 0, Currency);
                var main = projectedCents ?? toDateCents;
                return main is { } cents ? TaxTexts.Money(cents, Currency) : string.Empty;
            }
        }

        public bool HasAmount => AmountText.Length > 0;

        /// <summary>Au-dessus du montant : « Fin d'exercice (projection) », ou la période des taxes.</summary>
        public string CaptionText
        {
            get
            {
                if (!available)
                    return string.Empty;
                if (IsSalesTax)
                    return TaxTexts.Day(from) is { } start && TaxTexts.Day(to) is { } end ? $"{start} → {end}" : string.Empty;
                return projectedCents != null ? TaxTexts.Projected : string.Empty;
            }
        }

        public bool HasCaption => CaptionText.Length > 0;

        /// <summary>Sous le montant : « À ce jour : … » quand la projection est en avant.</summary>
        public string ToDateText =>
            available && !IsSalesTax && projectedCents != null && toDateCents is { } cents
                ? $"{TaxTexts.ToDate} {TaxTexts.Money(cents, Currency)}"
                : string.Empty;

        public bool HasToDate => ToDateText.Length > 0;

        /// <summary>Échéance : celle de l'impôt (rien si elle est inconnue), ou la prochaine déclaration des taxes.</summary>
        public string DueText
        {
            get
            {
                if (!available)
                    return string.Empty;
                if (kind == TaxTexts.CorporateTax)
                    return TaxTexts.Day(dueOn) is { } due ? $"{TaxTexts.BoardDue} {due}" : string.Empty;
                if (IsSalesTax)
                    return TaxTexts.Day(nextDueOn) is { } next ? $"{TaxTexts.NextDue} {next}" : $"{TaxTexts.NoFrequency} {TaxTexts.SetFrequencyOnWeb}";
                return string.Empty;
            }
        }

        public bool HasDue => DueText.Length > 0;

        /// <summary>Note de la carte : « Une estimation, pas une paie. », ou les taxes collectées sans déduire celles des achats.</summary>
        public string NoteText =>
            kind == TaxTexts.PayrollEmployer ? TaxTexts.NotPayroll
            : available && IsSalesTax && overstated ? TaxTexts.Overstated
            : string.Empty;

        public bool HasNote => NoteText.Length > 0;

        /// <summary>
        /// Carte non disponible : le message du serveur pour l'impôt, sinon le texte du code (repli : le code brut) ; « Non estimé. »
        /// sans code. Profil fiscal à confirmer : où le faire.
        /// </summary>
        public string ReasonText
        {
            get
            {
                if (available)
                    return string.Empty;
                string? text = null;
                if (kind == TaxTexts.CorporateTax)
                    text = !string.IsNullOrWhiteSpace(ServerMessage) ? ServerMessage!.Trim() : TaxTexts.ReasonOrCode(reason);
                else if (kind == TaxTexts.PayrollEmployer)
                    text = TaxTexts.PayrollReasonOrCode(reason);
                text = string.IsNullOrWhiteSpace(text) ? TaxTexts.Unavailable : text;
                return reason == TaxTexts.ProfileRequired ? TaxTexts.Then(text, TaxTexts.ProfileOnWeb) : text;
            }
        }

        public bool HasReason => ReasonText.Length > 0;
    }

    /// <summary>
    /// Impôt sur les bénéfices de l'exercice. Estimé (available vrai) : la projection de fin d'exercice (null pour un exercice terminé)
    /// et « à ce jour », le taux réduit tel que le serveur l'a appliqué (seulement si le gérant a coché la case du profil fiscal), l'échéance
    /// approchée du solde (null : inconnue). Non estimé (200, available faux) : raison et message du serveur, aucun chiffre ; les formes
    /// personnelles (entreprise individuelle, EURL, LLC…) répondent NOT_ESTIMATED_PERSONAL_TAX.
    /// </summary>
    public class CorporateTaxEstimate
    {
        public string? notice { get; set; }
        public TaxExercise? exercise { get; set; }
        public string? currency { get; set; }
        public string? legalForm { get; set; }
        public string? country { get; set; }
        public string? region { get; set; }
        public bool available { get; set; }

        // Non estimé
        public string? reason { get; set; }
        public string? message { get; set; }
        public string? missing { get; set; }
        public string? date { get; set; }
        public string? payrollReason { get; set; }

        // Estimé
        public CorporateReducedRate? reducedRate { get; set; }
        public CorporateTaxRange? toDate { get; set; }
        public CorporateTaxRange? projected { get; set; }
        public string? projectionMethod { get; set; }
        public CorporateTaxDue? due { get; set; }
        public List<CorporateNotComputed>? notComputed { get; set; }
        public bool stale { get; set; }
        public List<string>? mentions { get; set; }
        public List<TaxCaveat>? caveats { get; set; }

        /// <summary>« Impôt sur les bénéfices · 2026 ».</summary>
        public string Title =>
            string.IsNullOrWhiteSpace(exercise?.label) ? TaxTexts.CorporateTitle : $"{TaxTexts.CorporateTitle} · {exercise!.label!.Trim()}";

        public bool IsEstimated => available;

        public bool IsNotEstimated => !available;

        /// <summary>La plage mise en avant : la projection (exercice en cours), sinon « à ce jour ».</summary>
        private CorporateTaxRange? MainRange => projected ?? toDate;

        public string MainCaption => !available ? string.Empty : projected != null ? TaxTexts.Projected : toDate != null ? TaxTexts.ToDateTitle : string.Empty;

        public string MainAmountText => available && MainRange is { } range ? TaxTexts.Money(range.taxCents, currency) : string.Empty;

        public bool HasMainAmount => MainAmountText.Length > 0;

        public string MainPeriodText => available && MainRange is { } range ? range.PeriodText : string.Empty;

        public bool HasMainPeriod => MainPeriodText.Length > 0;

        /// <summary>« Perte estimée : pas d'impôt sur les bénéfices. »</summary>
        public string LossText => available && MainRange is { loss: true } ? TaxTexts.Loss : string.Empty;

        public bool HasLoss => LossText.Length > 0;

        /// <summary>Sous la projection : « À ce jour : … ».</summary>
        public string ToDateText =>
            available && projected != null && toDate != null ? $"{TaxTexts.ToDate} {TaxTexts.Money(toDate.taxCents, currency)}" : string.Empty;

        public bool HasToDate => ToDateText.Length > 0;

        /// <summary>
        /// « Taux réduit : appliqué… », « …non appliqué : à cocher… » ou « aucun taux réduit pour ce lieu. », d'après le serveur seul
        /// (applied vrai seulement quand la case est cochée).
        /// </summary>
        public string ReducedRateText
        {
            get
            {
                if (!available)
                    return string.Empty;
                var r = reducedRate ?? new CorporateReducedRate();
                var state = r.applied ? TaxTexts.ReducedApplied : r.exists ? TaxTexts.ReducedNotConfirmed : TaxTexts.ReducedNone;
                return $"{TaxTexts.ReducedTitle} {state}";
            }
        }

        /// <summary>Taux réduit possible mais pas confirmé : la case se coche dans le profil fiscal (gestion web).</summary>
        public bool ReducedRateToConfirm => available && reducedRate is { exists: true, confirmed: false };

        public string ReducedRateHint => ReducedRateToConfirm ? TaxTexts.ReducedOnWeb : string.Empty;

        /// <summary>
        /// « Solde à payer vers le 15 avril 2027 · le 15 du 4e mois après la fin de l'exercice » ; échéance inconnue (due null ou
        /// date illisible) : « Échéance du solde inconnue pour ce pays. », sans date inventée.
        /// </summary>
        public string DueText
        {
            get
            {
                if (!available)
                    return string.Empty;
                if (TaxTexts.Day(due?.date) is not { } day)
                    return TaxTexts.DueUnknown;
                var text = $"{TaxTexts.DueLabel} {TaxTexts.DueAbout}{day}";
                return string.IsNullOrWhiteSpace(due!.rule) ? text : $"{text} · {TaxTexts.DueRule(due.rule)}";
            }
        }

        /// <summary>Faux quand l'échéance est inconnue.</summary>
        public bool HasDueDate => available && TaxTexts.Day(due?.date) != null;

        public string InstallmentsText => available && HasDueDate ? TaxTexts.Installments : string.Empty;

        public bool HasInstallments => InstallmentsText.Length > 0;

        public string StaleText => available && stale ? TaxTexts.Stale : string.Empty;

        public bool HasStale => StaleText.Length > 0;

        /// <summary>Taux non calculés : « Nom · cas particulier ».</summary>
        public List<string> NotComputedTexts =>
            !available
                ? new List<string>()
                : (notComputed ?? new()).Where(n => n != null)
                    .Select(n => $"{TaxTexts.FirstText(n.label, n.code) ?? "—"} · {TaxTexts.NotComputedReason(n.reason)}")
                    .ToList();

        public bool HasNotComputed => NotComputedTexts.Count > 0;

        /// <summary>Non estimé : le message du serveur, sinon le texte de la raison (repli : le code brut), jamais un zéro.</summary>
        public string NotEstimatedText
        {
            get
            {
                if (available)
                    return string.Empty;
                var text = TaxTexts.FirstText(message) ?? TaxTexts.ReasonOrCode(reason);
                text = string.IsNullOrWhiteSpace(text) ? TaxTexts.Unavailable : text;
                return reason == TaxTexts.ProfileRequired ? TaxTexts.Then(text, TaxTexts.ProfileOnWeb) : text;
            }
        }

        /// <summary>Précision : le taux manquant (pays ou région), ou la raison des charges patronales.</summary>
        public string NotEstimatedDetail
        {
            get
            {
                if (available)
                    return string.Empty;
                if (reason == "FISCAL_RATES_UNAVAILABLE")
                    return missing switch { "country" => TaxTexts.MissingCountry, "region" => TaxTexts.MissingRegion, _ => string.Empty };
                if (reason == "PAYROLL_CHARGES_UNAVAILABLE" && !string.IsNullOrWhiteSpace(payrollReason))
                    return TaxTexts.PayrollReasonOrCode(payrollReason) ?? string.Empty;
                return string.Empty;
            }
        }

        public bool HasNotEstimatedDetail => NotEstimatedDetail.Length > 0;

        /// <summary>Réserves et mentions du serveur, telles quelles (estimation seulement).</summary>
        public List<string> NoteTexts =>
            !available
                ? new List<string>()
                : TaxTexts.CaveatTexts(caveats).Concat((mentions ?? new()).Select(m => m?.Trim()).Where(m => !string.IsNullOrEmpty(m)).Select(m => m!))
                    .Distinct().ToList();

        public bool HasNotes => NoteTexts.Count > 0;
    }

    public class CorporateReducedRate
    {
        public bool exists { get; set; }
        public bool confirmed { get; set; }
        public bool applied { get; set; }
    }

    /// <summary>Une plage : à ce jour, ou la fin d'exercice projetée. Le détail de la base et des taux reste dans la gestion web.</summary>
    public class CorporateTaxRange
    {
        public string? from { get; set; }
        public string? to { get; set; }
        public bool loss { get; set; }
        public long taxCents { get; set; }

        public string PeriodText => TaxTexts.Day(from) is { } start && TaxTexts.Day(to) is { } end ? $"{start} → {end}" : string.Empty;
    }

    /// <summary>Échéance approchée du solde : { date, rule, source } ; absente quand elle est inconnue pour le pays.</summary>
    public class CorporateTaxDue
    {
        public string? date { get; set; }
        public string? rule { get; set; }
        public string? source { get; set; }
    }

    public class CorporateNotComputed
    {
        public string? code { get; set; }
        public string? label { get; set; }
        public string? reason { get; set; }
    }

    /// <summary>Textes français de l'écran, recopiés de la gestion web (public/locales/fr/gestion.json, clés impots.*).</summary>
    public static class TaxTexts
    {
        public const string CorporateTax = "corporate_tax";
        public const string PayrollEmployer = "payroll_employer";
        public const string SalesTax = "sales_tax";
        public static readonly IReadOnlyList<string?> Kinds = new[] { CorporateTax, PayrollEmployer, SalesTax };

        public const string ProfileRequired = "FISCAL_PROFILE_REQUIRED";

        public const string Title = "Impôts et taxes";
        public const string Intro = "Trois estimations de l'exercice en cours, côte à côte. Elles ne s'additionnent pas : leurs bases et leurs échéances diffèrent.";
        public const string ManagerOnly = "Cet écran est réservé au gérant du site : aucun chiffre n'est montré ici.";
        public const string Estimate = "Estimation";
        public const string Stale = "Taux à revérifier";
        public const string Loss = "Perte estimée : pas d'impôt sur les bénéfices.";
        public const string CorporateTitle = "Impôt sur les bénéfices";
        public const string CorporateIntro = "Une estimation à partir du résultat de gestion, jamais un avis fiscal ni une déclaration. Votre comptable a le dernier mot.";

        public const string BoardTitle = "Exercice en cours";
        public const string Projected = "Fin d'exercice (projection)";
        public const string ToDateTitle = "À ce jour";
        public const string ToDate = "À ce jour :";
        public const string BoardDue = "Solde à payer vers le";
        public const string NotPayroll = "Une estimation, pas une paie.";
        public const string Overstated = "Taxes collectées, sans déduire celles payées sur vos achats : le montant à reverser est sans doute plus bas.";
        public const string NextDue = "Prochaine déclaration vers le";
        public const string NoFrequency = "Fréquence de déclaration non réglée.";
        public const string Unavailable = "Non estimé.";

        public const string ReducedTitle = "Taux réduit :";
        public const string ReducedApplied = "appliqué, votre comptable l'a confirmé.";
        public const string ReducedNotConfirmed = "non appliqué : à cocher si votre comptable le confirme.";
        public const string ReducedNone = "aucun taux réduit pour ce lieu.";

        public const string DueLabel = "Solde à payer";
        public const string DueAbout = "vers le ";
        public const string DueUnknown = "Échéance du solde inconnue pour ce pays.";
        public const string Installments = "Le calendrier des acomptes viendra plus tard.";

        public const string MissingCountry = "Aucun taux pour le pays.";
        public const string MissingRegion = "Aucun taux pour la région.";

        // Le web met ici un lien vers son écran des taux ; le téléphone n'a pas cet écran : il dit où le faire.
        public const string ProfileOnWeb = "Cela se fait dans la gestion web, écran « Taux d'impôts et de charges ».";
        public const string ReducedOnWeb = "La case se coche dans le profil fiscal, écran « Taux d'impôts et de charges » de la gestion web.";
        public const string SetFrequencyOnWeb = "Elle se règle dans la gestion web, écran « Taux d'impôts et de charges ».";

        public const string OfflineText = "Hors connexion : les impôts et taxes ne sont pas disponibles.";

        public static string KindLabel(string? kind) => kind switch
        {
            CorporateTax => "Impôt sur les bénéfices",
            PayrollEmployer => "Charges patronales",
            SalesTax => "Taxes à reverser",
            _ => kind ?? string.Empty,
        };

        private static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
        {
            ["NOT_ESTIMATED_PERSONAL_TAX"] = "Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement.",
            ["SAME_COMPANY_GROUP"] = "Non estimé : l'impôt d'une même entreprise se calculera une fois, au siège.",
            ["FISCAL_RATES_UNAVAILABLE"] = "Non estimé : aucun taux d'impôt sur les bénéfices pour le pays ou la région.",
            ["PAYROLL_CHARGES_UNAVAILABLE"] = "Non estimé : les charges patronales ne peuvent pas être estimées.",
            [ProfileRequired] = "Confirmez d'abord le profil fiscal du site (pays, région, forme juridique) dans l'écran « Taux d'impôts et de charges ».",
        };

        private static readonly IReadOnlyDictionary<string, string> PayrollReasons = new Dictionary<string, string>
        {
            [ProfileRequired] = "Confirmez d'abord le profil fiscal du site dans l'écran « Taux d'impôts et de charges ».",
            ["FISCAL_RATES_UNAVAILABLE"] = "Aucun taux de charges pour le pays ou la région de l'entreprise.",
            ["CURRENCY_MISMATCH"] = "Les taux de charges sont dans une autre devise que le site.",
            ["UNAVAILABLE"] = "Charges patronales non estimables pour le moment.",
        };

        private static readonly IReadOnlyDictionary<string, string> DueRules = new Dictionary<string, string>
        {
            ["US_15TH_DAY_4TH_MONTH"] = "le 15 du 4e mois après la fin de l'exercice",
            ["CA_2_MONTHS"] = "2 mois après la fin de l'exercice",
            ["CA_3_MONTHS_SMALL_BUSINESS"] = "3 mois après la fin de l'exercice (taux réduit)",
        };

        private static readonly IReadOnlyDictionary<string, string> NotComputedReasons = new Dictionary<string, string>
        {
            ["NAMED_CASE"] = "cas particulier",
            ["BASE_TYPE"] = "assiette non gérée",
            ["GENERAL_RATE_MISSING"] = "taux réduit sans le taux normal du même niveau",
        };

        /// <summary>Texte connu d'un code, sinon le code brut (comme knownText du web) ; null sans code.</summary>
        private static string? Known(IReadOnlyDictionary<string, string> texts, string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : texts.TryGetValue(code.Trim(), out var text) ? text : code.Trim();

        public static string? ReasonOrCode(string? reason) => Known(Reasons, reason);

        public static string? PayrollReasonOrCode(string? reason) => Known(PayrollReasons, reason);

        public static string DueRule(string? rule) => Known(DueRules, rule) ?? string.Empty;

        public static string NotComputedReason(string? reason) => Known(NotComputedReasons, reason) ?? "—";

        /// <summary>Deux phrases à la suite : un point est ajouté au message du serveur s'il n'en a pas.</summary>
        public static string Then(string text, string next)
        {
            var first = text.Trim();
            return first.Length > 0 && !".!?…".Contains(first[^1]) ? $"{first}. {next}" : $"{first} {next}";
        }

        public static string? FirstText(params string?[] values) =>
            values.Select(v => v?.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));

        public static List<string> CaveatTexts(IEnumerable<TaxCaveat>? caveats) =>
            (caveats ?? Enumerable.Empty<TaxCaveat>()).Select(c => c?.text?.Trim()).Where(t => !string.IsNullOrEmpty(t)).Select(t => t!).Distinct().ToList();

        public static string Money(long cents, string? currency) => SiteCurrency.FormatCents(cents, null, currency);

        /// <summary>« 15 avril 2027 » pour une date AAAA-MM-JJ ; null si elle manque ou est illisible (aucune date inventée).</summary>
        public static string? Day(string? iso)
        {
            var text = iso?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length != 10)
                return null;
            return DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? FrenchDate.Format(day, "d MMMM yyyy")
                : null;
        }
    }
}
