using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Helpers;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

// Collection par useravec recherche
// antiduplication sur nom+anime , ID
public partial class CollectionViewModel : ViewModelBase
{
    private static readonly HttpClient _imageHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private readonly SerialPortService _serial;
    private readonly JsonServices _json;
    private readonly string _username;
    private CsvServices? _csv;
    private readonly DialogService _dialog = new();

    private readonly List<AnimeCharacter> _all = new(); // liste complete en memoire
    private CancellationTokenSource? _imageCts;

    [ObservableProperty] private ObservableCollection<AnimeCharacter> _characters = new();
    [ObservableProperty] private AnimeCharacter? _selectedCharacter;
    [ObservableProperty] private Bitmap? _selectedImageBitmap;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _collectionStatus = "Aucune donnee chargee";
    [ObservableProperty] private bool _isBusy;

    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private string _editName = string.Empty;
    [ObservableProperty] private string _editAnimeName = string.Empty;
    [ObservableProperty] private string _editGroup = "Shonen";
    [ObservableProperty] private string _editDescription = string.Empty;
    [ObservableProperty] private string _editImageUrl = string.Empty;
    [ObservableProperty] private int _editRating = 3;

    public string[] Groups { get; } = { "Shonen", "Seinen", "Shojo", "Isekai", "Mecha", "Autre" };
    public int[] Ratings { get; } = { 1, 2, 3, 4, 5 };

    // controle de visibilite des panneaux centre
    public bool IsShowingDetails => SelectedCharacter is not null && !IsEditMode;
    public bool IsShowingEmpty => SelectedCharacter is null && !IsEditMode;

