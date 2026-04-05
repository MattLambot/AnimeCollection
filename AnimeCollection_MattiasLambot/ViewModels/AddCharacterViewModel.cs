using System;
using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

public partial class AddCharacterViewModel : ViewModelBase
{
    private readonly CollectionViewModel _collectionViewModel;
    private readonly SerialPortService _serialPortService;

    [ObservableProperty] private string _newId = string.Empty;
    [ObservableProperty] private string _newName = string.Empty;
    [ObservableProperty] private string _newAnimeName = string.Empty;
    [ObservableProperty] private string _newGroup = "Shonen";
    [ObservableProperty] private string _newDescription = string.Empty;
    [ObservableProperty] private int _newRating = 3;

    [ObservableProperty] private string? _selectedPort;
    [ObservableProperty] private bool _isScannerConnected;
    [ObservableProperty] private string _scannerStatus = "Scanner deconnecte";
    [ObservableProperty] private string _addStatus = string.Empty;

    public ObservableCollection<string> AvailablePorts { get; } = new();
    public string[] Groups { get; } = { "Shonen", "Seinen", "Shojo", "Isekai", "Mecha", "Autre" };
    public int[] Ratings { get; } = { 1, 2, 3, 4, 5 };

    public AddCharacterViewModel(CollectionViewModel collectionViewModel, SerialPortService serialPortService)
    {
        _collectionViewModel = collectionViewModel;
        _serialPortService = serialPortService;
        _serialPortService.BarcodeScanned += OnBarcodeScanned;
        RefreshPorts();
    }

    private void OnBarcodeScanned(object? sender, string barcode)
    {
        Dispatcher.UIThread.InvokeAsync(() =>
        {
            NewId = barcode;
            ScannerStatus = $"Code scanne : {barcode}";
        });
    }

    [RelayCommand]
    private void RefreshPorts()
    {
        AvailablePorts.Clear();
        foreach (var port in SerialPortService.GetAvailablePorts())
            AvailablePorts.Add(port);
        ScannerStatus = AvailablePorts.Count > 0
            ? $"{AvailablePorts.Count} port(s) detecte(s)" : "Aucun port COM detecte";
    }

    [RelayCommand]
    private void ConnectScanner()
    {
        if (string.IsNullOrEmpty(SelectedPort)) return;
        try
        {
            _serialPortService.Connect(SelectedPort);
            IsScannerConnected = true;
            ScannerStatus = $"Connecte sur {SelectedPort}";
        }
        catch (Exception ex)
        {
            ScannerStatus = $"Erreur : {ex.Message}";
            IsScannerConnected = false;
        }
    }

    [RelayCommand]
    private void DisconnectScanner()
    {
        _serialPortService.Disconnect();
        IsScannerConnected = false;
        ScannerStatus = "Scanner deconnecte";
    }

    [RelayCommand]
    private void AddCharacter()
    {
        if (string.IsNullOrWhiteSpace(NewName) || string.IsNullOrWhiteSpace(NewAnimeName))
        { AddStatus = "Le nom et l'anime sont obligatoires"; return; }

        if (string.IsNullOrWhiteSpace(NewId))
            NewId = DateTime.Now.Ticks.ToString();

        var character = new AnimeCharacter
        {
            ID = NewId.Trim(), Name = NewName.Trim(), AnimeName = NewAnimeName.Trim(),
            Group = NewGroup, Description = NewDescription.Trim(),
            Rating = NewRating, IsFavorite = false
        };

        _collectionViewModel.AddCharacter(character);
        AddStatus = $"{character.Name} ajoute a la collection";
        ClearForm();
    }

    private void ClearForm()
    {
        NewId = string.Empty; NewName = string.Empty; NewAnimeName = string.Empty;
        NewGroup = "Shonen"; NewDescription = string.Empty; NewRating = 3;
    }
}
