using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly SerialPortService _serial;
    private readonly UserService _users;
    private readonly JsonServices _json;

    [ObservableProperty] private ViewModelBase _currentPage;
    [ObservableProperty] private User? _currentUser;
    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private bool _isAdmin;
    [ObservableProperty] private string _statusMessage = "Veuillez vous connecter";
    [ObservableProperty] private string _displayName = "Non connecte";

    public LoginViewModel LoginPage { get; }
    public CollectionViewModel? CollectionPage { get; private set; }
    public AddCharacterViewModel? AddCharacterPage { get; private set; }
    public UsersViewModel? UsersPage { get; private set; }
    public StatsViewModel? StatsPage { get; private set; }
    public MembersViewModel? MembersPage { get; private set; }

    public MainWindowViewModel()
    {
        _serial = new SerialPortService();
        _users = new UserService();
        _json = new JsonServices();

        LoginPage = new LoginViewModel(_users);
        LoginPage.LoginSucceeded += HandleLoginSucceeded;

        _currentPage = LoginPage;
    }

    public async Task InitializeAsync()
    {
        await LoginPage.InitializeAsync();
    }

    private async void HandleLoginSucceeded(object? sender, User user)
    {
        var dialog = new DialogService();
        try
        {
            CurrentUser = user;
            IsLoggedIn = true;
            IsAdmin = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase);
            DisplayName = $"{user.FirstName} {user.LastName} ({user.Role})";

            CollectionPage = new CollectionViewModel(_serial, _json, user.Username);
            AddCharacterPage = new AddCharacterViewModel(CollectionPage, _serial);
            UsersPage = new UsersViewModel(_users);
            StatsPage = new StatsViewModel(CollectionPage);
            MembersPage = new MembersViewModel(user, CollectionPage);

            CurrentPage = CollectionPage;
            StatusMessage = $"Connecte en tant que {user.Username}";

            await CollectionPage.InitializeAsync();
            StatusMessage = $"Collection de {user.Username} - {CollectionPage.Count} personnage(s)";

            if (_users.IsConnected) await UsersPage.InitializeAsync();
        }
        catch (Exception ex)
        {
            IsLoggedIn = false;
            IsAdmin = false;
            CurrentUser = null;
            DisplayName = "Non connecte";
            CollectionPage = null;
            AddCharacterPage?.Dispose();
            AddCharacterPage = null;
            UsersPage = null;
            StatsPage = null;
            MembersPage = null;
            CurrentPage = LoginPage;
            StatusMessage = "Erreur au chargement";
            await dialog.ShowErrorAsync($"Erreur au chargement de la session.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void NavigateToCollection()
    {
        if (CollectionPage is null) return;
        CurrentPage = CollectionPage;
        StatusMessage = $"Collection de {CurrentUser?.Username} - {CollectionPage.Count} personnage(s)";
    }

    [RelayCommand]
    private void NavigateToAddCharacter()
    {
        if (AddCharacterPage is null) return;
        CurrentPage = AddCharacterPage;
        StatusMessage = "Ajout d'un nouveau personnage";
    }

    [RelayCommand]
    private void NavigateToUsers()
    {
        if (UsersPage is null) return;
        CurrentPage = UsersPage;
        StatusMessage = "Gestion des comptes utilisateurs";
    }

    [RelayCommand]
    private void NavigateToStats()
    {
        if (StatsPage is null) return;
        StatsPage.Refresh();
        CurrentPage = StatsPage;
        StatusMessage = "Statistiques de la collection";
    }

    [RelayCommand]
    private void NavigateToMembers()
    {
        if (MembersPage is null) return;
        CurrentPage = MembersPage;
        StatusMessage = "Exposition des membres du projet";
    }

    [RelayCommand]
    private void Logout()
    {
        CollectionPage = null;
        AddCharacterPage?.Dispose();
        AddCharacterPage = null;
        UsersPage = null;
        StatsPage = null;
        MembersPage = null;

        CurrentUser = null;
        IsLoggedIn = false;
        IsAdmin = false;
        DisplayName = "Non connecte";
        StatusMessage = "Deconnecte - Veuillez vous reconnecter";
        CurrentPage = LoginPage;
    }
}