    partial void OnIsEditModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsShowingDetails));
        OnPropertyChanged(nameof(IsShowingEmpty));
    }

    // Selection des colonnes pour l'export CSV.
    [ObservableProperty] private bool _exportId = true;
    [ObservableProperty] private bool _exportName = true;
    [ObservableProperty] private bool _exportAnimeName = true;
    [ObservableProperty] private bool _exportGroup = true;
    [ObservableProperty] private bool _exportRating = true;
    [ObservableProperty] private bool _exportDescription = false;
    [ObservableProperty] private bool _exportIsFavorite = false;
    [ObservableProperty] private bool _exportImageUrl = false;

    public int Count => _all.Count;

    public CollectionViewModel(SerialPortService serial, JsonServices json, string username)
    {
        _serial = serial;
        _json = json;
        _username = username;
    }

    // TopLevel requis par le file picker Avalonia, injecte depuis le code-behind apres le rendu.
    public void AttachFilePicker(TopLevel topLevel)
    {
        _csv = new CsvServices(topLevel);
    }

    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            var result = await _json.LoadAsync(_username);

            if (!result.ServerReachable)
            {
                CollectionStatus = $"Serveur injoignable - {result.ErrorMessage}";
                LoadStarterPackIfMatt();
                RefreshFiltered();
                return;
            }

            if (result.DataCorrupted)
            {
                CollectionStatus = $"Fichier de collection corrompu : {result.ErrorMessage}";
                RefreshFiltered();
                return;
            }

            _all.Clear();
            _all.AddRange(result.Characters);

            if (_all.Count == 0) LoadStarterPackIfMatt();

            RefreshFiltered();
            CollectionStatus = result.FileExists
                ? $"{_all.Count} personnage(s) charge(s)"
                : $"Premiere connexion : collection vierge ({_all.Count} echantillon(s))";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(Count));
        }
    }

    public async Task AddCharacterAsync(AnimeCharacter candidate)
    {
        if (Contains(candidate))
        {
            CollectionStatus = $"'{candidate.Name}' existe deja, ajout ignore";
            return;
        }

        candidate.ID = CsvServices.NormalizeId(candidate.ID);
        _all.Add(candidate);
        RefreshFiltered();
        OnPropertyChanged(nameof(Count));
        await SaveSilentAsync();
        CollectionStatus = $"{candidate.Name} ajoute ({_all.Count} personnages)";
    }

    [RelayCommand]
    private async Task DeleteCharacter()
    {
        if (SelectedCharacter is null)
        {
            await _dialog.ShowWarningAsync("Aucun personnage selectionne.");
            return;
        }
        var name = SelectedCharacter.Name;
        _all.Remove(SelectedCharacter);
        SelectedCharacter = null;
        RefreshFiltered();
        OnPropertyChanged(nameof(Count));
        await SaveSilentAsync();
        CollectionStatus = $"{name} supprime";
        await _dialog.ShowSuccessAsync($"\"{name}\" a ete supprime de ta collection.");
    }

    partial void OnSelectedCharacterChanged(AnimeCharacter? value)
    {
        IsEditMode = false;
        OnPropertyChanged(nameof(IsShowingDetails));
        OnPropertyChanged(nameof(IsShowingEmpty));
        SelectedImageBitmap = null;
        _imageCts?.Cancel();
        if (value is null || string.IsNullOrWhiteSpace(value.ImageUrl)) return;
        _imageCts = new CancellationTokenSource();
        _ = LoadImageAsync(value.ImageUrl, _imageCts.Token);
    }

    private async Task LoadImageAsync(string url, CancellationToken ct)
    {
        try
        {
            Bitmap? bmp = null;
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                var bytes = await _imageHttp.GetByteArrayAsync(url, ct);
                if (ct.IsCancellationRequested) return;
                using var ms = new MemoryStream(bytes);
                bmp = new Bitmap(ms);
            }
            else if (await Task.Run(() => File.Exists(url), ct))
            {
                bmp = await Task.Run(() => new Bitmap(url), ct);
            }
            if (!ct.IsCancellationRequested)
                SelectedImageBitmap = bmp;
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    [RelayCommand]
    private void StartEdit()
    {
        if (SelectedCharacter is null) return;
        EditName = SelectedCharacter.Name;
        EditAnimeName = SelectedCharacter.AnimeName;
        EditGroup = SelectedCharacter.Group;
        EditDescription = SelectedCharacter.Description;
        EditImageUrl = SelectedCharacter.ImageUrl;
        EditRating = SelectedCharacter.Rating;
        IsEditMode = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditMode = false;
    }

    [RelayCommand]
    private async Task SaveEdit()
    {
        if (SelectedCharacter is null) return;
        if (string.IsNullOrWhiteSpace(EditName) || string.IsNullOrWhiteSpace(EditAnimeName))
        {
            await _dialog.ShowWarningAsync("Le nom du personnage et le nom de l'anime sont obligatoires.");
            return;
        }

        SelectedCharacter.Name = EditName.Trim();
        SelectedCharacter.AnimeName = EditAnimeName.Trim();
        SelectedCharacter.Group = EditGroup;
        SelectedCharacter.Description = EditDescription.Trim();
        SelectedCharacter.ImageUrl = EditImageUrl.Trim();
        SelectedCharacter.Rating = EditRating;

        IsEditMode = false;

        var saved = SelectedCharacter;
        RefreshFiltered();
        SelectedCharacter = Characters.FirstOrDefault(c =>
            c.Name.Equals(saved.Name, StringComparison.Ordinal) &&
            c.AnimeName.Equals(saved.AnimeName, StringComparison.Ordinal));

        await SaveSilentAsync();
        CollectionStatus = $"{saved.Name} modifie";
        await _dialog.ShowSuccessAsync($"\"{saved.Name}\" a ete modifie avec succes.");
    }

    [RelayCommand]
    private async Task ToggleFavorite()
    {
        if (SelectedCharacter is null) return;
        SelectedCharacter.IsFavorite = !SelectedCharacter.IsFavorite;
        var saved = SelectedCharacter;
        RefreshFiltered();
        SelectedCharacter = Characters.FirstOrDefault(c => ReferenceEquals(c, saved));
        await SaveSilentAsync();
    }

    [RelayCommand]
    private void Search() => RefreshFiltered();

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
        RefreshFiltered();
    }

    [RelayCommand]
    private async Task ReloadFromServer()
    {
        CollectionStatus = "Rechargement en cours...";
        await InitializeAsync();
        await _dialog.ShowSuccessAsync($"Collection rechargee depuis le serveur.\n{_all.Count} personnage(s) en memoire.");
    }

    [RelayCommand]
    private async Task SaveToServer()
    {
        IsBusy = true;
        try
        {
            var result = await _json.SaveAsync(_username, _all);
            if (result.Success)
            {
                CollectionStatus = $"Collection sauvegardee ({_all.Count} personnages)";
                await _dialog.ShowSuccessAsync($"Collection sauvegardee sur le serveur.\n{_all.Count} personnage(s) enregistre(s).");
            }
            else
            {
                CollectionStatus = $"Erreur sauvegarde : {result.ErrorMessage}";
                await _dialog.ShowErrorAsync($"La sauvegarde a echoue.\n{result.ErrorMessage}");
            }
        }
        finally { IsBusy = false; }
    }

    // sauvegarde silencieuse apres chaque modification
    private async Task SaveSilentAsync()
    {
        var result = await _json.SaveAsync(_username, _all);
        if (!result.Success)
        {
            CollectionStatus = $"Sauvegarde echouee : {result.ErrorMessage}";
            await _dialog.ShowErrorAsync($"Sauvegarde automatique echouee.\n{result.ErrorMessage}");
        }
    }

    [RelayCommand]
    private async Task ExportCsv()
    {
        if (_csv is null)
        {
            await _dialog.ShowErrorAsync("Le service de fichiers n'est pas encore pret. Reessayez dans un instant.");
            return;
        }

        var columns = SelectedExportColumns();
        if (columns.Count == 0)
        {
            await _dialog.ShowWarningAsync("Selectionnez au moins une colonne a exporter.");
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _csv.SaveAsync(_all, columns);
            if (result.Cancelled) return; // l'utilisateur a annule, pas la peine de notifier
            if (result.Success)
            {
                CollectionStatus = "Export CSV termine";
                await _dialog.ShowSuccessAsync($"Export CSV termine avec succes.\n{_all.Count} personnage(s) exporte(s).");
            }
            else
            {
                CollectionStatus = $"Erreur export : {result.ErrorMessage}";
                await _dialog.ShowErrorAsync($"L'export CSV a echoue.\n{result.ErrorMessage}");
            }
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ImportCsv()
    {
        if (_csv is null)
        {
            await _dialog.ShowErrorAsync("Le service de fichiers n'est pas encore pret. Reessayez dans un instant.");
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _csv.LoadAsync();
            if (result.Cancelled) return;

            if (result.ErrorMessage is not null)
            {
                CollectionStatus = result.ErrorMessage;
                await _dialog.ShowErrorAsync($"L'import CSV a echoue.\n{result.ErrorMessage}");
                return;
            }

            var added = 0;
            var skipped = 0;
            foreach (var c in result.Characters)
            {
                if (Contains(c)) { skipped++; continue; }
                _all.Add(c);
                added++;
            }

            RefreshFiltered();
            OnPropertyChanged(nameof(Count));
            await SaveSilentAsync();

            CollectionStatus =
                $"{added} importe(s), {skipped} doublon(s) ignore(s)" +
                (result.InvalidRows > 0 ? $", {result.InvalidRows} ligne(s) invalide(s)" : "");

            var details = $"{added} personnage(s) ajoute(s)";
            if (skipped > 0) details += $"\n{skipped} doublon(s) ignore(s)";
            if (result.InvalidRows > 0)
            {
                details += $"\n{result.InvalidRows} ligne(s) invalide(s) ignoree(s)";
                if (result.RejectionReasons.Count > 0)
                {
                    details += "\n\nDetails :";
                    foreach (var reason in result.RejectionReasons)
                        details += $"\n  - {reason}";
                    if (result.InvalidRows > result.RejectionReasons.Count)
                        details += $"\n  - ... et {result.InvalidRows - result.RejectionReasons.Count} autre(s)";
                }
            }

            if (added == 0 && skipped > 0 && result.InvalidRows == 0)
                await _dialog.ShowWarningAsync($"Import termine mais rien de nouveau ajoute.\n{details}");
            else if (result.InvalidRows > 0 && added == 0)
                await _dialog.ShowErrorAsync($"Import echoue : aucune ligne valide.\n{details}");
            else if (result.InvalidRows > 0)
                await _dialog.ShowWarningAsync($"Import termine avec des lignes ignorees.\n{details}");
            else if (added > 0)
                await _dialog.ShowSuccessAsync($"Import CSV termine !\n{details}");
            else
                await _dialog.ShowInfoAsync($"Import termine.\n{details}");
        }
        finally { IsBusy = false; }
    }

    private List<string> SelectedExportColumns()
    {
        var list = new List<string>();
        if (ExportId) list.Add(nameof(AnimeCharacter.ID));
        if (ExportName) list.Add(nameof(AnimeCharacter.Name));
        if (ExportAnimeName) list.Add(nameof(AnimeCharacter.AnimeName));
        if (ExportGroup) list.Add(nameof(AnimeCharacter.Group));
        if (ExportRating) list.Add(nameof(AnimeCharacter.Rating));
        if (ExportDescription) list.Add(nameof(AnimeCharacter.Description));
        if (ExportIsFavorite) list.Add(nameof(AnimeCharacter.IsFavorite));
        if (ExportImageUrl) list.Add(nameof(AnimeCharacter.ImageUrl));
        return list;
    }

    public IReadOnlyList<AnimeCharacter> GetAll() => _all.AsReadOnly();

    private bool Contains(AnimeCharacter candidate)
    {
        var matchByName = _all.Any(c =>
            c.Name.Equals(candidate.Name, StringComparison.OrdinalIgnoreCase) &&
            c.AnimeName.Equals(candidate.AnimeName, StringComparison.OrdinalIgnoreCase));
        if (matchByName) return true;

        if (string.IsNullOrWhiteSpace(candidate.ID)) return false;
        var target = CsvServices.NormalizeId(candidate.ID);
        return _all.Any(c => CsvServices.NormalizeId(c.ID) == target);
    }

    private void RefreshFiltered()
    {
        var view = CollectionHelper.FilterCharacters(_all, SearchText);
        Characters = new ObservableCollection<AnimeCharacter>(view);
    }

    // donnees de demo pour le compte Matt
    private void LoadStarterPackIfMatt()
    {
        if (!_username.Equals("Matt", StringComparison.OrdinalIgnoreCase)) return;
        if (_all.Count > 0) return;

        _all.AddRange(new[]
        {
            new AnimeCharacter
            {
                ID = "4902370533279", Group = "Shonen", Name = "Naruto Uzumaki",
                AnimeName = "Naruto Shippuden",
                Description = "Ninja de Konoha, porteur du demon renard a neuf queues.",
                Rating = 5, IsFavorite = true,
                ImageUrl = "https://upload.wikimedia.org/wikipedia/en/9/94/NarutoCoverTankobon1.jpg"
            },
            new AnimeCharacter
            {
                ID = "4902370535013", Group = "Shonen", Name = "Goku",
                AnimeName = "Dragon Ball Z",
                Description = "Guerrier Saiyan eleve sur Terre, protecteur de la planete.",
                Rating = 5, IsFavorite = true,
                ImageUrl = "https://upload.wikimedia.org/wikipedia/en/5/5a/Goku_DB_Ep_1.png"
            },
            new AnimeCharacter
            {
                ID = "4902370536812", Group = "Seinen", Name = "Levi Ackerman",
                AnimeName = "L'Attaque des Titans",
                Description = "Capitaine du bataillon d'exploration, repute le plus fort.",
                Rating = 5, IsFavorite = false,
                ImageUrl = ""
            },
            new AnimeCharacter
            {
                ID = "4902370537109", Group = "Shonen", Name = "Light Yagami",
                AnimeName = "Death Note",
                Description = "Lyceen brillant qui herite d'un cahier capable de tuer.",
                Rating = 4, IsFavorite = false,
                ImageUrl = ""
            },
            new AnimeCharacter
            {
                ID = "4902370538210", Group = "Shojo", Name = "Hinata Hyuga",
                AnimeName = "Naruto Shippuden",
                Description = "Heritiere du clan Hyuga, maitrise du Byakugan.",
                Rating = 4, IsFavorite = false,
                ImageUrl = ""
            },
        });
    }
}
