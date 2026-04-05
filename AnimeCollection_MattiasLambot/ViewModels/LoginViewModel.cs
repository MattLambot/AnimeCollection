using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

/// <summary>
/// ViewModel de la page de connexion / inscription.
/// Premiere page affichee au lancement de l'application.
/// </summary>
public partial class LoginViewModel : ViewModelBase
{
    private readonly UserService _userService;

    // Evenement pour notifier MainWindowViewModel qu'un login a reussi
    public event EventHandler<User>? LoginSucceeded;

    // -- Onglet Connexion --
    [ObservableProperty] private string _loginUsername = string.Empty;
    [ObservableProperty] private string _loginPassword = string.Empty;
    [ObservableProperty] private string _loginStatus = string.Empty;

    // -- Onglet Inscription --
    [ObservableProperty] private string _registerUsername = string.Empty;
    [ObservableProperty] private string _registerPassword = string.Empty;
    [ObservableProperty] private string _registerFirstName = string.Empty;
    [ObservableProperty] private string _registerLastName = string.Empty;
    [ObservableProperty] private string _registerEmail = string.Empty;
    [ObservableProperty] private string _registerStatus = string.Empty;

    // -- Etat MongoDB --
    [ObservableProperty] private bool _isMongoConnected;
    [ObservableProperty] private string _mongoStatus = "Connexion a MongoDB...";

    // -- Bascule Connexion / Inscription --
    [ObservableProperty] private bool _showRegisterForm;

    public LoginViewModel(UserService userService)
    {
        _userService = userService;
        _ = CheckMongoConnectionAsync();
    }

    private async Task CheckMongoConnectionAsync()
    {
        await _userService.InitializeAsync();
        IsMongoConnected = _userService.IsConnected;

        if (IsMongoConnected)
        {
            MongoStatus = "MongoDB connecte - Compte par defaut : Matt / admin";
        }
        else
        {
            MongoStatus = "MongoDB indisponible - Mode hors-ligne actif (Matt / admin)";
        }
    }

    [RelayCommand]
    private async Task Login()
    {
        if (string.IsNullOrWhiteSpace(LoginUsername) || string.IsNullOrWhiteSpace(LoginPassword))
        {
            LoginStatus = "Veuillez remplir tous les champs";
            return;
        }

        // Si MongoDB est connecte, authentification normale
        if (_userService.IsConnected)
        {
            try
            {
                var user = await _userService.AuthenticateAsync(LoginUsername.Trim(), LoginPassword);

                if (user != null)
                {
                    LoginStatus = "";
                    LoginSucceeded?.Invoke(this, user);
                }
                else
                {
                    LoginStatus = "Nom d'utilisateur ou mot de passe incorrect";
                }
            }
            catch (Exception ex)
            {
                LoginStatus = $"Erreur : {ex.Message}";
            }
        }
        else
        {
            // Mode hors-ligne : login local avec le compte Matt par defaut
            // ou tout utilisateur avec un simple mot de passe
            var offlineUser = AuthenticateOffline(LoginUsername.Trim(), LoginPassword);

            if (offlineUser != null)
            {
                LoginStatus = "";
                LoginSucceeded?.Invoke(this, offlineUser);
            }
            else
            {
                LoginStatus = "Identifiants incorrects (mode hors-ligne)";
            }
        }
    }

    /// <summary>
    /// Authentification locale quand MongoDB est indisponible.
    /// Compte par defaut Matt/admin + tout utilisateur avec mot de passe = username.
    /// </summary>
    private static User? AuthenticateOffline(string username, string password)
    {
        // Compte Matt par defaut
        if (username.Equals("Matt", StringComparison.OrdinalIgnoreCase) && password == "admin")
        {
            return new User
            {
                Username = "Matt",
                FirstName = "Mattias",
                LastName = "Lambot",
                Email = "mattias.lambot@helb.be",
                Role = "Admin"
            };
        }

        // Mode hors-ligne : tout utilisateur peut se connecter
        // avec son nom comme mot de passe (pour tester sans MongoDB)
        if (!string.IsNullOrWhiteSpace(username) && password == username)
        {
            return new User
            {
                Username = username,
                FirstName = username,
                LastName = "",
                Email = "",
                Role = "User"
            };
        }

        return null;
    }

    [RelayCommand]
    private async Task Register()
    {
        if (string.IsNullOrWhiteSpace(RegisterUsername) || string.IsNullOrWhiteSpace(RegisterPassword))
        {
            RegisterStatus = "Nom d'utilisateur et mot de passe obligatoires";
            return;
        }

        if (RegisterPassword.Length < 4)
        {
            RegisterStatus = "Le mot de passe doit contenir au moins 4 caracteres";
            return;
        }

        if (!_userService.IsConnected)
        {
            RegisterStatus = "MongoDB indisponible - Inscription impossible en mode hors-ligne";
            return;
        }

        try
        {
            var success = await _userService.CreateUserAsync(
                RegisterUsername.Trim(), RegisterPassword,
                RegisterFirstName.Trim(), RegisterLastName.Trim(),
                RegisterEmail.Trim());

            if (success)
            {
                RegisterStatus = $"Compte '{RegisterUsername}' cree ! Vous pouvez vous connecter.";
                ShowRegisterForm = false;
                LoginUsername = RegisterUsername;
                ClearRegisterForm();
            }
            else
            {
                RegisterStatus = $"L'utilisateur '{RegisterUsername}' existe deja";
            }
        }
        catch (Exception ex)
        {
            RegisterStatus = $"Erreur : {ex.Message}";
        }
    }

    [RelayCommand]
    private void ToggleForm()
    {
        ShowRegisterForm = !ShowRegisterForm;
        LoginStatus = string.Empty;
        RegisterStatus = string.Empty;
    }

    [RelayCommand]
    private async Task RetryMongo()
    {
        MongoStatus = "Tentative de reconnexion...";
        await CheckMongoConnectionAsync();
    }

    private void ClearRegisterForm()
    {
        RegisterUsername = string.Empty;
        RegisterPassword = string.Empty;
        RegisterFirstName = string.Empty;
        RegisterLastName = string.Empty;
        RegisterEmail = string.Empty;
    }
}
