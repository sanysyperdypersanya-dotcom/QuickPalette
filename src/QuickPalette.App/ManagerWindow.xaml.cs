using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Input;

namespace QuickPalette.App;

/// <summary>Code-behind for the management window: pickers, key capture and event forwarding to ManagerViewModel.</summary>
public partial class ManagerWindow : Window
{
    private readonly ManagerViewModel _viewModel;

    public ManagerWindow(ManagerViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = viewModel;
    }

    public ManagerViewModel ViewModel => _viewModel;

    private void OnNewItem(object sender, RoutedEventArgs e) => _viewModel.Catalog.NewItem();

    private void OnSaveItem(object sender, RoutedEventArgs e) => _viewModel.Catalog.Save();

    private void OnDeleteSelectedItem(object sender, RoutedEventArgs e) => _viewModel.Catalog.Delete();

    private void OnBrowseTarget(object sender, RoutedEventArgs e)
    {
        var catalog = _viewModel.Catalog;
        switch (catalog.Kind)
        {
            case Core.Catalog.ItemKind.Folder:
            case Core.Catalog.ItemKind.Project:
            {
                var selected = PickFolder(catalog.Kind == Core.Catalog.ItemKind.Project ? "Виберіть теку проєкту" : "Виберіть папку");
                if (selected is not null)
                {
                    catalog.Target = selected;
                }

                break;
            }

            case Core.Catalog.ItemKind.File:
            case Core.Catalog.ItemKind.Script:
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = catalog.Kind == Core.Catalog.ItemKind.File ? "Виберіть файл" : "Виберіть скрипт",
                    Filter = catalog.Kind == Core.Catalog.ItemKind.File
                        ? "Зображення та документи|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.svg;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.pdf;*.txt;*.rtf;*.csv;*.md;*.one|Усі файли|*.*"
                        : "Скрипти|*.ps1;*.cmd;*.bat;*.py;*.js|Усі файли|*.*",
                    CheckFileExists = true,
                };
                if (dialog.ShowDialog(this) == true)
                {
                    catalog.Target = dialog.FileName;
                    if (string.IsNullOrWhiteSpace(catalog.Name))
                    {
                        catalog.Name = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
                    }
                }

                break;
            }

            default:
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Виберіть програму",
                    Filter = "Програми|*.exe;*.lnk;*.bat;*.cmd;*.com|Усі файли|*.*",
                    CheckFileExists = true,
                };
                if (dialog.ShowDialog(this) == true)
                {
                    catalog.Target = dialog.FileName;
                    if (string.IsNullOrWhiteSpace(catalog.Name))
                    {
                        catalog.Name = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
                    }
                }

                break;
            }
        }
    }

    private void OnAddScanRoot(object sender, RoutedEventArgs e)
    {
        var selected = PickFolder("Виберіть теку для сканування проєктів і скриптів");
        if (selected is not null)
        {
            _viewModel.Settings.AddScanRoot(selected);
            _viewModel.ClearMessages();
        }
    }

    private void OnBrowseScanRoot(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ScanRootViewModel root)
        {
            return;
        }

        var selected = PickFolder("Виберіть теку для сканування");
        if (selected is not null)
        {
            root.Path = selected;
            _viewModel.ClearMessages();
        }
    }

    private void OnRemoveScanRoot(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ScanRootViewModel root)
        {
            _viewModel.Settings.ScanRoots.Remove(root);
            _viewModel.ClearMessages();
        }
    }

    private void OnSaveSettings(object sender, RoutedEventArgs e) => _viewModel.SaveSettings();

    private async void OnSaveAndRescan(object sender, RoutedEventArgs e) =>
        await _viewModel.SaveAndRescanAsync();

    private void OnAutostartClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox box)
        {
            _viewModel.SetAutostart(box.IsChecked == true);
        }
    }

    private void OnOpenDataFolder(object sender, RoutedEventArgs e) => _viewModel.OpenDataFolder();

    private void OnOpenLogsFolder(object sender, RoutedEventArgs e) => _viewModel.OpenLogFolder();

    private void OnResetHotkey(object sender, RoutedEventArgs e)
    {
        _viewModel.Settings.Hotkey = HotkeyGesture.DefaultText;
        HotkeyCaptureHint.Text = $"Відновлено типову комбінацію {HotkeyGesture.DefaultText}. Збережіть налаштування.";
        _viewModel.ClearMessages();
        HotkeyBox.Focus();
    }

    private void OnHotkeyPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifierKey(key))
        {
            e.Handled = true;
            return;
        }

        if (key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            return;
        }

        e.Handled = true;
        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        var modifiers = ToHotkeyModifiers(Keyboard.Modifiers);
        if (!HotkeyGesture.TryFromVirtualKey(modifiers, virtualKey, out var gesture, out var error))
        {
            HotkeyCaptureHint.Text = error ?? "Цю комбінацію не можна використати.";
            return;
        }

        _viewModel.Settings.Hotkey = gesture!.Format();
        HotkeyCaptureHint.Text = $"Захоплено: {gesture.Format()}. Натисніть «Зберегти налаштування», щоб застосувати.";
        _viewModel.ClearMessages();
    }

    private static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static HotkeyModifiers ToHotkeyModifiers(ModifierKeys modifiers)
    {
        var result = HotkeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= HotkeyModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= HotkeyModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= HotkeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= HotkeyModifiers.Windows;
        return result;
    }

    private string? PickFolder(string description)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }
}
