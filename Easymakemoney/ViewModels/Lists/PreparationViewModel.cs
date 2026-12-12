using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Préparer une période » : raccourci vers les Prévisions. Le serveur donne la période, les entrées (début, mois,
    /// méthode des ventes) et la méthode conseillée ; l'écran ouvre aussitôt « Me faire proposer des budgets » avec ces
    /// entrées déjà remplies. Rien ne s'écrit ici : le plan se choisit et se confirme dans les budgets proposés.
    /// </summary>
    public partial class PreparationViewModel : BaseViewModel
    {
        private readonly IPreparationService _service;
        private readonly IPeriodService _periodService;
        private readonly IDialogService _dialogService;
        private bool _opened;

        public PreparationViewModel(IPreparationService service, IPeriodService periodService, IDialogService dialogService)
        {
            _service = service;
            _periodService = periodService;
            _dialogService = dialogService;
        }

        /// <summary>Période demandée (codes d'écran « preparation », « periode.preparation ») ; 0 = la période en cours.</summary>
        public int PeriodId { get; set; }

        /// <summary>Navigation avec des objets en paramètres (point d'entrée des tests).</summary>
        public Func<string, IDictionary<string, object>, Task> NavigateWithAsync { get; set; } =
            (route, parameters) => Shell.Current?.GoToAsync(route, parameters) ?? Task.CompletedTask;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasInputs))]
        private PrevProposalInputs? _inputs;

        public bool HasInputs => Inputs != null;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasRefusal))]
        private string _refusalText = string.Empty;

        public bool HasRefusal => RefusalText.Length > 0;

        /// <summary>À l'ouverture : lit le raccourci, puis ouvre une seule fois les budgets proposés (au retour, l'écran reste).</summary>
        public async Task StartAsync()
        {
            if (Inputs == null)
                await LoadAsync();

            if (Inputs != null && !_opened)
            {
                _opened = true;
                await OpenProposalsAsync();
            }
        }

        private async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            RefusalText = string.Empty;
            try
            {
                var periodId = PeriodId > 0 ? PeriodId : (await _periodService.GetCurrentPeriodAsync())?.id ?? 0;
                if (periodId <= 0)
                {
                    RefusalText = PrevRules.ReasonText("NO_PERIOD");
                    return;
                }

                var shortcut = await _service.GetShortcutAsync(periodId);
                Inputs = PreparationRules.ToInputs(shortcut);
                if (Inputs == null)
                    RefusalText = "Le serveur n'a pas pu préparer cette période. Ouvrez « Mon plan » pour demander des budgets.";
            }
            catch (ApiException ex) when (PreparationRules.RefusalText(ex.ApiError.Code) is { } text)
            {
                RefusalText = text;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>« Me faire proposer des budgets » avec les entrées du raccourci.</summary>
        [RelayCommand]
        private Task OpenProposals() => OpenProposalsAsync();

        private Task OpenProposalsAsync() => Inputs is { } inputs
            ? NavigateWithAsync(nameof(PrevProposalsPage), new Dictionary<string, object> { ["Inputs"] = inputs })
            : Task.CompletedTask;
    }
}
