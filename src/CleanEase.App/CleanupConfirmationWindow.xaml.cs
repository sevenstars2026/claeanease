using System.Windows;
using CleanEase.App.ViewModels;

namespace CleanEase.App;

/// <summary>
/// 最终知情确认窗口。只接收 UI ViewModel，因此从类型层面无法显示原始路径。
/// </summary>
public partial class CleanupConfirmationWindow : Window
{
    internal CleanupConfirmationWindow(IReadOnlyList<CleanItemViewModel> items)
    {
        InitializeComponent();
        DataContext = new CleanupConfirmationViewModel(items);
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private sealed class CleanupConfirmationViewModel
    {
        public CleanupConfirmationViewModel(IReadOnlyList<CleanItemViewModel> items)
        {
            Items = items;
            var yellowCount = items.Count(item =>
                item.Item.SafetyLevel == CleanEase.Core.Models.SafetyLevel.Yellow);
            SummaryText = yellowCount == 0
                ? $"共 {items.Count} 项。下面列出了每项内容、大小和清理影响。"
                : $"共 {items.Count} 项，其中 {yellowCount} 项需要留意影响。请逐项看清后再确认。";
        }

        public IReadOnlyList<CleanItemViewModel> Items { get; }

        public string SummaryText { get; }
    }
}
