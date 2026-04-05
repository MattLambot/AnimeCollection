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
    private readonly UserService _userService;

    [ObservableProperty] private ObservableCollection<User> _users = new();
    [ObservableProperty] private User? _selectedUser;

    [ObservableProperty] private string _newUsername = string.Empty;
    [ObservableProperty] private string _newFirstName = string.Empty;
    [ObservableProperty] private string _newLastName = string.Empty;
    [ObservableProperty] private string _newEmail = string.Empty;
    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string _newRole = "User";
    [ObservableProperty] private string _userStatus = "";

    public string[] Roles { get; } = { "User", "Admin" };

    public UsersViewModel(UserService userService)
    {
        _userService = userService;
        _ = LoadUsersAsync();
    }

    [RelayCommand]
    private async Task LoadUsers() => await LoadUsersAsync();

    private async Task LoadUsersAsync()
    {
        try
        {
            var list = await _userService.GetAllUsersAsync();
            Users = new ObservableCollection<User>(list);
            UserStatus = $"{Users.Count} utilisateur(s)";
        }
        catch (Exception ex) { UserStatus = $"Erreur MongoDB : {ex.Message}"; }
    }

    [RelayCommand]
    private async Task CreateUser()
    {
        if (string.IsNullOrWhiteSpace(NewUsername) || string.IsNullOrWhiteSpace(NewPassword))
        { UserStatus = "Nom et mot de passe obligatoires"; return; }
        if (NewPassword.Length < 4) { UserStatus = "Mot de passe : 4 caracteres minimum"; return; }

        try
        {
            var ok = await _userService.CreateUserAsync(
                NewUsername.Trim(), NewPassword, NewFirstName.Trim(),
                NewLastName.Trim(), NewEmail.Trim(), NewRole);

            UserStatus = ok ? $"'{NewUsername}' cree" : $"'{NewUsername}' existe deja";
            if (ok) { ClearForm(); await LoadUsersAsync(); }
        }
        catch (Exception ex) { UserStatus = $"Erreur : {ex.Message}"; }
    }

    [RelayCommand]
    private async Task DeleteUser()
    {
        if (SelectedUser is null) return;
        try
        {
            var name = SelectedUser.Username;
            await _userService.DeleteUserAsync(name);
            UserStatus = $"'{name}' supprime";
            await LoadUsersAsync();
        }
        catch (Exception ex) { UserStatus = $"Erreur : {ex.Message}"; }
    }

    private void ClearForm()
    {
        NewUsername = string.Empty; NewFirstName = string.Empty;
        NewLastName = string.Empty; NewEmail = string.Empty;
        NewPassword = string.Empty; NewRole = "User";
    }
}
