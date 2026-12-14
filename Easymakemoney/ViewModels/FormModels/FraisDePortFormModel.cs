// Code antérieur aux annotations de nullité : avertissements coupés ici, sans effet sur l'exécution.
#nullable disable warnings


namespace Easymakemoney.ViewModels.FormModels
{
   public class FraisDePortFormModel:ObservableObject
   {
       private string _name;
       public string Name
       {
           get => _name;
           set { _name = value; OnPropertyChanged(nameof(Name)); }
       }


        private double? _prix;
        public double? Prix
        {
            get => _prix;
            set { _prix = value; OnPropertyChanged(nameof(Prix)); }
        }


       private string _facture;
         public string Facture
         {
              get => _facture;
              set { _facture = value; OnPropertyChanged(nameof(Facture)); }
         }

       private string _tracknumber;
         public string Tracknumber
         {
              get => _tracknumber;
              set { _tracknumber = value; OnPropertyChanged(nameof(Tracknumber)); }
         }

       private string _image;
            public string Image
            {
                get => _image;
                set { _image = value; OnPropertyChanged(nameof(Image)); }
            }

      public ObservableCollection<Transporteur> Transporteurs { get; set; } = new ObservableCollection<Transporteur>();
          
            private Transporteur _selectedTransporteur;
            public Transporteur SelectedTransporteur
            {
                get => _selectedTransporteur;
                set { _selectedTransporteur = value; OnPropertyChanged(nameof(SelectedTransporteur)); }
            }
    
            private readonly GetListTransporteurUseCase _getListTransporteurUseCase;

            /// <summary>
            /// Budget « port » du plan des Prévisions. Le formulaire n'a pas de date : la période est celle d'aujourd'hui.
            /// Pas de champ budget : étiquette seule.
            /// </summary>
            public PrevBudgetHintViewModel BudgetHint { get; }

            /// <summary>Lecture de l'étiquette à l'ouverture du formulaire, sans l'attendre.</summary>
            public Task LoadBudgetHintAsync() => BudgetHint.LoadAsync(DateTime.Today);
    
            public FraisDePortFormModel(GetListTransporteurUseCase getListTransporteurUseCase, IPrevService prevService = null)
            {
                _getListTransporteurUseCase = getListTransporteurUseCase;
                BudgetHint = new PrevBudgetHintViewModel(prevService, PrevBudgetTypes.Shipping);
                LoadTransporteur();
            }
    
            private async void LoadTransporteur()
            {
                try
                {
                    var transporteurs = await _getListTransporteurUseCase.ExecuteAsync();
                    Transporteurs.Clear();
                    foreach (var transporteur in transporteurs)
                    {
                        Transporteurs.Add(transporteur);
                    }
                }
                catch (Exception ex)
                {
                    _ = Easymakemoney.Utilities.FormLoadNotice.ReportAsync("LoadTransporteur", ex);
                }
            }
   }
}