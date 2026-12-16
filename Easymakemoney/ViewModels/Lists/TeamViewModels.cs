using System.Globalization;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Socle des écrans Équipe : texte à la place de l'écran (module non activé, hors connexion), lecture seule (MODE_FORBIDDEN),
    /// verrou contre le double appui, date du jour et navigation injectables pour les essais.
    /// </summary>
    public abstract partial class TeamScreenViewModel : BaseViewModel
    {
        public const string OfflineText = "Hors connexion : l'équipe n'est pas disponible.";

        protected readonly ITeamScheduleService Service;
        protected readonly IDialogService Dialogs;

        protected TeamScreenViewModel(ITeamScheduleService service, IDialogService dialogService)
        {
            Service = service;
            Dialogs = dialogService;
        }

        /// <summary>Date du jour (point d'entrée des essais) ; celle du téléphone.</summary>
        public Func<DateTime> Today { get; set; } = () => DateTime.Today;

        /// <summary>Navigation (point d'entrée des essais).</summary>
        public Func<string, Task> NavigateAsync { get; set; } = route => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice), nameof(ShowContent))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        public bool ShowContent => !HasNotice;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanWrite))]
        private bool _isReadOnly;

        public bool CanWrite => !IsReadOnly;

        public string ReadOnlyText => TeamErrors.ReadOnlyText;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsIdle))]
        private bool _isActing;

        public bool IsIdle => !IsActing;

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                await ReadAsync();
                Notice = string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (TeamErrors.IsModuleInactive(ex))
            {
                Clear(TeamErrors.ModuleInactiveText);
            }
            catch (ApiException ex) when (TeamErrors.IsReadOnly(ex))
            {
                IsReadOnly = true;
                Clear(TeamErrors.ReadOnlyText);
            }
            catch (ApiException ex) when (ex.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
            {
                Clear(TeamErrors.Message(ex));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                Clear(string.Empty);
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        protected abstract Task ReadAsync();

        protected abstract void ClearContent();

        private void Clear(string notice)
        {
            ClearContent();
            Notice = notice;
        }

        /// <summary>
        /// Un geste, verrouillé. Réussite : le message rendu par <paramref name="action"/>, puis relecture. Refus : module coupé ou lecture seule → écran
        /// bloqué ; 422 → <paramref name="onFields"/> si fourni ; sinon le message, puis relecture si l'élément a changé.
        /// Rend vrai si le geste a réussi.
        /// </summary>
        protected async Task<bool> ActAsync(Func<Task<string?>> action, string title, Func<ApiException, Task<bool>>? onRefusal = null,
            Action<Dictionary<string, string>, string>? onFields = null)
        {
            if (IsActing)
                return false;

            IsActing = true;
            try
            {
                string? done;
                try
                {
                    done = await action();
                }
                catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
                {
                    if (TeamErrors.IsModuleInactive(ex))
                    {
                        Clear(TeamErrors.ModuleInactiveText);
                        return false;
                    }
                    if (TeamErrors.IsReadOnly(ex))
                    {
                        IsReadOnly = true;
                        await Dialogs.ShowInfoAsync(TeamErrors.ReadOnlyText, title);
                        return false;
                    }
                    if (onRefusal != null && await onRefusal(ex))
                        return false;
                    if (onFields != null && (int?)ex.StatusCode == 422)
                    {
                        onFields(TeamErrors.FieldErrors(ex), TeamErrors.Message(ex));
                        return false;
                    }
                    await Dialogs.ShowInfoAsync(TeamErrors.Message(ex), title);
                    if (TeamErrors.ShouldReload(ex))
                        await LoadAsync();
                    return false;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    await Dialogs.ShowErrorAsync(ex);
                    return false;
                }

                if (!string.IsNullOrEmpty(done))
                    await Dialogs.ShowInfoAsync(done, title);
                await LoadAsync();
                return true;
            }
            finally
            {
                IsActing = false;
            }
        }

        /// <summary>« 2026-12-07 » → date ; sinon null.</summary>
        public static DateTime? ParseDay(string? text) => TeamTime.Day(text);
    }

    // ── Feuilles ──────────────────────────────────────────────────────────

    /// <summary>La feuille d'un membre affichée pour la semaine.</summary>
    public sealed class TimesheetMemberRow
    {
        public TimesheetMemberRow(TimesheetMember member, DateTime monday)
        {
            Member = member;
            ValidationText = member.ValidationText(monday);
        }

        public TimesheetMember Member { get; }

        public string ValidationText { get; }

        public bool IsValidated => ValidationText.StartsWith("Validée", StringComparison.Ordinal);
    }

    /// <summary>
    /// Écran « Feuilles d'heures » (vignette equipe.feuilles { week }) : prévu et pointé de chaque membre, jour par jour, totaux et
    /// état de validation ; « Valider la semaine » pour toute l'équipe une fois le dimanche passé. Point d'entrée des écrans Équipe.
    /// </summary>
    public partial class TeamTimesheetsViewModel : TeamScreenViewModel
    {
        public const string ValidateConfirm = "Les feuilles de toute l'équipe seront validées pour cette semaine. Une correction de pointage ensuite fera perdre la validation.";

        public TeamTimesheetsViewModel(ITeamScheduleService service, IDialogService dialogService) : base(service, dialogService)
        {
        }

        public ObservableCollection<TimesheetMemberRow> Members { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WeekTitle), nameof(IsWeekFinished), nameof(IsWeekOpen), nameof(CanValidate))]
        private DateTime _monday;

        public string WeekTitle => Monday == default ? string.Empty : TeamTime.WeekTitle(Monday);

        /// <summary>La semaine est finie quand son dimanche est passé (date du téléphone).</summary>
        public bool IsWeekFinished => Monday != default && Today().Date > Monday.AddDays(6);

        public bool IsWeekOpen => Monday != default && !IsWeekFinished;

        public bool CanValidate => IsWeekFinished && Members.Count > 0;

        [ObservableProperty]
        private bool _isEmpty;

        /// <summary>« En bref » en tête des feuilles (clé « summary » de la réponse) ; null = rien d'affiché.</summary>
        [ObservableProperty]
        private PrevSummary? _summary;

        /// <summary>Paramètre de la vignette : un lundi « AAAA-MM-JJ » ; absent ou illisible, la semaine en cours.</summary>
        public void SetWeek(string? week) => Monday = TeamTime.Monday(ParseDay(week) ?? Today());

        protected override async Task ReadAsync()
        {
            if (Monday == default)
                Monday = TeamTime.Monday(Today());
            var sheets = await Service.GetTimesheetsAsync(Monday);
            Summary = sheets.Summary;
            Members.Clear();
            foreach (var member in sheets.Members)
                Members.Add(new TimesheetMemberRow(member, Monday));
            IsEmpty = Members.Count == 0;
            OnPropertyChanged(nameof(CanValidate));
        }

        protected override void ClearContent()
        {
            Members.Clear();
            Summary = null;
            IsEmpty = false;
            OnPropertyChanged(nameof(CanValidate));
        }

        [RelayCommand]
        private Task PreviousWeek()
        {
            Monday = Monday.AddDays(-7);
            return LoadAsync();
        }

        [RelayCommand]
        private Task NextWeek()
        {
            Monday = Monday.AddDays(7);
            return LoadAsync();
        }

        [RelayCommand]
        private async Task ValidateWeek()
        {
            if (!CanValidate || IsReadOnly || IsActing)
                return;

            IsActing = true;
            bool confirmed;
            try
            {
                confirmed = await Dialogs.ConfirmAsync("Valider la semaine", ValidateConfirm, "Valider", "Annuler");
            }
            finally
            {
                IsActing = false;
            }
            if (!confirmed)
                return;

            var monday = Monday;
            await ActAsync(async () =>
            {
                var count = await Service.ValidateWeekAsync(monday);
                return count == 1 ? "Semaine validée pour 1 employé." : $"Semaine validée pour {count} employés.";
            }, "Feuilles", ToFixAsync);
        }

        /// <summary>409 TIMESHEET_TO_FIX : « À corriger d'abord : Prénom (jours) », avec un lien vers les pointages.</summary>
        private async Task<bool> ToFixAsync(ApiException exception)
        {
            if (exception.ApiError.Code != "TIMESHEET_TO_FIX")
                return false;

            var body = exception.ApiError.Body;
            var day = TeamTimesheets.FirstDayToFix(body) ?? Monday;
            if (await Dialogs.ConfirmAsync("Feuilles", TeamTimesheets.ToFixText(body), "Voir les pointages", "Fermer"))
                await NavigateAsync($"{nameof(TeamClockPage)}?Date={TeamTime.Iso(day)}");
            return true;
        }

        /// <summary>Un jour d'une feuille : ses pointages.</summary>
        [RelayCommand]
        private Task OpenDay(TimesheetDay? day) =>
            NavigateAsync($"{nameof(TeamClockPage)}?Date={TeamTime.Iso(day?.Date ?? Monday)}");

        [RelayCommand]
        private Task OpenClock() => NavigateAsync($"{nameof(TeamClockPage)}?Date={TeamTime.Iso(DefaultClockDay())}");

        [RelayCommand]
        private Task OpenPlanning() => NavigateAsync($"{nameof(TeamPlanningPage)}?Week={TeamTime.Iso(Monday)}");

        [RelayCommand]
        private Task OpenMails() => NavigateAsync($"{nameof(TeamMailsPage)}?Week={TeamTime.Iso(Monday)}");

        /// <summary>Pointages de la semaine affichée : aujourd'hui s'il en fait partie, sinon son lundi.</summary>
        private DateTime DefaultClockDay()
        {
            var today = Today().Date;
            return today >= Monday && today <= Monday.AddDays(6) ? today : Monday;
        }
    }

    // ── Pointages ─────────────────────────────────────────────────────────

    public enum ClockFormMode
    {
        None,
        Correct,
        Cancel,
        Missing,
    }

    /// <summary>
    /// Écran « Pointages » (vignette equipe.pointages { date }) : les pointages du jour, fiche par fiche ; les journées incohérentes
    /// d'abord (« À corriger »). Corriger l'heure, annuler un pointage ou ajouter un oubli, toujours avec un motif visible par
    /// l'employé.
    /// </summary>
    public partial class TeamClockViewModel : TeamScreenViewModel
    {
        public TeamClockViewModel(ITeamScheduleService service, IDialogService dialogService) : base(service, dialogService)
        {
        }

        public ObservableCollection<ClockSheetDay> Sheets { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DayTitle))]
        private DateTime _day;

        /// <summary>« Mardi 8 décembre 2026 ».</summary>
        public string DayTitle
        {
            get
            {
                if (Day == default)
                    return string.Empty;
                var label = $"{TeamTime.DayLabel(Day)} {Day.Year}";
                return char.ToUpper(label[0], CultureInfo.GetCultureInfo("fr-CA")) + label[1..];
            }
        }

        [ObservableProperty]
        private bool _isEmpty;

        [ObservableProperty]
        private string _toFixText = string.Empty;

        public void SetDate(string? date) => Day = (ParseDay(date) ?? Today()).Date;

        protected override async Task ReadAsync()
        {
            if (Day == default)
                Day = Today().Date;
            var sheets = await Service.GetClockAsync(Day);
            Sheets.Clear();
            foreach (var sheet in sheets.OrderBy(sheet => sheet.Consistent).ThenBy(sheet => sheet.FirstName, StringComparer.CurrentCulture))
                Sheets.Add(sheet);
            IsEmpty = Sheets.Count == 0;
            var toFix = Sheets.Count(sheet => sheet.IsToFix);
            ToFixText = toFix switch { 0 => string.Empty, 1 => "1 journée à corriger", _ => $"{toFix} journées à corriger" };
        }

        protected override void ClearContent()
        {
            Sheets.Clear();
            IsEmpty = false;
            ToFixText = string.Empty;
        }

        [RelayCommand]
        private Task PreviousDay()
        {
            Day = Day.AddDays(-1);
            return LoadAsync();
        }

        [RelayCommand]
        private Task NextDay()
        {
            Day = Day.AddDays(1);
            return LoadAsync();
        }

        // Formulaire

        public List<string> KindLabels { get; } = TeamClockRules.KindLabels;

        public string ValidationLossWarning => TeamClockRules.ValidationLossWarning;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsFormOpen), nameof(ShowTime), nameof(ShowKind), nameof(FormTitle))]
        private ClockFormMode _mode;

        public bool IsFormOpen => Mode != ClockFormMode.None;

        public bool ShowTime => Mode is ClockFormMode.Correct or ClockFormMode.Missing;

        public bool ShowKind => Mode == ClockFormMode.Missing;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(FormTitle))]
        private string _formSubject = string.Empty;

        public string FormTitle => Mode switch
        {
            ClockFormMode.Correct => $"Corriger l'heure · {FormSubject}",
            ClockFormMode.Cancel => $"Annuler ce pointage · {FormSubject}",
            ClockFormMode.Missing => $"Ajouter un oubli · {FormSubject}",
            _ => string.Empty,
        };

        private ClockEvent? _event;
        private ClockSheetDay? _sheet;

        [ObservableProperty]
        private string? _timeText;

        [ObservableProperty]
        private int _kindIndex;

        [ObservableProperty]
        private string? _reason;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTimeError))]
        private string _timeError = string.Empty;

        public bool HasTimeError => TimeError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasReasonError))]
        private string _reasonError = string.Empty;

        public bool HasReasonError => ReasonError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasFormError))]
        private string _formError = string.Empty;

        public bool HasFormError => FormError.Length > 0;

        [RelayCommand]
        private void OpenCorrect(ClockEvent? clock) => Open(ClockFormMode.Correct, clock, null);

        [RelayCommand]
        private void OpenCancel(ClockEvent? clock) => Open(ClockFormMode.Cancel, clock, null);

        [RelayCommand]
        private void OpenMissing(ClockSheetDay? sheet) => Open(ClockFormMode.Missing, null, sheet);

        private void Open(ClockFormMode mode, ClockEvent? clock, ClockSheetDay? sheet)
        {
            if (IsReadOnly || IsActing || (clock == null && sheet == null) || clock is { CanEdit: false })
                return;

            _event = clock;
            _sheet = sheet ?? Sheets.FirstOrDefault(s => clock != null && s.Events.Contains(clock));
            FormSubject = clock != null ? $"{_sheet?.NameText ?? string.Empty}, {clock.KindText} {clock.TimeText}".TrimStart(',', ' ') : _sheet!.NameText;
            TimeText = clock?.Time ?? string.Empty;
            KindIndex = 0;
            Reason = string.Empty;
            SetErrors(new Dictionary<string, string>(), string.Empty);
            Mode = mode;
        }

        [RelayCommand]
        private void CloseForm()
        {
            if (!IsActing)
                Mode = ClockFormMode.None;
        }

        [RelayCommand]
        private async Task Submit()
        {
            if (!IsFormOpen || IsReadOnly || IsActing)
                return;

            var errors = new Dictionary<string, string>();
            var reasonError = TeamClockRules.ValidateReason(Reason);
            if (reasonError.Length > 0)
                errors["reason"] = reasonError;
            if (ShowTime && !TeamTime.IsTime(TimeText))
                errors["at"] = "Heure invalide : écrivez-la au format HH:MM.";
            SetErrors(errors, string.Empty);
            if (errors.Count > 0)
                return;

            var mode = Mode;
            var reason = Reason!.Trim();
            var day = _sheet?.Date ?? Day;
            var at = ShowTime ? TeamClockRules.At(day, TimeText!) : string.Empty;
            var clock = _event;
            var sheet = _sheet;
            var kind = TeamClockRules.Kinds[Math.Clamp(KindIndex, 0, TeamClockRules.Kinds.Length - 1)];

            await ActAsync(async () =>
            {
                switch (mode)
                {
                    case ClockFormMode.Correct:
                        await Service.CorrectClockAsync(clock!.Id, at, reason);
                        Mode = ClockFormMode.None;
                        return "Pointage corrigé.";
                    case ClockFormMode.Cancel:
                        await Service.CancelClockAsync(clock!.Id, reason);
                        Mode = ClockFormMode.None;
                        return "Pointage annulé.";
                    default:
                        await Service.AddMissingClockAsync(sheet!.MemberId, kind, at, reason);
                        Mode = ClockFormMode.None;
                        return "Oubli ajouté.";
                }
            }, "Pointages", exception =>
            {
                // 404 CLOCK_EVENT_NOT_FOUND : le formulaire se ferme ; le message suit, puis la relecture.
                if (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
                    Mode = ClockFormMode.None;
                return Task.FromResult(false);
            }, (fields, message) => SetErrors(fields, fields.Count == 0 ? message : string.Empty));
        }

        private void SetErrors(IReadOnlyDictionary<string, string> errors, string general)
        {
            TimeError = errors.TryGetValue("at", out var at) ? at : string.Empty;
            ReasonError = errors.TryGetValue("reason", out var reason) ? reason : string.Empty;
            var others = errors.Where(pair => pair.Key is not ("at" or "reason")).Select(pair => pair.Value).ToList();
            if (general.Length > 0)
                others.Insert(0, general);
            FormError = string.Join("\n", others);
        }
    }

    // ── Planning ──────────────────────────────────────────────────────────

    /// <summary>
    /// Écran « Planning » (vignette equipe.planning { week }) : les créneaux de la semaine, jour par jour ; statut et changements non
    /// publiés ; « Publier » avec la révision lue (0 si la semaine n'a jamais été publiée).
    /// </summary>
    public partial class TeamPlanningViewModel : TeamScreenViewModel
    {
        public const string PublishConfirm = "Le planning de la semaine sera publié et envoyé par courriel aux employés.";

        public TeamPlanningViewModel(ITeamScheduleService service, IDialogService dialogService) : base(service, dialogService)
        {
        }

        public ObservableCollection<PlanningDay> Days { get; } = new();

        /// <summary>Lundi demandé ; null : la semaine courante (« courante »).</summary>
        public DateTime? RequestedMonday { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasWeek), nameof(WeekTitle), nameof(StatusText), nameof(PendingText), nameof(HasPending), nameof(IsEmpty))]
        private PlanningWeek? _week;

        public bool HasWeek => Week?.WeekStart != null;

        public string WeekTitle => Week?.WeekStart is { } monday ? TeamTime.WeekTitle(monday) : string.Empty;

        public string StatusText => Week?.StatusText ?? string.Empty;

        public string PendingText => Week?.PendingText ?? string.Empty;

        public bool HasPending => Week?.HasPending == true;

        public bool IsEmpty => Week != null && Week.Shifts.Count == 0;

        public void SetWeek(string? week) => RequestedMonday = ParseDay(week) is { } day ? TeamTime.Monday(day) : null;

        protected override async Task ReadAsync()
        {
            var week = await Service.GetWeekAsync(RequestedMonday);
            Days.Clear();
            foreach (var day in week.Days())
                Days.Add(day);
            Week = week;
        }

        protected override void ClearContent()
        {
            Days.Clear();
            Week = null;
        }

        [RelayCommand]
        private Task PreviousWeek() => MoveAsync(-7);

        [RelayCommand]
        private Task NextWeek() => MoveAsync(7);

        private Task MoveAsync(int days)
        {
            var monday = Week?.WeekStart ?? RequestedMonday ?? TeamTime.Monday(Today());
            RequestedMonday = monday.AddDays(days);
            return LoadAsync();
        }

        [RelayCommand]
        private async Task Publish()
        {
            if (Week?.WeekStart is not { } weekStart || IsReadOnly || IsActing)
                return;

            IsActing = true;
            bool confirmed;
            try
            {
                confirmed = await Dialogs.ConfirmAsync("Publier le planning", PublishConfirm, "Publier", "Annuler");
            }
            finally
            {
                IsActing = false;
            }
            if (!confirmed)
                return;

            // Jamais « courante » : la semaine réellement lue, et sa révision (0 si jamais publiée).
            var revision = Week.PublishRevision;
            RequestedMonday = weekStart;
            await ActAsync(async () => await Service.PublishWeekAsync(weekStart, revision), "Planning");
        }
    }

    // ── Courriels du planning ─────────────────────────────────────────────

    /// <summary>
    /// Écran « Courriels du planning » (vignette equipe { week }) : le dernier envoi du planning à chaque membre ; « Renvoyer » sur un
    /// envoi en échec ou qui n'est plus à jour.
    /// </summary>
    public partial class TeamMailsViewModel : TeamScreenViewModel
    {
        public const string ResentText = "Courriel renvoyé.";

        public string NotPublishedText => PlanningMails.NotPublishedText;

        /// <summary>Semaine jamais publiée (revision 0, aucun membre) : « Semaine pas encore publiée ».</summary>
        [ObservableProperty]
        private bool _isNotPublished;

        public TeamMailsViewModel(ITeamScheduleService service, IDialogService dialogService) : base(service, dialogService)
        {
        }

        public ObservableCollection<PlanningMail> Members { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WeekTitle))]
        private DateTime _monday;

        public string WeekTitle => Monday == default ? string.Empty : TeamTime.WeekTitle(Monday);

        [ObservableProperty]
        private bool _isEmpty;

        public void SetWeek(string? week) => Monday = TeamTime.Monday(ParseDay(week) ?? Today());

        protected override async Task ReadAsync()
        {
            if (Monday == default)
                Monday = TeamTime.Monday(Today());
            var mails = await Service.GetMailsAsync(Monday);
            Members.Clear();
            foreach (var mail in mails.Members)
                Members.Add(mail);
            IsNotPublished = mails.IsNeverPublished;
            IsEmpty = Members.Count == 0 && !IsNotPublished;
        }

        protected override void ClearContent()
        {
            Members.Clear();
            IsEmpty = false;
            IsNotPublished = false;
        }

        [RelayCommand]
        private Task PreviousWeek()
        {
            Monday = Monday.AddDays(-7);
            return LoadAsync();
        }

        [RelayCommand]
        private Task NextWeek()
        {
            Monday = Monday.AddDays(7);
            return LoadAsync();
        }

        [RelayCommand]
        private async Task Resend(PlanningMail? mail)
        {
            if (mail == null || !mail.CanResend || IsReadOnly || IsActing)
                return;

            var monday = Monday;
            await ActAsync(async () =>
            {
                await Service.ResendMailAsync(mail.MemberId, monday);
                return ResentText;
            }, "Courriels du planning");
        }
    }
}
