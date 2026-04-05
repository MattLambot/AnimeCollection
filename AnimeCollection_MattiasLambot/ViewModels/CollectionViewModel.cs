using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

/// <summary>
/// Collection liee a un utilisateur. Fichier JSON distant : Collection_{username}.json
/// Anti-doublons sur import CSV et ajout manuel.
/// </summary>
public partial class CollectionViewModel : ViewModelBase
{
    private readonly SerialPortService _serialPortService;
    private readonly JsonServices _jsonServices;
    private readonly string _username;
    private CsvServices? _csvServices;

    private readonly ObservableCollection<AnimeCharacter> _allCharacters = new();

    [ObservableProperty] private ObservableCollection<AnimeCharacter> _characters = new();
    [ObservableProperty] private AnimeCharacter? _selectedCharacter;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _collectionStatus = "Chargement...";

    // Colonnes CSV selectionnables
    [ObservableProperty] private bool _exportId = true;
    [ObservableProperty] private bool _exportName = true;
    [ObservableProperty] private bool _exportAnimeName = true;
    [ObservableProperty] private bool _exportGroup = true;
    [ObservableProperty] private bool _exportRating = true;
    [ObservableProperty] private bool _exportDescription = false;
    [ObservableProperty] private bool _exportIsFavorite = false;

    public CollectionViewModel(SerialPortService serialPortService, JsonServices jsonServices, string username)
    {
        _serialPortService = serialPortService;
        _jsonServices = jsonServices;
        _username = username;
        _ = LoadCollectionAsync();
    }

    public void InitializeCsvServices(TopLevel topLevel)
    {
        _csvServices = new CsvServices(topLevel);
    }

    private async Task LoadCollectionAsync()
    {
        try
        {
            var characters = await _jsonServices.GetAnimeCharactersAsync(_username);
            _allCharacters.Clear();
            foreach (var c in characters)
                _allCharacters.Add(c);

            // Si collection vide et user = Matt, charger les donnees d'exemple
            if (_allCharacters.Count == 0 && _username.Equals("Matt", StringComparison.OrdinalIgnoreCase))
                LoadSampleData();

            RefreshFilteredList();
            CollectionStatus = $"{_allCharacters.Count} personnage(s) charge(s) pour {_username}";
        }
        catch (Exception ex)
        {
            // Si user = Matt et erreur serveur, charger les exemples
            if (_username.Equals("Matt", StringComparison.OrdinalIgnoreCase))
                LoadSampleData();

            RefreshFilteredList();
            CollectionStatus = $"Serveur distant indisponible ({ex.Message})";
        }
    }

    /// <summary>
    /// Verifie si un personnage existe deja par ID ou par Nom+Anime.
    /// Gere aussi la notation scientifique des ID (ex: "4,90237E+12" vs "4902370533279").
    /// </summary>
    private bool CharacterExists(AnimeCharacter candidate)
    {
        // Verification par Nom + AnimeName (le plus fiable)
        var nameMatch = _allCharacters.Any(c =>
            c.Name.Equals(candidate.Name, StringComparison.OrdinalIgnoreCase) &&
            c.AnimeName.Equals(candidate.AnimeName, StringComparison.OrdinalIgnoreCase));

        if (nameMatch) return true;

        // Verification par ID (en normalisant la notation scientifique)
        if (string.IsNullOrWhiteSpace(candidate.ID)) return false;

        var candidateId = NormalizeId(candidate.ID);
        return _allCharacters.Any(c => NormalizeId(c.ID) == candidateId);
    }

    /// <summary>
    /// Normalise un ID qui pourrait etre en notation scientifique (ex: "4,90237E+12").
    /// </summary>
    private static string NormalizeId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return id;

        // Remplacer la virgule par un point pour le parsing
        var normalized = id.Replace(',', '.');

        // Tenter de parser comme nombre scientifique
        if (double.TryParse(normalized, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var numericValue))
        {
            // Convertir en entier sans notation scientifique
            return numericValue.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        }

