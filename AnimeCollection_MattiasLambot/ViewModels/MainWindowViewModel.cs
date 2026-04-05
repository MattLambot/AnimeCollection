using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

/// <summary>
/// ViewModel principal.
/// Demarre sur LoginPage. Apres connexion, bascule vers les pages principales.
/// Chaque utilisateur possede sa propre collection (fichier JSON par user).
/// </summary>
public partial class MainWindowViewModel : ViewModelBase
{
    private readonly SerialPortService _serialPortService;
    private readonly UserService _userService;
    private readonly JsonServices _jsonServices;

    [ObservableProperty]
    private ViewModelBase _currentPage;

    [ObservableProperty]
    private User? _currentUser;

    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private string _statusMessage = "Veuillez vous connecter";

    [ObservableProperty]
    private string _displayName = "Non connecte";

    // Pages
    public LoginViewModel LoginPage { get; }
    public CollectionViewModel? CollectionPage { get; private set; }
    public AddCharacterViewModel? AddCharacterPage { get; private set; }
    public UsersViewModel? UsersPage { get; private set; }

    public MainWindowViewModel()
    {
        _serialPortService = new SerialPortService();
        _userService = new UserService();
        _jsonServices = new JsonServices();

        LoginPage = new LoginViewModel(_userService);
        LoginPage.LoginSucceeded += OnLoginSucceeded;

        // Demarre sur la page de login
        _currentPage = LoginPage;
    }

    /// <summary>Appele quand un utilisateur se connecte avec succes.</summary>
    private void OnLoginSucceeded(object? sender, User user)
    {
        CurrentUser = user;
        IsLoggedIn = true;
        DisplayName = $"{user.FirstName} {user.LastName} ({user.Role})";

        // Creer les pages avec le contexte de l'utilisateur connecte
        CollectionPage = new CollectionViewModel(_serialPortService, _jsonServices, user.Username);
        AddCharacterPage = new AddCharacterViewModel(CollectionPage, _serialPortService);
        UsersPage = new UsersViewModel(_userService);

        CurrentPage = CollectionPage;
        StatusMessage = $"Connecte en tant que {user.Username} - {CollectionPage.Characters.Count} personnage(s)";
    }

    [RelayCommand]
    private void NavigateToCollection()
    {
        if (CollectionPage == null) return;
        CurrentPage = CollectionPage;
        StatusMessage = $"Collection de {CurrentUser?.Username} - {CollectionPage.Characters.Count} personnage(s)";
    }

    [RelayCommand]
    private void NavigateToAddCharacter()
    {
        if (AddCharacterPage == null) return;
        CurrentPage = AddCharacterPage;
        StatusMessage = "Ajout d'un nouveau personnage";
    }

    [RelayCommand]
    private void NavigateToUsers()
    {
        if (UsersPage == null) return;
        CurrentPage = UsersPage;
        StatusMessage = "Gestion des comptes utilisateurs";
    }

    [RelayCommand]
    private void Logout()
    {
        // Nettoyer les pages
        CollectionPage = null;
        AddCharacterPage = null;
        UsersPage = null;

        CurrentUser = null;
        IsLoggedIn = false;
        DisplayName = "Non connecte";
        StatusMessage = "Deconnecte - Veuillez vous reconnecter";

        // Retour a la page login
        CurrentPage = LoginPage;
    }
}
