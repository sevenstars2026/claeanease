using System.Windows;

namespace CleanEase.App;

public partial class App : Application
{
    public App()
    {
        // 最后一层 UI 兜底：不把可能含英文路径的异常详情直接展示给小白用户。
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                "CleanEase 遇到了一个意外情况，没有继续操作任何文件。请重新打开后再试。",
                "操作已安全停止",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            args.Handled = true;
        };
    }
}
