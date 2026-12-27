using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Input;
using QuickPalette.Core.Localization;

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
                var selected = PickFolder(catalog.Kind == Core.Catalog.ItemKind.Project
                    ? L10n.T("Виберіть теку проєкту", "Choose the project folder")
                    : L10n.T("Виберіть папку", "Choose a folder"));
                if (selected is not null)
                {
                    catalog.Target = selected;
                }

                break;
            }

            case Core.Catalog.ItemKind.File:
            case Core.Catalog.ItemKind.Script:
            {
                var isFile = catalog.Kind == Core.Catalog.ItemKind.File;
                var allFiles = L10n.T("Усі файли", "All files");
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = isFile
                        ? L10n.T("Виберіть файл", "Choose a file")
                        : L10n.T("Виберіть скрипт", "Choose a script"),
                    Filter = isFile
                        ? L10n.T(
                            "Зображення та документи|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.svg;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.pdf;*.txt;*.rtf;*.csv;*.md;*.one",
                            "Images and documents|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.svg;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.pdf;*.txt;*.rtf;*.csv;*.md;*.one")
                          + $"|{allFiles}|*.*"
                        : L10n.T(
                            "Скрипти|*.ps1;*.cmd;*.bat;*.py;*.js",
                            "Scripts|*.ps1;*.cmd;*.bat;*.py;*.js")
                          + $"|{allFiles}|*.*",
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
                    Title = L10n.T("Виберіть програму", "Choose an application"),
                    Filter = L10n.T(
                        "Програми|*.exe;*.lnk;*.bat;*.cmd;*.com",
                        "Programs|*.exe;*.lnk;*.bat;*.cmd;*.com") + $"|{L10n.T("Усі файли", "All files")}|*.*",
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
        var selected = PickFolder(L10n.T(
            "Виберіть теку для сканування проєктів і скриптів",
            "Choose a folder to scan for projects and scripts"));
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

        var selected = PickFolder(L10n.T("Виберіть теку для сканування", "Choose a folder to scan"));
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
        HotkeyCaptureHint.Text = L10n.F(
            "Відновлено типову комбінацію {0}. Збережіть налаштування.",
            "Restored the default combination {0}. Save settings.",
            HotkeyGesture.DefaultText);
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
            HotkeyCaptureHint.Text = error ?? L10n.T("Цю комбінацію не можна використати.", "This combination cannot be used.");
            return;
        }

        _viewModel.Settings.Hotkey = gesture!.Format();
        HotkeyCaptureHint.Text = L10n.F(
            "Захоплено: {0}. Натисніть «Зберегти налаштування», щоб застосувати.",
            "Captured: {0}. Press “Save settings” to apply.",
            gesture.Format());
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
