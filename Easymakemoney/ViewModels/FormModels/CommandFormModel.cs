// Code antérieur aux annotations de nullité : avertissements coupés ici, sans effet sur l'exécution.
#nullable disable warnings
namespace Easymakemoney.ViewModels.FormModels
{
    public class CommandFormModel : ObservableObject
    {
        private double? _budget;
        public double? Budget
        {
            get => _budget;
            set
            {
                _budget = value;
                _budgetText = value?.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
                OnPropertyChanged(nameof(Budget));
                OnPropertyChanged(nameof(BudgetText));
                UpdateEnteredBudget();
            }
        }

        /// <summary>
        /// Champ du budget : texte, pour que la virgule reste saisissable (« 12,50 ») et que « Utiliser le reste » puisse le remplir.
        /// </summary>
        private string _budgetText = string.Empty;
        public string BudgetText
        {
            get => _budgetText;
            set
            {
                _budgetText = value ?? string.Empty;
                _budget = Easymakemoney.Converters.DecimalInputConverter.Parse(value);
                OnPropertyChanged(nameof(BudgetText));
                OnPropertyChanged(nameof(Budget));
                UpdateEnteredBudget();
            }
        }

        private DateTime _date;
        public DateTime Date
        {
            get => _date;
            set
            {
                _date = value;
                OnPropertyChanged(nameof(Date));
                _ = BudgetHint.ReloadForDateAsync(value);
            }
        }

        /// <summary>Budget « achats » du plan des Prévisions pour la période de la date.</summary>
        public PrevBudgetHintViewModel BudgetHint { get; }

        /// <summary>Lecture de l'étiquette à l'ouverture du formulaire, sans l'attendre.</summary>
        public Task LoadBudgetHintAsync() => BudgetHint.LoadAsync(Date);

        private void UpdateEnteredBudget() =>
            BudgetHint.EnteredCents = _budget.HasValue ? Utilities.MoneyHelper.ToCents(_budget) : null;

        private string _name;
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        private string _photo;
        public string Photo
        {
            get => _photo;
            set { _photo = value; OnPropertyChanged(nameof(Photo)); }
        }


        public ObservableCollection<ListFournisseur> Fournisseurs { get; set; } = new ObservableCollection<ListFournisseur>();
        private ListFournisseur _selectedFournisseurs;
        public ListFournisseur SelectedFournisseurs
        {
            get => _selectedFournisseurs;
            set
            {
                _selectedFournisseurs = value;
                OnPropertyChanged(nameof(SelectedFournisseurs));
                OnPropertyChanged(nameof(NeedsExchangeRate));
                OnPropertyChanged(nameof(BudgetLabel));
                OnPropertyChanged(nameof(ExchangeRateLabel));
                BudgetHint.IsForeign = NeedsExchangeRate;
            }
        }

        private double? _exchangeRate;
        public double? ExchangeRate
        {
            get => _exchangeRate;
            set
            {
                _exchangeRate = value;
                OnPropertyChanged(nameof(ExchangeRate));
                BudgetHint.ExchangeRate = value;
            }
        }

        private string? PurchaseCurrency => SelectedFournisseurs?.purchaseCurrency;

        /// <summary>Un fournisseur dans une autre devise que le site demande un taux.</summary>
        public bool NeedsExchangeRate => !string.IsNullOrEmpty(PurchaseCurrency)
            && !string.Equals(PurchaseCurrency, Utilities.SiteCurrency.CurrentCurrency, StringComparison.OrdinalIgnoreCase);

        public string BudgetLabel => NeedsExchangeRate ? $"Budget ({PurchaseCurrency})" : "Budget";

        public string ExchangeRateLabel => NeedsExchangeRate
            ? $"Taux : 1 {PurchaseCurrency} en {Utilities.SiteCurrency.CurrentCurrency ?? "devise du site"}"
            : string.Empty;

        private readonly GetListFournisseursUseCase _getListFournisseursUseCase;

        public CommandFormModel(GetListFournisseursUseCase getListFournisseursUseCase, IPrevService prevService = null)
        {
            _getListFournisseursUseCase = getListFournisseursUseCase;
            BudgetHint = new PrevBudgetHintViewModel(prevService, PrevBudgetTypes.Purchases)
            {
                CanUseRemaining = true,
                ApplyRemaining = cents => Budget = (double)(cents / 100m),
            };
            Date = DateTime.Today;
            LoadTransporteurs();
        }

        private async void LoadTransporteurs()
        {
            try
            {
                var fournisseurs = await _getListFournisseursUseCase.ExecuteAsync();
                Fournisseurs.Clear();
                foreach (var fournisseur in fournisseurs)
                {
                    Fournisseurs.Add(fournisseur);
                }
            }
            catch (Exception ex)
            {
                _ = Easymakemoney.Utilities.FormLoadNotice.ReportAsync("LoadTransporteurs", ex);
            }
        }
    }
}
