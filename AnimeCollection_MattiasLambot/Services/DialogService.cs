using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using AnimeCollection.Models;
using AnimeCollection.Views;

namespace AnimeCollection.Services;

// Popups notiff erreur
public class DialogService
{
    public async Task ShowAsync(string message, NotificationType type = NotificationType.Info)
    {
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var dialog = new NotificationDialog();
            dialog.Configure(message, type);

            var owner = GetMainWindow();
            if (owner is not null)
                await dialog.ShowDialog(owner);
            else
                dialog.Show();
        });
    }

    public Task ShowSuccessAsync(string message) => ShowAsync(message, NotificationType.Success);
    public Task ShowErrorAsync(string message) => ShowAsync(message, NotificationType.Error);
    public Task ShowWarningAsync(string message) => ShowAsync(message, NotificationType.Warning);
    public Task ShowInfoAsync(string message) => ShowAsync(message, NotificationType.Info);

    private static Window? GetMainWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            return desktop.MainWindow;
        return null;
    }
}