        return id.Trim();
    }

    public async void AddCharacter(AnimeCharacter character)
    {
        if (CharacterExists(character))
        {
            CollectionStatus = $"'{character.Name}' existe deja, ajout ignore";
            return;
        }

        _allCharacters.Add(character);
        RefreshFilteredList();
        await SaveToServerAsync();
        CollectionStatus = $"{character.Name} ajoute ({_allCharacters.Count} personnages)";
    }

    [RelayCommand]
    private async Task DeleteCharacter()
    {
        if (SelectedCharacter is null) return;
        var name = SelectedCharacter.Name;
        _allCharacters.Remove(SelectedCharacter);
        SelectedCharacter = null;
        RefreshFilteredList();
        await SaveToServerAsync();
        CollectionStatus = $"{name} supprime";
    }

    [RelayCommand]
    private async Task ToggleFavorite()
    {
        if (SelectedCharacter is null) return;
        SelectedCharacter.IsFavorite = !SelectedCharacter.IsFavorite;
        RefreshFilteredList();
        await SaveToServerAsync();
    }

    [RelayCommand]
    private void Search() => RefreshFilteredList();

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
        RefreshFilteredList();
    }

    [RelayCommand]
    private async Task ReloadFromServer()
    {
        CollectionStatus = "Rechargement...";
        await LoadCollectionAsync();
    }

    [RelayCommand]
    private async Task SaveToServer()
    {
        await SaveToServerAsync();
        CollectionStatus = $"Collection de {_username} sauvegardee";
    }

    private async Task SaveToServerAsync()
    {
        try
        {
            await _jsonServices.SetAnimeCharactersAsync(_username, _allCharacters.ToList());
        }
        catch (Exception ex)
        {
            CollectionStatus = $"Erreur sauvegarde : {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportCsv()
    {
        if (_csvServices == null) { CollectionStatus = "Service CSV non initialise"; return; }

        try
        {
            var columns = new List<string>();
            if (ExportId) columns.Add("ID");
            if (ExportName) columns.Add("Name");
            if (ExportAnimeName) columns.Add("AnimeName");
            if (ExportGroup) columns.Add("Group");
            if (ExportRating) columns.Add("Rating");
            if (ExportDescription) columns.Add("Description");
            if (ExportIsFavorite) columns.Add("IsFavorite");

            if (columns.Count == 0) { CollectionStatus = "Selectionnez au moins une colonne"; return; }

            await _csvServices.SaveDataWithColumnsAsync(_allCharacters.ToList(), columns);
            CollectionStatus = "Export CSV termine";
        }
        catch (Exception ex) { CollectionStatus = $"Erreur export : {ex.Message}"; }
    }

    [RelayCommand]
    private async Task ImportCsv()
    {
        if (_csvServices == null) { CollectionStatus = "Service CSV non initialise"; return; }

        try
        {
            var imported = await _csvServices.LoadDataAsync();
            var added = 0;
            var skipped = 0;

            foreach (var c in imported)
            {
                if (CharacterExists(c))
                { skipped++; continue; }

                // Normaliser l'ID au passage
                c.ID = NormalizeId(c.ID);

                _allCharacters.Add(c);
                added++;
            }

            RefreshFilteredList();
            await SaveToServerAsync();

            CollectionStatus = skipped > 0
                ? $"{added} importe(s), {skipped} doublon(s) ignore(s)"
                : $"{added} personnage(s) importe(s)";
        }
        catch (Exception ex) { CollectionStatus = $"Erreur import : {ex.Message}"; }
    }

    private void RefreshFilteredList()
    {
        IEnumerable<AnimeCharacter> filtered = _allCharacters;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var s = SearchText.ToLowerInvariant();
            filtered = filtered.Where(c =>
                c.Name.ToLowerInvariant().Contains(s) ||
                c.AnimeName.ToLowerInvariant().Contains(s) ||
                c.Group.ToLowerInvariant().Contains(s) ||
                c.ID.ToLowerInvariant().Contains(s));
        }

        Characters = new ObservableCollection<AnimeCharacter>(filtered);
    }

    private void LoadSampleData()
    {
        var samples = new[]
        {
            new AnimeCharacter { ID = "4902370533279", Group = "Shonen", Name = "Naruto Uzumaki",
                AnimeName = "Naruto Shippuden", Description = "Ninja de Konoha, porteur du demon renard.",
                Rating = 5, IsFavorite = true },
            new AnimeCharacter { ID = "4902370535013", Group = "Shonen", Name = "Goku",
                AnimeName = "Dragon Ball Z", Description = "Guerrier Saiyan protecteur de la Terre.",
                Rating = 5, IsFavorite = true },
            new AnimeCharacter { ID = "4902370536812", Group = "Seinen", Name = "Levi Ackerman",
                AnimeName = "L'Attaque des Titans", Description = "Le soldat le plus fort de l'humanite.",
                Rating = 5, IsFavorite = false },
            new AnimeCharacter { ID = "4902370537109", Group = "Shonen", Name = "Light Yagami",
                AnimeName = "Death Note", Description = "Etudiant genial avec un cahier mortel.",
                Rating = 4, IsFavorite = false },
            new AnimeCharacter { ID = "4902370538210", Group = "Shojo", Name = "Hinata Hyuga",
                AnimeName = "Naruto Shippuden", Description = "Kunoichi du clan Hyuga.",
                Rating = 4, IsFavorite = false },
        };

        foreach (var c in samples)
            _allCharacters.Add(c);
    }
}
