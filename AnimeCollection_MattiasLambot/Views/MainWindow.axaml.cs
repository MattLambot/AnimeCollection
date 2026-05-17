using System.ComponentModel;
using Avalonia.Controls;
using AnimeCollection.ViewModels;

namespace AnimeCollection.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        Loaded += async (_, _) =>
        {
            if (DataContext is not MainWindowViewModel vm) return;

            vm.PropertyChanged += OnViewModelPropertyChanged;
            await vm.InitializeAsync();
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.CurrentPage)) return;
        if (sender is not MainWindowViewModel vm) return;

        // AttachFilePicker a chaque navigation (la page peut etre recreee apres logout)
        if (vm.CurrentPage is CollectionViewModel collection)
            collection.AttachFilePicker(this);
    }
}
