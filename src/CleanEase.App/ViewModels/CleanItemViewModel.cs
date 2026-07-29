using System.Windows.Media;
using CleanEase.Core.Models;

namespace CleanEase.App.ViewModels;

/// <summary>
/// 专供界面绑定的模型。这里刻意没有 Path，确保原始英文路径不会意外出现在 UI。
/// </summary>
internal sealed class CleanItemViewModel : ViewModelBase
{
    private bool _isSelected;

    public CleanItemViewModel(CleanItem item)
    {
        Item = item;
        _isSelected = item.SafetyLevel == SafetyLevel.Green && item.CanClean;
    }

    internal CleanItem Item { get; }

    public string Name => Item.Name;

    public string Category => Item.Category;

    public string Description => Item.Description;

    public string SizeText => FormatBytes(Item.Size);

    public string SafetyText => Item.SafetyLevel switch
    {
        SafetyLevel.Green => "安心清理",
        SafetyLevel.Yellow when Item.CanClean => "确认后清理",
        SafetyLevel.Yellow => "仅查看",
        _ => "受保护"
    };

    public Brush SafetyBrush => Item.SafetyLevel switch
    {
        SafetyLevel.Green => new SolidColorBrush(Color.FromRgb(43, 155, 99)),
        SafetyLevel.Yellow => new SolidColorBrush(Color.FromRgb(225, 158, 40)),
        _ => new SolidColorBrush(Color.FromRgb(207, 66, 66))
    };

    public bool IsSelectable => Item.CanClean && Item.SafetyLevel != SafetyLevel.Red;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (IsSelectable)
            {
                SetProperty(ref _isSelected, value);
            }
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = Math.Max(0, bytes);
        var unitIndex = 0;
        var displayValue = (double)value;

        while (displayValue >= 1024 && unitIndex < units.Length - 1)
        {
            displayValue /= 1024;
            unitIndex++;
        }

        return unitIndex == 0
            ? $"{displayValue:0} {units[unitIndex]}"
            : $"{displayValue:0.##} {units[unitIndex]}";
    }
}
