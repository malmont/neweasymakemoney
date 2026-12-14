// Code antérieur aux annotations de nullité : avertissements coupés ici, sans effet sur l'exécution.
#nullable disable warnings
namespace Easymakemoney.ViewModels.FormModels
{
    public class NoteDeFraisForModel : ObservableObject
    {
        private string _name;
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        private string _description;
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        private double? _montant;
        public double? Montant
        {
            get => _montant;
            set { _montant = value; OnPropertyChanged(nameof(Montant)); }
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

        /// <summary>
        /// Budget « notes de frais » (poste other) du plan des Prévisions pour la période de la date. Le formulaire ne connaît
        /// pas de voyage : le poste trip n'est donc jamais demandé ici. Pas de champ budget : étiquette seule.
        /// </summary>
        public PrevBudgetHintViewModel BudgetHint { get; }

        /// <summary>Lecture de l'étiquette à l'ouverture du formulaire, sans l'attendre.</summary>
        public Task LoadBudgetHintAsync() => BudgetHint.LoadAsync(Date);

        public  ObservableCollection<TypeNoteDeFrais> TypeNoteDeFraisSelected { get; set; } = new ObservableCollection<TypeNoteDeFrais>();
        private TypeNoteDeFrais _selectedTypeNoteDeFrais;
        public TypeNoteDeFrais SelectedTypeNoteDeFrais
        {
            get => _selectedTypeNoteDeFrais;
            set { _selectedTypeNoteDeFrais = value; OnPropertyChanged(nameof(SelectedTypeNoteDeFrais)); }
        }

        private readonly GestListTypeNoteDeFraisUseCase _getListTypeNoteDeFraisUseCase;

        public NoteDeFraisForModel(GestListTypeNoteDeFraisUseCase getListTypeNoteDeFraisUseCase, IPrevService prevService = null)
        {
            BudgetHint = new PrevBudgetHintViewModel(prevService, PrevBudgetTypes.Other);
            Date = DateTime.Today; 
            _getListTypeNoteDeFraisUseCase = getListTypeNoteDeFraisUseCase;
            _ = LoadTypeNoteDeFraisAsync();
        }
        public async Task LoadTypeNoteDeFraisAsync()
        {
            try
            {
                var typeNoteDeFrais = await _getListTypeNoteDeFraisUseCase.ExecuteAsync();
                TypeNoteDeFraisSelected.Clear();
                foreach (var type in typeNoteDeFrais)
                {
                    TypeNoteDeFraisSelected.Add(type);
                }
            }
            catch (Exception ex)
            {
                await Easymakemoney.Utilities.FormLoadNotice.ReportAsync("LoadTypeNoteDeFrais", ex);
            }
        }

    }
  
        
}