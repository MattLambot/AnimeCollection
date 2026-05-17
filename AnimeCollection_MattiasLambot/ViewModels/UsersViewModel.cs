using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnimeCollection.Models;
using AnimeCollection.Services;

namespace AnimeCollection.ViewModels;

public partial class UsersViewModel : ViewModelBase
{
    private readonly UserService _users;
    private readonly DialogService _dialog = new();

    [ObservableProperty] private ObservableCollection<User> _userList = new();
    [ObservableProperty] private User? _selectedUser;

    [ObservableProperty] private string _newUsername = string.Empty;
    [ObservableProperty] private string _newFirstName = string.Empty;
    [ObservableProperty] private string _newLastName = string.Empty;
    [ObservableProperty] private string _newEmail = string.Empty;
    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string _newRole = "User";
    [ObservableProperty] private string _userStatus = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private string _editingUsername = string.Empty;

    public string[] Roles { get; } = { "User", "Admin" };

    public UsersViewModel(UserService users)
    {
        _users = users;
    }

    public async Task InitializeAsync()
    {
        await ReloadAsync();
    }

    [RelayCommand]
    private async Task Reload() => await ReloadAsync();

    private async Task ReloadAsync()
    {
        IsBusy = true;
        try
        {
            if (!_users.IsConnected)
            {
                UserList = new ObservableCollection<User>();
                UserStatus = "MongoDB indisponible - Liste vide";
                return;
            }

            var list = await _users.GetAllAsync();
            UserList = new ObservableCollection<User>(list);
            UserStatus = $"{UserList.Count} utilisateur(s)";
        }
        catch (Exception ex)
        {
            UserStatus = $"Erreur de chargement : {ex.Message}";
            await _dialog.ShowErrorAsync($"Impossible de charger la liste des utilisateurs.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CreateUser()
    {
        if (string.IsNullOrWhiteSpace(NewUsername) || string.IsNullOrWhiteSpace(NewPassword))
        {
            await _dialog.ShowWarningAsync("L'identifiant et le mot de passe sont obligatoires.");
            return;
        }
        if (NewPassword.Length < 4)
        {
            await _dialog.ShowWarningAsync("Le mot de passe doit faire au moins 4 caracteres.");
            return;
        }
        if (!_users.IsConnected)
        {
            await _dialog.ShowErrorAsync("Creation impossible : MongoDB est indisponible.");
            return;
        }

        IsBusy = true;
        try
        {
            var name = NewUsername.Trim();
            var result = await _users.CreateAsync(
                name, NewPassword,
                NewFirstName.Trim(), NewLastName.Trim(),
                NewEmail.Trim(), NewRole);

            if (result.Success)
            {
                UserStatus = $"Compte '{name}' cree";
                ResetForm();
                await ReloadAsync();
                await _dialog.ShowSuccessAsync($"Le compte \"{name}\" a ete cree avec succes.");
            }
            else
            {
                var msg = result.ErrorMessage ?? "Creation impossible";
                UserStatus = msg;
                await _dialog.ShowErrorAsync($"La creation du compte a echoue.\n{msg}");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void LoadForEdit()
    {
        if (SelectedUser is null) return;
        EditingUsername = SelectedUser.Username;
        NewUsername = SelectedUser.Username;
        NewFirstName = SelectedUser.FirstName;
        NewLastName = SelectedUser.LastName;
        NewEmail = SelectedUser.Email;
        NewPassword = string.Empty;
        NewRole = SelectedUser.Role;
        IsEditMode = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditMode = false;
        EditingUsername = string.Empty;
        ResetForm();
    }

    [RelayCommand]
    private async Task UpdateUser()
    {
        if (string.IsNullOrWhiteSpace(EditingUsername)) return;
        if (!_users.IsConnected)
        {
            await _dialog.ShowErrorAsync("Modification impossible : MongoDB est indisponible.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(NewPassword) && NewPassword.Length < 4)
        {
            await _dialog.ShowWarningAsync("Le mot de passe doit faire au moins 4 caracteres.");
            return;
        }

        IsBusy = true;
        var name = EditingUsername;
        try
        {
            var ok = await _users.UpdateAsync(
                name,
                NewFirstName.Trim(), NewLastName.Trim(),
                NewEmail.Trim(), NewRole,
                string.IsNullOrWhiteSpace(NewPassword) ? null : NewPassword);

            if (ok)
            {
                IsEditMode = false;
                EditingUsername = string.Empty;
                ResetForm();
                await ReloadAsync();
                UserStatus = $"'{name}' modifie";
                await _dialog.ShowSuccessAsync($"L'utilisateur \"{name}\" a ete modifie avec succes.");
            }
            else
            {
                UserStatus = "Modification echouee";
                await _dialog.ShowErrorAsync("La modification a echoue.");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteUser()
    {
        if (SelectedUser is null)
        {
            await _dialog.ShowWarningAsync("Aucun utilisateur selectionne.");
            return;
        }

        if (SelectedUser.Username.Equals("Matt", StringComparison.OrdinalIgnoreCase))
        {
            UserStatus = "Le compte 'Matt' ne peut pas etre supprime";
            await _dialog.ShowErrorAsync("Le compte \"Matt\" ne peut pas etre supprime (compte par defaut).");
            return;
        }

        IsBusy = true;
        try
        {
            var name = SelectedUser.Username;
            var ok = await _users.DeleteAsync(name);
            if (ok)
            {
                UserStatus = $"'{name}' supprime";
                await ReloadAsync();
                await _dialog.ShowSuccessAsync($"L'utilisateur \"{name}\" a ete supprime.");
            }
            else
            {
                UserStatus = $"Suppression de '{name}' echouee";
                await _dialog.ShowErrorAsync($"La suppression de \"{name}\" a echoue.");
                await ReloadAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ResetForm()
    {
        NewUsername = string.Empty;
        NewFirstName = string.Empty;
        NewLastName = string.Empty;
        NewEmail = string.Empty;
        NewPassword = string.Empty;
        NewRole = "User";
    }
}
