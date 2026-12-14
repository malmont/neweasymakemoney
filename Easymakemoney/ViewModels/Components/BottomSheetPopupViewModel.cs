// Code antérieur aux annotations de nullité : avertissements coupés ici, sans effet sur l'exécution.
#nullable disable warnings

using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Components
{
    public partial class BottomSheetPopupViewModel : ObservableObject
    {

        private readonly SaveCommandUseCase _saveCommandUseCase;
        private readonly SaveProductUseCase _saveProductUseCase;
        private readonly SaveCollectionUseCase _saveCollectionUseCase;
        private readonly SaveProductvariantUseCase _saveProductvariantUseCase;

        private readonly SaveNoteDeFraisUseCase _saveNoteDeFraisUseCase;

        private readonly SaveFournisseurUseCase _saveFournisseurUseCase;

        private readonly SaveFraisDePortUseCase _saveFraisDePortUseCase;

        private readonly ListNewCollectionViewModel _collectionViewModel;

        private readonly ListNewProductViewModel _productViewModel;

        private readonly ListNewCommandViewModel _commandViewModel;
        
        private readonly ListNewProductsVariantViewModel _productVariantViewModel;

        private readonly ListNewNoteDeFraisViewModel _noteDeFraisViewModel;

        private readonly ListNewFournisseurViewModel _fournisseurViewModel;

        private readonly ListNewFraisDePortViewModel _fraisDePortViewModel;
        private readonly IDialogService _dialogService;
        private Popup _popup;
        public BottomSheetPopupViewModel(
        Popup popup = null,
        bool isCollectionForm = false,
        bool isCommandForm = false,
        CollectionFormModel collectionFormModel = null,
        CommandFormModel commandFormModel = null,
        bool isProductForm = false,
        bool isProductVariantForm = false,
        bool isNoteDeFraisForm = false,
        bool isFraisDePortForm = false,
        ProductFormModel productFormModel = null,
        SaveCollectionUseCase saveCollectionUseCase = null,
        SaveCommandUseCase saveCommandUseCase = null,
        SaveProductUseCase saveProductUseCase = null
        , ListNewCollectionViewModel collectionViewModel = null,
        ListNewCommandViewModel commandViewModel = null,
        ListNewProductViewModel productViewModel = null,
        ListNewProductsVariantViewModel productVariantViewModel = null,
        SaveProductvariantUseCase saveProductvariantUseCase = null,
        ProductVariantFormModel productVariantForm = null,
        NoteDeFraisForModel noteDeFraisForm = null,
        SaveNoteDeFraisUseCase saveNoteDeFraisUseCase = null,
        ListNewNoteDeFraisViewModel noteDeFraisViewModel = null,
        ListNewFournisseurViewModel fournisseurViewModel = null,
        SaveFournisseurUseCase saveFournisseurUseCase =null,
        FournisseurFormModel fournisseurForm = null,
        bool isFournisseurForm = false,
        ListNewFraisDePortViewModel fraisDePortViewModel = null,
        SaveFraisDePortUseCase saveFraisDePortUseCase = null,
        FraisDePortFormModel fraisDePortForm = null,
        IDialogService dialogService = null

        )
        {

            _fraisDePortViewModel = fraisDePortViewModel;
            _saveFraisDePortUseCase = saveFraisDePortUseCase;
            _fournisseurViewModel = fournisseurViewModel;
            FournisseurForm = fournisseurForm;
            IsFournisseurForm = isFournisseurForm;
            IsFraisDePortForm = isFraisDePortForm;
            NoteDeFraisForm = noteDeFraisForm;
            FraisDePortForm = fraisDePortForm;
            _saveNoteDeFraisUseCase = saveNoteDeFraisUseCase;
            _noteDeFraisViewModel = noteDeFraisViewModel;
            IsProductVariantForm = isProductVariantForm;
            ProductVariantForm=productVariantForm;
            _productVariantViewModel = productVariantViewModel;
            _saveProductvariantUseCase = saveProductvariantUseCase;
            _productViewModel = productViewModel;
            _commandViewModel = commandViewModel;
            _collectionViewModel = collectionViewModel;
            _saveCollectionUseCase = saveCollectionUseCase;
            _saveCommandUseCase = saveCommandUseCase;
            _saveProductUseCase = saveProductUseCase;
            _dialogService = dialogService;
            _popup = popup;
            IsCollectionForm = isCollectionForm;
            CollectionForm = collectionFormModel;
            IsCommandForm = isCommandForm;
            IsNoteDeFraisForm = isNoteDeFraisForm;
            CommandForm = commandFormModel;
            IsProductForm = isProductForm;
            ProductForm = productFormModel;
            ClosePopupAsync = () => _popup?.CloseAsync() ?? Task.CompletedTask;
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            CancelCommand = new AsyncRelayCommand(CancelAsync);
            _saveFournisseurUseCase = saveFournisseurUseCase;

            // Budget du plan des Prévisions : lu à part, il ne retarde jamais l'ouverture du formulaire.
            if (isCommandForm && commandFormModel != null)
                _ = commandFormModel.LoadBudgetHintAsync();
            else if (isNoteDeFraisForm && noteDeFraisForm != null)
                _ = noteDeFraisForm.LoadBudgetHintAsync();
            else if (isFraisDePortForm && fraisDePortForm != null)
                _ = fraisDePortForm.LoadBudgetHintAsync();
        }

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }

        private bool _isCollectionForm;
        public bool IsCollectionForm
        {
            get => _isCollectionForm;
            set => SetProperty(ref _isCollectionForm, value);
        }

        private bool _isProductVariantForm;
        public bool IsProductVariantForm
        {
            get => _isProductVariantForm;
            set => SetProperty(ref _isProductVariantForm, value);
        }

        private bool _isCommandForm;
        public bool IsCommandForm
        {
            get => _isCommandForm;
            set => SetProperty(ref _isCommandForm, value);
        }

        private bool _isProductForm; // Ajouté pour les produits
        public bool IsProductForm
        {
            get => _isProductForm;
            set => SetProperty(ref _isProductForm, value);
        }
        
        private bool _isNoteDeFraisForm;
        public bool IsNoteDeFraisForm
        {
            get => _isNoteDeFraisForm;
            set => SetProperty(ref _isNoteDeFraisForm, value);
        }

        private bool _isFournisseurForm;
        public bool IsFournisseurForm
        {
            get => _isFournisseurForm;
            set => SetProperty(ref _isFournisseurForm, value);
        }
        
        private bool _isFraisDePortForm;
        public bool IsFraisDePortForm
        {
            get => _isFraisDePortForm;
            set => SetProperty(ref _isFraisDePortForm, value);
        }


        public CollectionFormModel CollectionForm { get; }

        public FournisseurFormModel FournisseurForm { get; }

        public CommandFormModel CommandForm { get; }

        public ProductFormModel ProductForm { get; }

        public ProductVariantFormModel ProductVariantForm { get; }

        public NoteDeFraisForModel NoteDeFraisForm { get; }

        public FraisDePortFormModel FraisDePortForm { get; }

        public void SetPopupInstance(Popup popup) // Ajouter cette méthode pour recevoir l'instance du popup
        {
            _popup = popup;
        }
        private async Task SaveAsync()
        {
            try
            {
                if (IsCollectionForm)
                {
                    var result = await _saveCollectionUseCase.ExecuteAsync(CollectionForm);
                    if (result) await _collectionViewModel.GetListCollectionAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement de la période a échoué : réessayez.");
                }
                else if (IsCommandForm)
                {
                    var result = await _saveCommandUseCase.ExecuteAsync(CommandForm, _commandViewModel.CollectionId);
                    if (result) await _commandViewModel.GetListCommandAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement de la commande a échoué : réessayez.");
                }
                else if (IsProductForm)
                {
                    var result = await _saveProductUseCase.ExecuteAsync(ProductForm, _productViewModel.CommandId);
                    if (result) await _productViewModel.GetListProductAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement de l'article a échoué : réessayez.");
                }
                else if (IsProductVariantForm)
                {
                    var result = await _saveProductvariantUseCase.ExecuteAsync(ProductVariantForm, _productVariantViewModel.ProductId);
                    if (result) await _productVariantViewModel.GetlistProductVariantAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement de la variante a échoué : réessayez.");
                }else if (IsNoteDeFraisForm)
                {
                    var result = await _saveNoteDeFraisUseCase.ExecuteAsync(NoteDeFraisForm, _noteDeFraisViewModel.CollectionId);
                    if (result) await _noteDeFraisViewModel.GetListNoteDeFraisAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement de la note de frais a échoué : réessayez.");
                }else if (IsFournisseurForm)
                {
                    var result = await _saveFournisseurUseCase.ExecuteAsync(FournisseurForm);
                    if (result) await _fournisseurViewModel.GetListFournisseursAsync();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement du fournisseur a échoué : réessayez.");
                }else if (IsFraisDePortForm)
                {
                    var result = await _saveFraisDePortUseCase.ExecuteAsync(FraisDePortForm, _fraisDePortViewModel.CommandId);
                    if (result) await _fraisDePortViewModel.GetListFraisDePort();
                    if (!result) throw new Easymakemoney.Services.Dialog.UserMessageException("L'enregistrement du frais de port a échoué : réessayez.");
                }

                await ClosePopupAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                if (_dialogService != null)
                {
                    await _dialogService.ShowErrorAsync(ex);
                }
                else
                {
                    await Easymakemoney.Utilities.AppDialogs.InfoAsync("Erreur", "Une erreur est survenue, réessayez.");
                }
            }
        }
        private Task CancelAsync() => ClosePopupAsync();

        /// <summary>Fermeture de la fenêtre (point d'entrée des tests) : après un succès ou une annulation, jamais après un échec.</summary>
        public Func<Task> ClosePopupAsync { get; set; }
    }
}
