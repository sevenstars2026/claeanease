using System.Collections.ObjectModel;
using System.ComponentModel;
using CleanEase.App.Infrastructure;
using CleanEase.Core.Cleaning;
using CleanEase.Core.Models;
using CleanEase.Core.Scanning;

namespace CleanEase.App.ViewModels;

internal sealed class MainViewModel : ViewModelBase
{
    private readonly DiskScanner _scanner = new();
    private readonly SafeCleaner _cleaner = new();
    private readonly Func<IReadOnlyList<CleanItemViewModel>, Task<bool>> _confirmCleanup;
    private bool _isBusy;
    private string _statusText = "点击下方按钮，看看 C 盘有哪些可以安心整理。";
    private string _summaryText = "尚未扫描";

    public MainViewModel(
        Func<IReadOnlyList<CleanItemViewModel>, Task<bool>> confirmCleanup)
    {
        _confirmCleanup = confirmCleanup;
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsBusy);
        CleanCommand = new AsyncRelayCommand(CleanAsync, CanClean);
    }

    public ObservableCollection<CleanItemViewModel> Items { get; } = [];

    public AsyncRelayCommand ScanCommand { get; }

    public AsyncRelayCommand CleanCommand { get; }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                ScanCommand.NotifyCanExecuteChanged();
                CleanCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    private async Task ScanAsync()
    {
        IsBusy = true;
        StatusText = "正在安心扫描，只查看内置白名单位置…";

        try
        {
            var progress = new Progress<ScanProgress>(value =>
            {
                StatusText = value.Total == 0
                    ? "正在检查常见垃圾位置…"
                    : $"正在检查 {value.CurrentItemName}（{value.Completed}/{value.Total}）";
            });

            var result = await _scanner.ScanAsync(progress);

            foreach (var oldItem in Items)
            {
                oldItem.PropertyChanged -= OnItemPropertyChanged;
            }

            Items.Clear();
            foreach (var item in result.Items.Where(item => item.SafetyLevel != SafetyLevel.Red))
            {
                var viewModel = new CleanItemViewModel(item);
                viewModel.PropertyChanged += OnItemPropertyChanged;
                Items.Add(viewModel);
            }

            RefreshSummary();
            StatusText = result.Warnings.Count == 0
                ? "扫描完成。绿色已替你选好，黄色由你决定。"
                : $"扫描完成；有 {result.Warnings.Count} 类正在使用或无权访问的内容已安全跳过。";
        }
        catch (OperationCanceledException)
        {
            StatusText = "扫描已停止，没有改动任何文件。";
        }
        catch
        {
            // 不把包含物理路径的系统异常文本交给 UI。
            StatusText = "扫描遇到意外情况，已安全停止，没有改动任何文件。";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CleanAsync()
    {
        var selected = Items.Where(item => item.IsSelected).ToArray();
        if (selected.Length == 0)
        {
            StatusText = "请先选择想整理的内容。";
            return;
        }

        // 绿项和黄项都要经过最终知情确认；确认窗口逐项解释内容和影响。
        var userConfirmed = await _confirmCleanup(selected);
        if (!userConfirmed)
        {
            StatusText = "已取消，所有文件保持原状。";
            return;
        }

        IsBusy = true;
        StatusText = "正在移动到安全隔离区…";

        try
        {
            var requests = selected.Select(item => new CleanRequest(
                item.Item,
                IsSelected: true,
                YellowRiskConfirmed: userConfirmed));

            var progress = new Progress<string>(message => StatusText = message);
            var result = await _cleaner.CleanAsync(requests, progress);

            StatusText = result.Issues.Count == 0
                ? $"整理完成，共安全隔离 {FormatBytes(result.MovedBytes)}。"
                : $"已安全隔离 {FormatBytes(result.MovedBytes)}；少量占用中的文件保持原状。";

            // 重新扫描，确保界面显示的是磁盘当前状态。
            await ScanAsync();
        }
        catch (OperationCanceledException)
        {
            StatusText = "整理已停止；已经移动的文件仍在隔离区，可恢复。";
        }
        catch
        {
            StatusText = "整理遇到意外情况，操作已停止；原文件或隔离副本均不会被覆盖。";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanClean() =>
        !IsBusy && Items.Any(item => item.IsSelected && item.IsSelectable);

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(CleanItemViewModel.IsSelected))
        {
            RefreshSummary();
            CleanCommand.NotifyCanExecuteChanged();
        }
    }

    private void RefreshSummary()
    {
        var selectedSize = Items
            .Where(item => item.IsSelected)
            .Sum(item => item.Item.Size);
        SummaryText = Items.Count == 0
            ? "暂时没有发现可整理内容"
            : $"已选择 {FormatBytes(selectedSize)}";
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)Math.Max(0, bytes);
        var index = 0;

        while (value >= 1024 && index < units.Length - 1)
        {
            value /= 1024;
            index++;
        }

        return index == 0 ? $"{value:0} {units[index]}" : $"{value:0.##} {units[index]}";
    }
}
