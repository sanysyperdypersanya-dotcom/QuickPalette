using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using QuickPalette.App.ViewModels;

namespace QuickPalette.App;

/// <summary>Borderless command palette window: keyboard navigation, launch execution and lifecycle.</summary>
public partial class MainWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExAppWindow = 0x00040000L;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly PaletteViewModel _viewModel;
    private bool _allowClose;

    public MainWindow(PaletteViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = viewModel;
        Deactivated += OnDeactivated;
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;
    }

    /// <summary>Raised for Ctrl+,; the settings window is opened by the app shell.</summary>
    public event Action? SettingsRequested;

    public void ShowPalette()
    {
        _viewModel.ClearError();

        if (!IsVisible)
        {
            WindowPlacement.Place(this, Width, Height);
            Show();
        }

        WindowPlacement.Place(this, Width, Height);

        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        SetForegroundWindow(hwnd);
        Activate();
        QueryBox.Focus();
        Keyboard.Focus(QueryBox);
        QueryBox.SelectAll();
    }

    public void HidePalette()
    {
        if (IsVisible)
        {
            Hide();
        }
    }

    /// <summary>Allows the next close request to destroy the window during application shutdown.</summary>
    public void AllowClose() => _allowClose = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style = (style | WsExToolWindow) & ~WsExAppWindow;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        HidePalette();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        // Alt+F4 or any other close request only hides the palette; the tray keeps the app alive.
        e.Cancel = true;
        HidePalette();
    }

    private void OnResultsSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is PaletteRow row)
        {
            _viewModel.Select(row);
        }
    }

    private void OnSettingsButtonClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SettingsRequested?.Invoke();
    }

    /// <summary>Single click on a result launches it (apps, Explorer, projects, scripts or web row).</summary>
    private void OnResultsPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is not PaletteRow row || !_viewModel.Results.Contains(row))
        {
            return;
        }

        e.Handled = true;
        if (_viewModel.ExecuteRow(row))
        {
            HidePalette();
        }
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = current is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                HidePalette();
                break;

            case Key.Up:
                e.Handled = true;
                _viewModel.MoveSelection(-1);
                break;

            case Key.Down:
                e.Handled = true;
                _viewModel.MoveSelection(1);
                break;

            case Key.Enter:
                e.Handled = true;
                if (_viewModel.ExecuteSelected())
                {
                    HidePalette();
                }

                break;

            case Key.OemComma:
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    e.Handled = true;
                    SettingsRequested?.Invoke();
                }

                break;
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
