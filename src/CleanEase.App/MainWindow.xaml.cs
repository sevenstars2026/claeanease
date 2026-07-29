using System.Windows;
using CleanEase.App.ViewModels;

namespace CleanEase.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel(ConfirmCleanupAsync);
    }

    private Task<bool> ConfirmCleanupAsync(
        IReadOnlyList<CleanItemViewModel> selectedItems)
    {
        var dialog = new CleanupConfirmationWindow(selectedItems)
        {
            Owner = this
        };

        return Task.FromResult(dialog.ShowDialog() == true);
    }
}
