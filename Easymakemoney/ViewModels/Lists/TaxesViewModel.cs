using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Impôts et taxes » (lot FIS-5b mobile), en lecture seule : l'estimation de l'impôt sur les bénéfices de l'exercice
    /// (projection, à ce jour, taux réduit tel que le serveur l'applique, échéance du solde ou « inconnue »), puis le tableau des
    /// trois estimations sans total. Gérant seul : un refus (403 MODE_FORBIDDEN pour le directeur d'un groupe entré ou l'agence)
    /// efface tout chiffre et dit « réservé au gérant ». Aucune écriture, rien n'est gardé hors ligne.
    /// </summary>
    public partial class TaxesViewModel : BaseViewModel
    {
        private readonly ITaxService _service;
        private readonly IDialogService _dialogService;

        public TaxesViewModel(ITaxService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasBoard), nameof(Corporate), nameof(HasCorporate))]
        private TaxesBoard? _board;

        public bool HasBoard => Board != null;

        public CorporateTaxEstimate? Corporate => Board?.corporateTax;

        public bool HasCorporate => Corporate != null;

        /// <summary>Les cartes du tableau, dans l'ordre du serveur ; jamais de ligne de total.</summary>
        public ObservableCollection<TaxBoardItem> Rows { get; } = new();

        public ObservableCollection<string> CorporateNotComputed { get; } = new();

        public ObservableCollection<string> CorporateNotes { get; } = new();

        public ObservableCollection<string> BoardCaveats { get; } = new();

        /// <summary>Texte à la place des chiffres (hors connexion, réservé au gérant) ; vide quand l'écran s'affiche.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                var board = await _service.GetTaxesBoardAsync();
                Fill(Rows, board.Rows);
                Fill(CorporateNotComputed, board.corporateTax?.NotComputedTexts);
                Fill(CorporateNotes, board.corporateTax?.NoteTexts);
                Fill(BoardCaveats, board.CaveatTexts);
                Notice = string.Empty;
                Board = board;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(TaxTexts.OfflineText);
            }
            catch (ApiException ex) when (ex.ApiError.Code == ModuleInactiveInfo.Code)
            {
                // Module de gestion non accordé : l'écran d'activation s'ouvre de lui-même (ModuleGateHandler).
                Clear(string.Empty);
            }
            catch (ApiException ex) when (IsManagerOnlyRefusal(ex))
            {
                Clear(TaxTexts.ManagerOnly);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                Clear(string.Empty);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>403 (directeur d'un groupe entré, agence, commis) : réservé au gérant, sans chiffre ; le module coupé est à part.</summary>
        public static bool IsManagerOnlyRefusal(ApiException exception) =>
            exception.ApiError.Code != ModuleInactiveInfo.Code
            && (exception.StatusCode == HttpStatusCode.Forbidden || exception.ApiError.Code == "MODE_FORBIDDEN");

        private void Clear(string notice)
        {
            Rows.Clear();
            CorporateNotComputed.Clear();
            CorporateNotes.Clear();
            BoardCaveats.Clear();
            Board = null;
            Notice = notice;
        }

        private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T>? values)
        {
            target.Clear();
            foreach (var value in values ?? Enumerable.Empty<T>())
                target.Add(value);
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();
    }
}
