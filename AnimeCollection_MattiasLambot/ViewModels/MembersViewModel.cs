using CommunityToolkit.Mvvm.ComponentModel;
using AnimeCollection.Models;

namespace AnimeCollection.ViewModels;

public partial class MembersViewModel : ViewModelBase
{
    private readonly CollectionViewModel _collection;

    public string Username { get; }
    public string FirstName { get; }
    public string LastName { get; }
    public string Email { get; }
    public string Role { get; }

    [ObservableProperty] private int _characterCount;

    public MembersViewModel(User user, CollectionViewModel collection)
    {
        _collection = collection;
        Username = user.Username;
        FirstName = user.FirstName;
        LastName = user.LastName;
        Email = user.Email;
        Role = user.Role;
        CharacterCount = _collection.Count;

        _collection.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CollectionViewModel.Count))
                CharacterCount = _collection.Count;
        };
    }
}
