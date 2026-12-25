using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuickPalette.App;

/// <summary>Tray icon and its menu. Errors, menu clicks and balloons are marshalled by the caller.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _manageItem;
    private readonly ToolStripMenuItem _rescanItem;
    private readonly ToolStripMenuItem _autostartItem;

    public TrayService()
    {
        var menu = new ContextMenuStrip();

        var showItem = new ToolStripMenuItem("Показати");
        showItem.Font = new Font(showItem.Font, FontStyle.Bold);
        showItem.Click += (_, _) => ShowRequested?.Invoke();

        _manageItem = new ToolStripMenuItem("Керування…") { Enabled = false };
        _manageItem.Click += (_, _) => ManageRequested?.Invoke();

        _rescanItem = new ToolStripMenuItem("Пересканувати") { Enabled = false };
        _rescanItem.Click += (_, _) => RescanRequested?.Invoke();

        _autostartItem = new ToolStripMenuItem("Автозапуск") { Enabled = false };
        _autostartItem.Click += (_, _) => AutostartToggleRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("Вихід");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_manageItem);
        menu.Items.Add(_rescanItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_autostartItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _icon = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "QuickPalette",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowRequested?.Invoke();
            }
        };
    }

    public event Action? ShowRequested;

    public event Action? ManageRequested;

    public event Action? RescanRequested;

    public event Action? AutostartToggleRequested;

    public event Action? ExitRequested;

    public void EnableManagement() => _manageItem.Enabled = true;

    public void EnableRescan() => _rescanItem.Enabled = true;

    public void EnableAutostart(bool enabled, bool isChecked)
    {
        _autostartItem.Enabled = enabled;
        _autostartItem.Checked = isChecked;
    }

    public void ShowBalloon(string title, string text, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _icon.ShowBalloonTip(5000, title, text, icon);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var executable = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                var icon = Icon.ExtractAssociatedIcon(executable);
                if (icon is not null)
                {
                    return icon;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            // Fall back to the generic icon below.
        }

        return SystemIcons.Application;
    }
}
