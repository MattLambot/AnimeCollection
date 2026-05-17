using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

// Formulaire ajout integration scanner serie M900D
public partial class AddCharacterViewModel : ViewModelBase, IDisposable
{
    private static readonly HttpClient _imageHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private readonly CollectionViewModel _collection;
    private readonly SerialPortService _serial;
    private readonly DialogService _dialog = new();
    private CancellationTokenSource? _previewCts;

    [ObservableProperty] private string _newId = string.Empty;
    [ObservableProperty] private string _newName = string.Empty;
    [ObservableProperty] private string _newAnimeName = string.Empty;
    [ObservableProperty] private string _newGroup = "Shonen";
    [ObservableProperty] private string _newDescription = string.Empty;
    [ObservableProperty] private string _newImageUrl = string.Empty;
    [ObservableProperty] private int _newRating = 3;
    [ObservableProperty] private Bitmap? _previewImageBitmap;

    [ObservableProperty] private string? _selectedPort;
    [ObservableProperty] private bool _isScannerConnected;
    [ObservableProperty] private string _scannerStatus = "Scanner non connecte";

    public ObservableCollection<string> AvailablePorts { get; } = new();
    public string[] Groups { get; } = { "Shonen", "Seinen", "Shojo", "Isekai", "Mecha", "Autre" };
    public int[] Ratings { get; } = { 1, 2, 3, 4, 5 };

    public AddCharacterViewModel(CollectionViewModel collection, SerialPortService serial)
    {
        _collection = collection;
        _serial = serial;
        _serial.BarcodeScanned += OnBarcodeScanned;
        _serial.ConnectionLost += OnConnectionLost;
        RefreshPorts();
    }

    private void OnBarcodeScanned(object? sender, string code)
    {
        Dispatcher.UIThread.Post(() => // thread UI
        {
            NewId = code;
            ScannerStatus = $"Code lu : {code}";
        });
    }

    partial void OnNewImageUrlChanged(string value)
    {
        PreviewImageBitmap = null;
        _previewCts?.Cancel();
        if (string.IsNullOrWhiteSpace(value)) return;
        _previewCts = new CancellationTokenSource();
        _ = LoadPreviewAsync(value, _previewCts.Token);
    }

    private async Task LoadPreviewAsync(string url, CancellationToken ct)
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
                PreviewImageBitmap = bmp;
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private void OnConnectionLost(object? sender, string reason)
    {
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            IsScannerConnected = false;
            ScannerStatus = $"Connexion perdue ({reason})";
            await _dialog.ShowWarningAsync($"La connexion au scanner a ete perdue.\nRaison : {reason}");
        });
    }

    public void Dispose()
    {
        _serial.BarcodeScanned -= OnBarcodeScanned;
        _serial.ConnectionLost -= OnConnectionLost;
        _previewCts?.Cancel();
        _previewCts?.Dispose();
    }

    [RelayCommand]
    private void RefreshPorts()
    {
        AvailablePorts.Clear();
        foreach (var port in SerialPortService.GetAvailablePorts())
            AvailablePorts.Add(port);
        ScannerStatus = AvailablePorts.Count > 0
            ? $"{AvailablePorts.Count} port(s) detecte(s)"
            : "Aucun port serie detecte";
    }

    [RelayCommand]
    private async Task ConnectScanner()
    {
        if (string.IsNullOrEmpty(SelectedPort))
        {
            await _dialog.ShowWarningAsync("Veuillez d'abord selectionner un port COM dans la liste.");
            return;
        }
        try
        {
            _serial.Connect(SelectedPort);
            IsScannerConnected = true;
            ScannerStatus = $"Connecte sur {SelectedPort} (9600 8N1)";
            await _dialog.ShowSuccessAsync($"Scanner connecte sur {SelectedPort}.\nVous pouvez scanner un code-barre.");
        }
        catch (Exception ex)
        {
            IsScannerConnected = false;
            ScannerStatus = $"Connexion impossible : {ex.Message}";
            await _dialog.ShowErrorAsync($"Connexion au scanner impossible.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DisconnectScanner()
    {
        _serial.Disconnect();
        IsScannerConnected = false;
        ScannerStatus = "Scanner deconnecte";
        await _dialog.ShowInfoAsync("Le scanner a ete deconnecte.");
    }

    [RelayCommand]
    private async Task AddCharacter()
    {
        if (string.IsNullOrWhiteSpace(NewName) || string.IsNullOrWhiteSpace(NewAnimeName))
        {
            await _dialog.ShowWarningAsync("Le nom du personnage et le nom de l'anime sont obligatoires.");
            return;
        }

        if (string.IsNullOrWhiteSpace(NewId))
            NewId = DateTime.Now.Ticks.ToString(); // ID auto si rien scanne

        var character = new AnimeCharacter
        {
            ID = NewId.Trim(),
            Name = NewName.Trim(),
            AnimeName = NewAnimeName.Trim(),
            Group = NewGroup,
            Description = NewDescription.Trim(),
            Rating = NewRating,
            IsFavorite = false,
            ImageUrl = NewImageUrl.Trim()
        };

        var before = _collection.Count;
        await _collection.AddCharacterAsync(character);
        var added = _collection.Count > before;

        if (added)
        {
            await _dialog.ShowSuccessAsync($"\"{character.Name}\" a ete ajoute a ta collection !");
            ResetForm();
        }
        else
        {
            await _dialog.ShowWarningAsync($"\"{character.Name}\" existe deja dans ta collection (doublon ignore).");
        }
    }

    private void ResetForm()
    {
        NewId = string.Empty;
        NewName = string.Empty;
        NewAnimeName = string.Empty;
        NewGroup = "Shonen";
        NewDescription = string.Empty;
        NewImageUrl = string.Empty;
        NewRating = 3;
    }
}
