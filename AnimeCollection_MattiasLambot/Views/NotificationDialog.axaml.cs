using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using AnimeCollection.Models;

namespace AnimeCollection.Views;

public partial class NotificationDialog : Window
{
    public NotificationDialog()
    {
        InitializeComponent();
    }

    public void Configure(string message, NotificationType type)
    {
        MessageText.Text = message;

        switch (type)
        {
            case NotificationType.Success:
                TitleText.Text = "Succes";
                IconText.Text = "OK";
                IconText.FontSize = 14;
                IconBorder.Background = new SolidColorBrush(Color.Parse("#27ae60"));
                RootBorder.BorderBrush = new SolidColorBrush(Color.Parse("#27ae60"));
                OkButton.Background = new SolidColorBrush(Color.Parse("#27ae60"));
                break;

            case NotificationType.Error:
                TitleText.Text = "Erreur";
                IconText.Text = "X";
                IconText.FontSize = 22;
                IconBorder.Background = new SolidColorBrush(Color.Parse("#c0392b"));
                RootBorder.BorderBrush = new SolidColorBrush(Color.Parse("#c0392b"));
                OkButton.Background = new SolidColorBrush(Color.Parse("#c0392b"));
                break;

            case NotificationType.Warning:
                TitleText.Text = "Attention";
                IconText.Text = "!";
                IconText.FontSize = 24;
                IconBorder.Background = new SolidColorBrush(Color.Parse("#f39c12"));
                RootBorder.BorderBrush = new SolidColorBrush(Color.Parse("#f39c12"));
                OkButton.Background = new SolidColorBrush(Color.Parse("#f39c12"));
                break;

            case NotificationType.Info:
            default:
                TitleText.Text = "Information";
                IconText.Text = "i";
                IconText.FontSize = 22;
                IconBorder.Background = new SolidColorBrush(Color.Parse("#3498db"));
                RootBorder.BorderBrush = new SolidColorBrush(Color.Parse("#3498db"));
                OkButton.Background = new SolidColorBrush(Color.Parse("#3498db"));
                break;
        }
    }

    private void OnOkClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
