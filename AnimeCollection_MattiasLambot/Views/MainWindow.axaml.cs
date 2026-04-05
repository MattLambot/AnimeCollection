using System.ComponentModel;
using Avalonia.Controls;
using AnimeCollection.ViewModels;

namespace AnimeCollection.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Quand le CurrentPage change, initialiser CsvServices si c'est la CollectionPage
        Opened += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.PropertyChanged += OnViewModelPropertyChanged;
            }
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.CurrentPage)) return;
        if (sender is not MainWindowViewModel vm) return;

        // Quand on passe sur la CollectionPage, lui donner le TopLevel pour le file picker CSV
        if (vm.CurrentPage is CollectionViewModel collectionVm)
        {
            collectionVm.InitializeCsvServices(this);
        }
    }
}
