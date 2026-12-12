using System.ComponentModel;
using System.Windows;
using TinyHex.Models;
using TinyHex.Services;
using TinyHex.ViewModels;

namespace TinyHex;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly ISettingsService _settingsService;
    private readonly AppSettings _settings;

    private readonly string? _startupFile;

    public MainWindow(ISettingsService settingsService, AppSettings settings, IReadOnlyList<string>? startupArgs = null)
    {
        // Only one file can be shown; further arguments are ignored.
        _startupFile = startupArgs?.Count > 0 ? startupArgs[0] : null;
        _settingsService = settingsService;
        _settings = settings;

        InitializeComponent();

        _viewModel = new(new WpfDialogService(this));
        _viewModel.RestoreBytesPerLine(settings.BytesPerLine);
        _viewModel.IsBigEndian = settings.BigEndian ?? false;
        DataContext = _viewModel;

        RestorePlacement(settings);
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        // Loaded rather than the constructor, so load errors are shown with the window as their owner.
        if (_startupFile != null)
            _viewModel.LoadFile(_startupFile);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel)
        {
            SavePlacement(_settings);
            _settings.BytesPerLine = _viewModel.BytesPerLine;
            _settings.BigEndian = _viewModel.IsBigEndian;
            _settingsService.Save(_settings);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void RestorePlacement(AppSettings settings)
    {
        if (settings.WindowLeft is not double left || settings.WindowTop is not double top ||
            settings.WindowWidth is not double width || settings.WindowHeight is not double height)
            return;

        // Ignore stale bounds that no longer touch any monitor (e.g. a display was unplugged).
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!virtualScreen.IntersectsWith(new Rect(left, top, width, height)))
            return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = left;
        Top = top;
        Width = width;
        Height = height;

        if (settings.WindowMaximized)
            WindowState = WindowState.Maximized;
    }

    private void SavePlacement(AppSettings settings)
    {
        // When maximized or minimized, RestoreBounds holds the normal-state geometry.
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        settings.WindowLeft = bounds.Left;
        settings.WindowTop = bounds.Top;
        settings.WindowWidth = bounds.Width;
        settings.WindowHeight = bounds.Height;
        settings.WindowMaximized = WindowState == WindowState.Maximized;
    }
}
