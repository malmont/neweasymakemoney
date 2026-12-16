using System.Globalization;
using System.Net;
using Easymakemoney.Services.Api;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Réponse JSON des écrans Équipe, lue SANS conversion des dates : « AAAA-MM-JJ », « HH:MM » et les instants ATOM restent les
    /// chaînes du serveur (heure du magasin). Un JObject ordinaire transformerait les dates en heure du téléphone.
    /// </summary>
    [JsonConverter(typeof(TeamJsonConverter))]
    public sealed class TeamJson
    {
        public JToken? Root { get; init; }

        public static TeamJson Parse(string json) => JsonConvert.DeserializeObject<TeamJson>(json)!;
    }

    public sealed class TeamJsonConverter : JsonConverter<TeamJson>
    {
        public override TeamJson? ReadJson(JsonReader reader, Type objectType, TeamJson? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            var previous = reader.DateParseHandling;
            reader.DateParseHandling = DateParseHandling.None;
            try
            {
                return new TeamJson { Root = reader.TokenType == JsonToken.Null ? null : JToken.Load(reader) };
            }
            finally
            {
                reader.DateParseHandling = previous;
            }
        }

        public override void WriteJson(JsonWriter writer, TeamJson? value, JsonSerializer serializer) =>
            (value?.Root ?? JValue.CreateNull()).WriteTo(writer);
    }

    /// <summary>Dates, heures et durées des écrans Équipe, à l'heure du magasin, sans conversion.</summary>
    public static class TeamTime
    {
        private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");

        /// <summary>« AAAA-MM-JJ » (les 10 premiers caractères) → date, sans fuseau.</summary>
        public static DateTime? Day(JToken? token) => Day(InvoiceExtraction.Text(token));

        public static DateTime? Day(string? text) =>
            text != null && text.Length >= 10
            && DateTime.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day
                : null;

        public static string Iso(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Le lundi de la semaine de ce jour.</summary>
        public static DateTime Monday(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));

        /// <summary>« lundi 7 décembre », « lundi 1er décembre ».</summary>
        public static string DayLabel(DateTime day) =>
            day.ToString(day.Day == 1 ? "dddd '1er' MMMM" : "dddd d MMMM", French);

        /// <summary>« lun. 7 ».</summary>
        public static string ShortDay(DateTime day) => day.ToString(day.Day == 1 ? "ddd '1er'" : "ddd d", French);

        /// <summary>« Semaine du 7 au 13 décembre 2026 » ; sur deux mois, « du 29 décembre 2026 au 4 janvier 2027 ».</summary>
        public static string WeekTitle(DateTime monday)
        {
            var sunday = monday.AddDays(6);
            string D(DateTime day) => day.Day == 1 ? "1er" : day.Day.ToString(CultureInfo.InvariantCulture);
            return monday.Month == sunday.Month
                ? $"Semaine du {D(monday)} au {D(sunday)} {sunday.ToString("MMMM yyyy", French)}"
                : $"Semaine du {D(monday)} {monday.ToString("MMMM yyyy", French)} au {D(sunday)} {sunday.ToString("MMMM yyyy", French)}";
        }

        /// <summary>« 7 h 30 », « 7 h », « 45 min ».</summary>
        public static string Duration(int minutes)
        {
            if (minutes < 60)
                return $"{Math.Max(0, minutes)} min";
            var rest = minutes % 60;
            return rest == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {rest:00}";
        }

        /// <summary>Instant ATOM montré avec l'heure telle que le serveur l'écrit (heure du magasin) : « 8 décembre à 9 h 05 ».</summary>
        public static string Instant(string? atom)
        {
            if (string.IsNullOrWhiteSpace(atom)
                || !DateTimeOffset.TryParse(atom, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
                return string.Empty;
            return Utilities.FrenchDate.Format(instant.DateTime, "d MMMM 'à' H' h 'mm");
        }

        /// <summary>« HH:MM » valide ?</summary>
        public static bool IsTime(string? text) =>
            text != null && TimeSpan.TryParseExact(text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var time) && time < TimeSpan.FromDays(1);
    }

    /// <summary>Codes d'erreur des écrans Équipe, en français, et lecture des erreurs par champ (fields: { champ: CODE }).</summary>
    public static class TeamErrors
    {
        public const string ModuleInactiveText = "Module Équipe non activé.";
        public const string ReadOnlyText = "Lecture seule : vous pouvez consulter l'équipe, pas la modifier.";

        public static bool IsModuleInactive(ApiException exception) => exception.ApiError.Code == ModuleInactiveInfo.Code;

        public static bool IsReadOnly(ApiException exception) => exception.ApiError.Code == "MODE_FORBIDDEN";

        public static string? MessageFor(string? code, int? retryAfterSeconds = null) => code switch
        {
            ModuleInactiveInfo.Code => ModuleInactiveText,
            "MODE_FORBIDDEN" => ReadOnlyText,
            "TIMESHEET_OVERLAP" => "Une partie de cette semaine est déjà validée pour un employé : rien n'a été validé.",
            "NOT_A_MONDAY" => "La semaine doit commencer un lundi.",
            "NOT_A_SUNDAY" => "La semaine doit finir un dimanche.",
            "NOT_CLOSED" => "Cette semaine n'est pas finie : vous pourrez la valider après dimanche.",
            "CLOCK_EVENT_NOT_FOUND" => "Ce pointage n'existe plus.",
            "WEEK_CHANGED" => "Quelqu'un d'autre a publié ce planning entre-temps : il vient d'être relu.",
            "WEEK_UNCHANGED" => "Rien à publier.",
            "TEAM_MEMBER_NO_EMAIL" => "Cet employé n'a pas d'adresse courriel.",
            "WEEK_NOT_PUBLISHED" => "Ce planning n'est pas encore publié.",
            "TEAM_MEMBER_LEFT" => "Cet employé a quitté l'équipe.",
            "TEAM_MAIL_CAPPED" => "Limite atteinte : 3 envois par employé et par jour.",
            "VALIDATION_FAILED" => "Vérifiez les champs signalés.",
            "RATE_LIMITED" => $"Trop de tentatives. Veuillez patienter {retryAfterSeconds ?? 60} secondes.",
            _ => null,
        };

        public static string Message(ApiException exception) =>
            MessageFor(exception.ApiError.Code, exception.ApiError.RetryAfterSeconds) ?? exception.ApiError.Message;

        /// <summary>Après ces refus, l'écran est relu (l'élément a changé ou disparu).</summary>
        public static bool ShouldReload(ApiException exception) =>
            exception.StatusCode is HttpStatusCode.NotFound
            || exception.ApiError.Code is "WEEK_CHANGED" or "TIMESHEET_OVERLAP" or "TEAM_MEMBER_LEFT" or "WEEK_NOT_PUBLISHED";

        /// <summary>422 VALIDATION_FAILED fields: { champ: CODE } → message français par champ.</summary>
        public static Dictionary<string, string> FieldErrors(ApiException exception)
        {
            var errors = new Dictionary<string, string>();
            if (exception.ApiError.Body?["fields"] is JObject fields)
                foreach (var property in fields.Properties())
                    errors[property.Name] = FieldMessage(property.Name, InvoiceExtraction.Text(property.Value));
            return errors;
        }

        public static string FieldMessage(string field, string? code) => (field, code) switch
        {
            ("reason", "REQUIRED") => "Indiquez le motif.",
            (_, "REQUIRED") => "Ce champ est obligatoire.",
            (_, "TOO_SHORT") => $"{TeamClockRules.ReasonMin} caractères au moins.",
            (_, "TOO_LONG") => $"{TeamClockRules.ReasonMax} caractères au plus.",
            (_, "INVALID_DATETIME") => "Heure invalide : écrivez-la au format HH:MM.",
            (_, "NONEXISTENT_TIME") => "Cette heure n'existe pas ce jour-là (changement d'heure).",
            (_, "IN_FUTURE") => "L'heure ne peut pas être dans le futur.",
            _ => string.IsNullOrWhiteSpace(code) ? "Valeur invalide." : code!,
        };
    }

    // ── Feuilles ──────────────────────────────────────────────────────────

    /// <summary>Un jour d'une feuille : prévu, pointé, retard, départ anticipé et signalements (flags).</summary>
    public sealed class TimesheetDay
    {
        public DateTime? Date { get; init; }
        public string? PlannedStart { get; init; }
        public string? PlannedEnd { get; init; }
        public int? PlannedMinutes { get; init; }
        public string? FirstIn { get; init; }
        public string? LastOut { get; init; }
        public int? WorkedMinutes { get; init; }
        public int? WorkedBreakMinutes { get; init; }
        public int LateMinutes { get; init; }
        public int EarlyLeaveMinutes { get; init; }
        public List<string> Flags { get; init; } = new();

        public string DayText => Date is { } date ? TeamTime.ShortDay(date) : string.Empty;

        public string PlannedText => PlannedStart != null || PlannedEnd != null
            ? $"Prévu {PlannedStart ?? "?"}–{PlannedEnd ?? "?"}"
            : "Rien de prévu";

        public string WorkedText => FirstIn != null || LastOut != null || WorkedMinutes != null
            ? $"Pointé {FirstIn ?? "?"}–{LastOut ?? "?"}" + (WorkedMinutes is int minutes ? $" · {TeamTime.Duration(minutes)}" : string.Empty)
            : string.Empty;

        public bool HasWorked => WorkedText.Length > 0;

        public string FlagsText => string.Join(" · ", Flags.Select(FlagLabel).Where(label => label.Length > 0));

        public bool HasFlags => FlagsText.Length > 0;

        public bool IsToFix => Flags.Contains("toFix");

        public static string FlagLabel(string flag) => flag switch
        {
            "late" => "Retard",
            "earlyLeave" => "Départ anticipé",
            "absent" => "Absent",
            "unplanned" => "Non prévu",
            "toFix" => "À corriger",
            "breakNotClocked" => "Pause non pointée",
            _ => flag,
        };

        public static TimesheetDay Read(JObject item)
        {
            var planned = item["planned"] as JObject;
            var worked = item["worked"] as JObject;
            return new TimesheetDay
            {
                Date = TeamTime.Day(item["date"]),
                PlannedStart = InvoiceExtraction.Text(planned?["start"]),
                PlannedEnd = InvoiceExtraction.Text(planned?["end"]),
                PlannedMinutes = InvoiceExtraction.Int(planned?["minutes"]),
                FirstIn = InvoiceExtraction.Text(worked?["firstIn"]),
                LastOut = InvoiceExtraction.Text(worked?["lastOut"]),
                WorkedMinutes = InvoiceExtraction.Int(worked?["minutes"]),
                WorkedBreakMinutes = InvoiceExtraction.Int(worked?["breakMinutes"]),
                LateMinutes = InvoiceExtraction.Int(item["lateMinutes"]) ?? 0,
                EarlyLeaveMinutes = InvoiceExtraction.Int(item["earlyLeaveMinutes"]) ?? 0,
                Flags = (item["flags"] as JArray)?.Select(flag => InvoiceExtraction.Text(flag)).OfType<string>().ToList() ?? new List<string>(),
            };
        }
    }

    /// <summary>Validation d'une période de la feuille : { validationId, from, to, workedMinutes, validatedAt, state, lostReason }.</summary>
    public sealed class TimesheetValidation
    {
        public int ValidationId { get; init; }
        public DateTime? From { get; init; }
        public DateTime? To { get; init; }
        public int? WorkedMinutes { get; init; }
        public string? ValidatedAt { get; init; }
        public string? State { get; init; }
        public string? LostReason { get; init; }

        /// <summary>state : validated, lost ou stale ; lost et stale sont à refaire (lostReason : correction, oubli ou stale).</summary>
        public bool IsToRedo => State is "lost" or "stale";

        public bool IsValidated => State == "validated";

        public static TimesheetValidation Read(JObject item) => new()
        {
            ValidationId = InvoiceExtraction.Int(item["validationId"]) ?? 0,
            From = TeamTime.Day(item["from"]),
            To = TeamTime.Day(item["to"]),
            WorkedMinutes = InvoiceExtraction.Int(item["workedMinutes"]),
            ValidatedAt = InvoiceExtraction.Text(item["validatedAt"]),
            State = InvoiceExtraction.Text(item["state"]),
            LostReason = InvoiceExtraction.Text(item["lostReason"]),
        };
    }

    /// <summary>La feuille d'un membre sur la semaine : jours, totaux et validations.</summary>
    public sealed class TimesheetMember
    {
        public int MemberId { get; init; }
        public string FirstName { get; init; } = string.Empty;
        public bool Left { get; init; }
        public List<TimesheetDay> Days { get; init; } = new();
        public int PlannedMinutes { get; init; }
        public int WorkedMinutes { get; init; }
        public int LateCount { get; init; }
        public int LateMinutes { get; init; }
        public int AbsentDays { get; init; }
        public int ToFixDays { get; init; }
        public List<TimesheetValidation> Validations { get; init; } = new();

        public const string ToRedoText = "Validation à refaire (pointages modifiés)";

        public string NameText => (string.IsNullOrWhiteSpace(FirstName) ? "Sans prénom" : FirstName) + (Left ? " (a quitté l'équipe)" : string.Empty);

        public string TotalsText => $"Prévu {TeamTime.Duration(PlannedMinutes)} · Pointé {TeamTime.Duration(WorkedMinutes)}";

        public string DetailsText
        {
            get
            {
                var parts = new List<string>();
                if (LateCount > 0)
                    parts.Add(LateCount == 1 ? $"1 retard ({TeamTime.Duration(LateMinutes)})" : $"{LateCount} retards ({TeamTime.Duration(LateMinutes)})");
                if (AbsentDays > 0)
                    parts.Add(AbsentDays == 1 ? "1 jour d'absence" : $"{AbsentDays} jours d'absence");
                if (ToFixDays > 0)
                    parts.Add(ToFixDays == 1 ? "1 jour à corriger" : $"{ToFixDays} jours à corriger");
                return string.Join(" · ", parts);
            }
        }

        public bool HasDetails => DetailsText.Length > 0;

        /// <summary>État de validation de la semaine [monday, sunday] : la validation la plus récente qui la couvre.</summary>
        public string ValidationText(DateTime monday)
        {
            var sunday = monday.AddDays(6);
            var validation = Validations
                .Where(v => v.From is { } from && v.To is { } to && from <= sunday && to >= monday)
                .OrderByDescending(v => v.ValidationId)
                .FirstOrDefault();
            if (validation == null)
                return "Semaine non validée";
            if (validation.IsToRedo)
                return ToRedoText;
            var at = TeamTime.Instant(validation.ValidatedAt);
            return at.Length > 0 ? $"Validée le {at}" : "Validée";
        }

        public static TimesheetMember Read(JObject item)
        {
            var totals = item["totals"] as JObject;
            return new TimesheetMember
            {
                MemberId = InvoiceExtraction.Int(item["memberId"]) ?? 0,
                FirstName = InvoiceExtraction.Text(item["firstName"]) ?? string.Empty,
                Left = TileScreenDates.Bool(item["left"]) == true,
                Days = (item["days"] as JArray)?.OfType<JObject>().Select(TimesheetDay.Read).ToList() ?? new List<TimesheetDay>(),
                PlannedMinutes = InvoiceExtraction.Int(totals?["plannedMinutes"]) ?? 0,
                WorkedMinutes = InvoiceExtraction.Int(totals?["workedMinutes"]) ?? 0,
                LateCount = InvoiceExtraction.Int(totals?["lateCount"]) ?? 0,
                LateMinutes = InvoiceExtraction.Int(totals?["lateMinutes"]) ?? 0,
                AbsentDays = InvoiceExtraction.Int(totals?["absentDays"]) ?? 0,
                ToFixDays = InvoiceExtraction.Int(totals?["toFixDays"]) ?? 0,
                Validations = (item["validations"] as JArray)?.OfType<JObject>().Select(TimesheetValidation.Read).ToList() ?? new List<TimesheetValidation>(),
            };
        }
    }

    /// <summary>GET /api/site/equipe/feuilles?du=&lt;lundi&gt;&amp;au=&lt;dimanche&gt; → { from, to, members: [...] }.</summary>
    public sealed class TeamTimesheets
    {
        public DateTime? From { get; init; }
        public DateTime? To { get; init; }
        public List<TimesheetMember> Members { get; init; } = new();

        /// <summary>« En bref » (clé « summary »), lu en option : null quand le serveur ne le sert pas ou sous une forme inattendue.</summary>
        public PrevSummary? Summary { get; init; }

        public static TeamTimesheets Read(JToken? json) => json is JObject root
            ? new TeamTimesheets
            {
                From = TeamTime.Day(root["from"]),
                To = TeamTime.Day(root["to"]),
                Members = (root["members"] as JArray)?.OfType<JObject>().Select(TimesheetMember.Read).ToList() ?? new List<TimesheetMember>(),
                Summary = SummaryRules.Read(root["summary"]),
            }
            : new TeamTimesheets();

        /// <summary>201 { validated: [{ memberId, workedMinutes, normalMinutes, overtimeMinutes }] } : le nombre de feuilles validées.</summary>
        public static int ValidatedCount(JToken? json) => (json as JObject)?["validated"] is JArray validated ? validated.Count : 0;

        /// <summary>
        /// 409 TIMESHEET_TO_FIX { members: [{ firstName, days }] } → « À corriger d'abord : Léa (lun. 7, mar. 8) ». days peut être
        /// une liste de dates ou un nombre de jours.
        /// </summary>
        public static string ToFixText(JObject? body)
        {
            var parts = new List<string>();
            if (body?["members"] is JArray members)
                foreach (var member in members.OfType<JObject>())
                {
                    var name = InvoiceExtraction.Text(member["firstName"]) ?? "Sans prénom";
                    var days = member["days"] switch
                    {
                        JArray list => string.Join(", ", list.Select(day => TeamTime.Day(day) is { } date ? TeamTime.ShortDay(date) : InvoiceExtraction.Text(day)).OfType<string>()),
                        JValue value when InvoiceExtraction.Int(value) is int count => count == 1 ? "1 jour" : $"{count} jours",
                        _ => string.Empty,
                    };
                    parts.Add(days.Length > 0 ? $"{name} ({days})" : name);
                }
            return parts.Count > 0 ? $"À corriger d'abord : {string.Join(", ", parts)}." : "Des pointages sont à corriger d'abord.";
        }

        /// <summary>Le premier jour à corriger cité par TIMESHEET_TO_FIX, pour ouvrir les pointages à cette date.</summary>
        public static DateTime? FirstDayToFix(JObject? body) =>
            (body?["members"] as JArray)?.OfType<JObject>()
                .SelectMany(member => member["days"] as JArray ?? new JArray())
                .Select(day => TeamTime.Day(day))
                .Where(day => day.HasValue)
                .OrderBy(day => day)
                .FirstOrDefault();
    }

    // ── Pointages ─────────────────────────────────────────────────────────

    public static class TeamClockRules
    {
        public const int ReasonMin = 3;
        public const int ReasonMax = 200;
        public const string ValidationLossWarning = "Corriger fera perdre la validation de la semaine, si elle est validée.";

        public static readonly string[] Kinds = { "in", "out", "break_start", "break_end" };

        public static string KindLabel(string? kind) => kind switch
        {
            "in" => "Arrivée",
            "out" => "Départ",
            "break_start" => "Début de pause",
            "break_end" => "Fin de pause",
            null or "" => "Pointage",
            var other => other,
        };

        public static List<string> KindLabels => Kinds.Select(KindLabel).ToList();

        /// <summary>Motif obligatoire, 3 à 200 caractères ; vide si bon.</summary>
        public static string ValidateReason(string? reason)
        {
            var text = reason?.Trim() ?? string.Empty;
            if (text.Length == 0)
                return "Indiquez le motif.";
            if (text.Length < ReasonMin)
                return $"{ReasonMin} caractères au moins.";
            return text.Length > ReasonMax ? $"{ReasonMax} caractères au plus." : string.Empty;
        }

        /// <summary>« AAAA-MM-JJTHH:MM », heure du magasin.</summary>
        public static string At(DateTime day, string time) => $"{TeamTime.Iso(day)}T{time.Trim()}";
    }

    /// <summary>Un pointage : { id, kind, at, time, source?, added, corrected, cancelled, originalTime?, reason? } (ni source ni reason ne servent).</summary>
    public sealed class ClockEvent
    {
        public int Id { get; init; }
        public string? Kind { get; init; }
        public string? At { get; init; }
        public string? Time { get; init; }
        public bool Added { get; init; }
        public bool Corrected { get; init; }
        public bool Cancelled { get; init; }
        public string? OriginalTime { get; init; }

        public string KindText => TeamClockRules.KindLabel(Kind);

        public string TimeText => Time ?? (At != null && At.Length >= 16 ? At.Substring(11, 5) : "?");

        public string StateText
        {
            get
            {
                var parts = new List<string>();
                if (Cancelled)
                    parts.Add("Annulé");
                if (Corrected)
                    parts.Add(OriginalTime != null ? $"Corrigé (avant {OriginalTime})" : "Corrigé");
                if (Added)
                    parts.Add("Ajouté après coup");
                return string.Join(" · ", parts);
            }
        }

        public bool HasState => StateText.Length > 0;

        public bool CanEdit => !Cancelled;

        public static ClockEvent Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            Kind = InvoiceExtraction.Text(item["kind"]),
            At = InvoiceExtraction.Text(item["at"]),
            Time = InvoiceExtraction.Text(item["time"]),
            Added = TileScreenDates.Bool(item["added"]) == true,
            Corrected = TileScreenDates.Bool(item["corrected"]) == true,
            Cancelled = TileScreenDates.Bool(item["cancelled"]) == true,
            OriginalTime = InvoiceExtraction.Text(item["originalTime"]),
        };
    }

    /// <summary>Les pointages d'une fiche (un membre) pour un jour, et leur cohérence (consistent: false → « À corriger »).</summary>
    public sealed class ClockSheetDay
    {
        public int MemberId { get; init; }
        public string FirstName { get; init; } = string.Empty;
        public DateTime? Date { get; init; }
        public bool Consistent { get; init; } = true;
        public List<ClockEvent> Events { get; init; } = new();

        public string NameText => string.IsNullOrWhiteSpace(FirstName) ? "Sans prénom" : FirstName;

        public bool IsToFix => !Consistent;

        public bool HasNoEvent => Events.Count == 0;
    }

    /// <summary>
    /// GET /api/site/equipe/pointages?du=&amp;au= → { from, to, timezone, members: [{ memberId, firstName, days: [{ date,
    /// events: [...], consistent }] }] } : une entrée par fiche et par jour.
    /// </summary>
    public static class TeamClock
    {
        public static List<ClockSheetDay> Read(JToken? json) =>
            ((json as JObject)?["members"] as JArray)?.OfType<JObject>()
                .SelectMany(member => (member["days"] as JArray)?.OfType<JObject>().Select(day => SheetDay(member, day)) ?? Enumerable.Empty<ClockSheetDay>())
                .ToList() ?? new List<ClockSheetDay>();

        private static ClockSheetDay SheetDay(JObject member, JObject day) => new()
        {
            MemberId = InvoiceExtraction.Int(member["memberId"]) ?? 0,
            FirstName = InvoiceExtraction.Text(member["firstName"]) ?? string.Empty,
            Date = TeamTime.Day(day["date"]),
            Consistent = TileScreenDates.Bool(day["consistent"]) ?? true,
            Events = (day["events"] as JArray)?.OfType<JObject>().Select(ClockEvent.Read).Where(clock => clock.Id > 0).ToList() ?? new List<ClockEvent>(),
        };
    }

    // ── Planning ──────────────────────────────────────────────────────────

    /// <summary>Un créneau : { id, firstName, type{label}, date, start, end, endsNextDay, breakMinutes, workedMinutes }.</summary>
    public sealed class PlanningShift
    {
        public int Id { get; init; }
        public string FirstName { get; init; } = string.Empty;
        public string? TypeLabel { get; init; }
        public DateTime? Date { get; init; }
        public string? Start { get; init; }
        public string? End { get; init; }
        public bool EndsNextDay { get; init; }
        public int BreakMinutes { get; init; }
        public int? WorkedMinutes { get; init; }

        public string NameText => string.IsNullOrWhiteSpace(FirstName) ? "Sans prénom" : FirstName;

        public string HoursText => $"{Start ?? "?"}–{End ?? "?"}" + (EndsNextDay ? " (lendemain)" : string.Empty);

        public string DetailsText
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(TypeLabel))
                    parts.Add(TypeLabel!);
                if (WorkedMinutes is int worked)
                    parts.Add(TeamTime.Duration(worked));
                if (BreakMinutes > 0)
                    parts.Add($"pause {TeamTime.Duration(BreakMinutes)}");
                return string.Join(" · ", parts);
            }
        }

        public static PlanningShift Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            FirstName = InvoiceExtraction.Text(item["firstName"]) ?? string.Empty,
            TypeLabel = item["type"] is JObject type ? InvoiceExtraction.Text(type["label"]) : InvoiceExtraction.Text(item["type"]),
            Date = TeamTime.Day(item["date"]),
            Start = InvoiceExtraction.Text(item["start"]),
            End = InvoiceExtraction.Text(item["end"]),
            EndsNextDay = TileScreenDates.Bool(item["endsNextDay"]) == true,
            BreakMinutes = InvoiceExtraction.Int(item["breakMinutes"]) ?? 0,
            WorkedMinutes = InvoiceExtraction.Int(item["workedMinutes"]),
        };
    }

    /// <summary>Un jour du planning et ses créneaux.</summary>
    public sealed class PlanningDay
    {
        public DateTime Date { get; init; }
        public List<PlanningShift> Shifts { get; init; } = new();

        public string DayText => TeamTime.DayLabel(Date);

        public bool IsEmpty => Shifts.Count == 0;
    }

    /// <summary>
    /// GET /api/site/equipe/semaines/&lt;lundi|courante&gt; → { weekStart, weekEnd, status draft|published, revision, publishedAt,
    /// pendingChanges, shifts: [...] }.
    /// </summary>
    public sealed class PlanningWeek
    {
        public DateTime? WeekStart { get; init; }
        public DateTime? WeekEnd { get; init; }
        public string? Status { get; init; }
        public int? Revision { get; init; }
        public string? PublishedAt { get; init; }
        public int PendingChanges { get; init; }
        public List<PlanningShift> Shifts { get; init; } = new();

        public bool IsPublished => Status == "published";

        public string StatusText
        {
            get
            {
                if (!IsPublished)
                    return "Brouillon";
                var at = TeamTime.Instant(PublishedAt);
                return at.Length > 0 ? $"Publié le {at}" : "Publié";
            }
        }

        public string PendingText => PendingChanges switch
        {
            <= 0 => string.Empty,
            1 => "1 changement non publié",
            _ => $"{PendingChanges} changements non publiés",
        };

        public bool HasPending => PendingText.Length > 0;

        /// <summary>Révision à renvoyer à la publication : celle lue, 0 si la semaine n'a jamais été publiée.</summary>
        public int PublishRevision => Revision ?? 0;

        /// <summary>Les 7 jours de la semaine, chacun avec ses créneaux triés par heure de début.</summary>
        public List<PlanningDay> Days()
        {
            if (WeekStart is not { } monday)
                return Shifts.GroupBy(shift => shift.Date ?? DateTime.MinValue).OrderBy(group => group.Key)
                    .Select(group => new PlanningDay { Date = group.Key, Shifts = group.OrderBy(shift => shift.Start).ToList() }).ToList();
            return Enumerable.Range(0, 7).Select(offset => monday.AddDays(offset)).Select(day => new PlanningDay
            {
                Date = day,
                Shifts = Shifts.Where(shift => shift.Date == day).OrderBy(shift => shift.Start, StringComparer.Ordinal).ToList(),
            }).ToList();
        }

        public static PlanningWeek Read(JToken? json)
        {
            if (json is not JObject root)
                return new PlanningWeek();
            var week = root["week"] is JObject nested && root["weekStart"] == null ? nested : root;
            var pending = week["pendingChanges"];
            return new PlanningWeek
            {
                WeekStart = TeamTime.Day(week["weekStart"]),
                WeekEnd = TeamTime.Day(week["weekEnd"]),
                Status = InvoiceExtraction.Text(week["status"]),
                Revision = InvoiceExtraction.Int(week["revision"]),
                PublishedAt = InvoiceExtraction.Text(week["publishedAt"]),
                PendingChanges = pending?.Type == JTokenType.Boolean ? (pending.Value<bool>() ? 1 : 0) : InvoiceExtraction.Int(pending) ?? 0,
                Shifts = (week["shifts"] as JArray)?.OfType<JObject>().Select(PlanningShift.Read).ToList() ?? new List<PlanningShift>(),
            };
        }

        /// <summary>
        /// Réponse de la publication : la semaine + mail { queued, noEmail: [{ firstName }] } | null.
        /// mail null → « Publié, mais les courriels n'ont pas été programmés ».
        /// </summary>
        public static string PublishMessage(JToken? json)
        {
            var mail = (json as JObject)?["mail"];
            if (mail is not JObject value)
                return "Publié, mais les courriels n'ont pas été programmés.";

            var queued = InvoiceExtraction.Int(value["queued"]) ?? 0;
            var text = queued switch
            {
                0 => "Planning publié : aucun courriel programmé.",
                1 => "Planning publié : 1 courriel programmé.",
                _ => $"Planning publié : {queued} courriels programmés.",
            };
            var names = (value["noEmail"] as JArray)?.OfType<JObject>()
                .Select(member => InvoiceExtraction.Text(member["firstName"])).OfType<string>().ToList() ?? new List<string>();
            return names.Count > 0 ? $"{text} Sans adresse : {string.Join(", ", names)}." : text;
        }
    }

    // ── Courriels du planning ─────────────────────────────────────────────

    /// <summary>Envoi du planning à un membre : { memberId, firstName, left, lastStatus sent|no_email|capped|failed, lastAt, upToDate }.</summary>
    public sealed class PlanningMail
    {
        public int MemberId { get; init; }
        public string FirstName { get; init; } = string.Empty;
        public bool Left { get; init; }
        public string? LastStatus { get; init; }
        public string? LastAt { get; init; }
        public bool UpToDate { get; init; } = true;

        /// <summary>Révision du planning reçue par le membre ; null s'il n'en a reçu aucune.</summary>
        public int? ReceivedRevision { get; init; }

        public string NameText => (string.IsNullOrWhiteSpace(FirstName) ? "Sans prénom" : FirstName) + (Left ? " (a quitté l'équipe)" : string.Empty);

        public string StatusText => LastStatus switch
        {
            "sent" => "Envoyé",
            "no_email" => "Sans adresse courriel",
            "capped" => "Limite du jour atteinte",
            "failed" => "Échec de l'envoi",
            null or "" => "Jamais envoyé",
            var other => other,
        };

        public bool IsFailed => LastStatus == "failed";

        public string WhenText => TeamTime.Instant(LastAt) is { Length: > 0 } at ? $"le {at}" : string.Empty;

        public bool HasWhen => WhenText.Length > 0;

        public string UpToDateText => UpToDate ? string.Empty : "Planning modifié depuis cet envoi";

        public bool IsOutdated => !UpToDate;

        /// <summary>« Renvoyer » : sur un envoi en échec ou qui n'est plus à jour (jamais pour qui a quitté l'équipe).</summary>
        public bool CanResend => !Left && (IsFailed || !UpToDate);

        public static PlanningMail Read(JObject item) => new()
        {
            MemberId = InvoiceExtraction.Int(item["memberId"]) ?? 0,
            FirstName = InvoiceExtraction.Text(item["firstName"]) ?? string.Empty,
            Left = TileScreenDates.Bool(item["left"]) == true,
            LastStatus = InvoiceExtraction.Text(item["lastStatus"]),
            LastAt = InvoiceExtraction.Text(item["lastAt"]),
            UpToDate = TileScreenDates.Bool(item["upToDate"]) ?? true,
            ReceivedRevision = InvoiceExtraction.Int(item["receivedRevision"]),
        };
    }

    /// <summary>
    /// GET /api/site/equipe/semaines/&lt;lundi&gt;/courriels → { weekStart, revision, members: [...] }. Une semaine jamais publiée
    /// donne revision 0 et members [] : « Semaine pas encore publiée ».
    /// </summary>
    public sealed class PlanningMails
    {
        public const string NotPublishedText = "Semaine pas encore publiée.";

        public DateTime? WeekStart { get; init; }
        public int Revision { get; init; }
        public List<PlanningMail> Members { get; init; } = new();

        public bool IsNeverPublished => Revision == 0 && Members.Count == 0;

        public static PlanningMails Read(JToken? json)
        {
            if (json is not JObject root)
                return new PlanningMails();
            return new PlanningMails
            {
                WeekStart = TeamTime.Day(root["weekStart"]),
                Revision = InvoiceExtraction.Int(root["revision"]) ?? 0,
                Members = (root["members"] as JArray)?.OfType<JObject>().Select(PlanningMail.Read).Where(mail => mail.MemberId > 0).ToList()
                    ?? new List<PlanningMail>(),
            };
        }
    }
}
