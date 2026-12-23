using Avalonia.Controls;
using Avalonia.Interactivity;
using BlogPublisher.ViewModel;

namespace BlogPublisher.View;

public partial class MainWindow : Window
{
    private bool _publishing;

    public MainWindow()
    {
        InitializeComponent();
    }

    private MainModel Model => (MainModel)DataContext;

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // 发布途中关闭窗口会中断上传，关机时除外
        if (_publishing && e.CloseReason != WindowCloseReason.OSShutdown)
        {
            e.Cancel = true;
        }

        base.OnClosing(e);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Model?.Initialize();
    }

    private async void BtnAccessKeyFile_OnClick(object sender, RoutedEventArgs e)
    {
        await Model.SelectAccessKeyAsync(this);
    }

    private async void BtnLocalBlogDirectory_OnClick(object sender, RoutedEventArgs e)
    {
        await Model.SelectLocalBlogDirectoryAsync(this);
    }

    private async void BtnPublish_OnClick(object sender, RoutedEventArgs e)
    {
        if (_publishing) return;

        bool published;
        var content = (Control)Content;
        _publishing = true;
        content.IsEnabled = false;
        try
        {
            published = await Model.PublishAsync(this);
        }
        finally
        {
            content.IsEnabled = true;
            _publishing = false;
        }

        if (published)
        {
            Close();
        }
    }

    private void BtnCancel_OnClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
