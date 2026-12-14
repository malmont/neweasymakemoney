namespace Easymakemoney.ViewModels.Components
{
    /// <summary>
    /// Étiquette « Budget … prévu pour … » d'une dépense (commande, note de frais, frais de port, campagne), lue à part
    /// (GET gestion/prev/budget) : elle ne retarde jamais l'écran, et toute erreur (403 compris) ou l'absence de plan la cache
    /// sans message. L'écran hôte donne le budget saisi (<see cref="EnteredCents"/>), sa devise et son taux ; « Utiliser le reste »
    /// lui rend un montant en cents par <see cref="ApplyRemaining"/>, seulement quand le gérant appuie.
    /// </summary>
    public partial class PrevBudgetHintViewModel : ObservableObject
    {
        public const string MissingRateNotice = "Saisissez d'abord le taux de change.";

        private readonly IPrevService? _prevService;
        private int _version;
        private int? _orderId;

        public PrevBudgetHintViewModel(IPrevService? prevService, string type)
        {
            _prevService = prevService;
            Type = type;
        }

        /// <summary>Poste demandé (voir <see cref="PrevBudgetTypes"/>).</summary>
        public string Type { get; }

        /// <summary>Vrai après la première lecture : un changement de date relit alors l'étiquette.</summary>
        public bool IsStarted { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsVisible))]
        [NotifyPropertyChangedFor(nameof(Text))]
        [NotifyPropertyChangedFor(nameof(IsWarning))]
        [NotifyPropertyChangedFor(nameof(ShowUseRemaining))]
        [NotifyPropertyChangedFor(nameof(EnteredOverText))]
        [NotifyPropertyChangedFor(nameof(HasEnteredOver))]
        private PrevBudgetLine? plan;

        public bool IsVisible => Plan != null;
        public string Text => Plan?.Text ?? string.Empty;
        public bool IsWarning => Plan?.IsWarning == true;

        /// <summary>Budget saisi, en cents de sa devise ; null : rien de saisi.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EnteredOverText))]
        [NotifyPropertyChangedFor(nameof(HasEnteredOver))]
        private long? enteredCents;

        /// <summary>Le budget saisi est dans une autre devise que celle du site.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EnteredOverText))]
        [NotifyPropertyChangedFor(nameof(HasEnteredOver))]
        private bool isForeign;

        /// <summary>Taux saisi : 1 unité de la devise du budget en devise du site.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EnteredOverText))]
        [NotifyPropertyChangedFor(nameof(HasEnteredOver))]
        private double? exchangeRate;

        /// <summary>Seulement là où il y a un champ budget à remplir.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowUseRemaining))]
        private bool canUseRemaining;

        public bool ShowUseRemaining => CanUseRemaining && Plan != null;

        public string EnteredOverText => Plan?.EnteredOverText(EnteredCents, IsForeign, ExchangeRate) ?? string.Empty;
        public bool HasEnteredOver => EnteredOverText.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string? notice;

        public bool HasNotice => !string.IsNullOrEmpty(Notice);

        /// <summary>Reçoit le montant choisi par « Utiliser le reste », en cents de la devise du budget.</summary>
        public Action<long>? ApplyRemaining { get; set; }

        partial void OnExchangeRateChanged(double? value) => Notice = null;
        partial void OnIsForeignChanged(bool value) => Notice = null;

        [RelayCommand]
        private void UseRemaining()
        {
            if (Plan == null)
                return;

            if (Plan.UseRemainingCents(IsForeign, ExchangeRate) is not { } cents)
            {
                Notice = MissingRateNotice;
                return;
            }

            Notice = null;
            ApplyRemaining?.Invoke(cents);
        }

        /// <summary>
        /// Lit le budget de la période de <paramref name="date"/>. Une réponse dépassée par une lecture plus récente est ignorée ;
        /// une erreur cache l'étiquette, sans message.
        /// </summary>
        public async Task LoadAsync(DateTime date, int? orderId = null)
        {
            IsStarted = true;
            _orderId = orderId;
            var version = ++_version;
            if (_prevService == null)
            {
                Plan = null;
                return;
            }

            PrevBudgetLine? line = null;
            try
            {
                line = (await _prevService.GetBudgetAsync(date.Date, Type, orderId))?.plan;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }

            if (version == _version)
                Plan = line;
        }

        /// <summary>Date changée dans le formulaire : relit l'étiquette si elle a déjà été lue.</summary>
        public Task ReloadForDateAsync(DateTime date) => IsStarted ? LoadAsync(date, _orderId) : Task.CompletedTask;

        /// <summary>Cache l'étiquette et oublie une lecture en cours.</summary>
        public void Clear()
        {
            _version++;
            Plan = null;
            Notice = null;
        }
    }
}
