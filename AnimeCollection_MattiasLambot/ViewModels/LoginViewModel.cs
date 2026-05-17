using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

// Page de connexion/inscription En mode hors-ligne (MongoDB down) Matt/admin fonctionne toujours
public partial class LoginViewModel : ViewModelBase
{
    private readonly UserService _users;
    private readonly DialogService _dialog = new();

    public event EventHandler<User>? LoginSucceeded;

    [ObservableProperty] private string _loginUsername = string.Empty;
    [ObservableProperty] private string _loginPassword = string.Empty;
    [ObservableProperty] private string _loginStatus = string.Empty;

    [ObservableProperty] private string _registerUsername = string.Empty;
    [ObservableProperty] private string _registerPassword = string.Empty;
    [ObservableProperty] private string _registerFirstName = string.Empty;
    [ObservableProperty] private string _registerLastName = string.Empty;
    [ObservableProperty] private string _registerEmail = string.Empty;
    [ObservableProperty] private string _registerStatus = string.Empty;

    [ObservableProperty] private bool _isMongoConnected;
    [ObservableProperty] private string _mongoStatus = "Verification de MongoDB...";
    [ObservableProperty] private bool _isBusy;

    [ObservableProperty] private bool _showRegisterForm;

    public LoginViewModel(UserService users)
    {
        _users = users;
    }

    public async Task InitializeAsync()
    {
        await ConnectToMongoAsync();
    }

    private async Task ConnectToMongoAsync()
    {
        IsBusy = true;
        try
        {
            var ok = await _users.InitializeAsync();
            IsMongoConnected = ok;
            MongoStatus = ok
                ? "MongoDB connecte - Compte par defaut : Matt / admin"
                : "MongoDB indisponible - Mode hors-ligne (Matt / admin)";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RetryMongo()
    {
        MongoStatus = "Tentative de reconnexion...";
        await ConnectToMongoAsync();

        if (IsMongoConnected)
            await _dialog.ShowSuccessAsync("Connexion a MongoDB retablie.");
        else
            await _dialog.ShowWarningAsync("MongoDB toujours indisponible.\nVous pouvez utiliser le mode hors-ligne (Matt / admin).");
    }

    [RelayCommand]
    private async Task Login()
    {
        if (string.IsNullOrWhiteSpace(LoginUsername) || string.IsNullOrWhiteSpace(LoginPassword))
        {
            LoginStatus = "Veuillez remplir tous les champs";
            return;
        }

        IsBusy = true;
        try
        {
            var username = LoginUsername.Trim();
            User? user;

            if (_users.IsConnected)
            {
                user = await _users.AuthenticateAsync(username, LoginPassword);
            }
            else
            {
                user = AuthenticateOffline(username, LoginPassword);
            }

            if (user is null)
            {
                LoginStatus = _users.IsConnected
                    ? "Identifiants incorrects"
                    : "Identifiants incorrects (mode hors-ligne)";
                return;
            }

            LoginStatus = string.Empty;
            LoginSucceeded?.Invoke(this, user);
        }
        catch (Exception ex)
        {
            LoginStatus = $"Erreur : {ex.Message}";
            await _dialog.ShowErrorAsync($"Erreur lors de la connexion.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // authentification hors-ligne si MongoDB indisponible
    private static User? AuthenticateOffline(string username, string password)
    {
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

        if (!string.IsNullOrWhiteSpace(username) && password == username)
        {
            return new User { Username = username, FirstName = username, Role = "User" };
        }

        return null;
    }

    [RelayCommand]
    private async Task Register()
    {
        if (string.IsNullOrWhiteSpace(RegisterUsername) || string.IsNullOrWhiteSpace(RegisterPassword))
        {
            RegisterStatus = "Identifiant et mot de passe obligatoires";
            return;
        }
        if (RegisterPassword.Length < 4)
        {
            RegisterStatus = "Mot de passe : au moins 4 caracteres";
            return;
        }
        if (!_users.IsConnected)
        {
            RegisterStatus = "Inscription impossible en mode hors-ligne";
            await _dialog.ShowErrorAsync("Inscription impossible : MongoDB est indisponible.");
            return;
        }

        IsBusy = true;
        try
        {
            var name = RegisterUsername.Trim();
            var result = await _users.CreateAsync(
                name, RegisterPassword,
                RegisterFirstName.Trim(), RegisterLastName.Trim(),
                RegisterEmail.Trim());

            if (result.Success)
            {
                RegisterStatus = string.Empty;
                LoginUsername = name;
                ResetRegisterForm();
                ShowRegisterForm = false;
                await _dialog.ShowSuccessAsync($"Le compte \"{name}\" a ete cree.\nVous pouvez maintenant vous connecter.");
            }
            else
            {
                var msg = result.ErrorMessage ?? "Erreur inconnue";
                RegisterStatus = msg;
                await _dialog.ShowErrorAsync($"L'inscription a echoue.\n{msg}");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ToggleForm()
    {
        ShowRegisterForm = !ShowRegisterForm;
        LoginStatus = string.Empty;
        RegisterStatus = string.Empty;
    }

    private void ResetRegisterForm()
    {
        RegisterUsername = string.Empty;
        RegisterPassword = string.Empty;
        RegisterFirstName = string.Empty;
        RegisterLastName = string.Empty;
        RegisterEmail = string.Empty;
    }
}
