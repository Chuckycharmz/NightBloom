using System.Drawing;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NightBloom.Localization;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly MainWindow _window;
    private readonly IDisplayService _displays;
    private readonly IHdrService _hdr;
    private readonly AppSettings _settings;
    private readonly IAppLogger _logger;
    private readonly Func<Task> _quit;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu = new();
    private IReadOnlyList<DisplayInfo> _cache = [];
    private bool _allowMenuOpen;

    public TrayIconService(MainWindow window, IDisplayService displays, IHdrService hdr, AppSettings settings, IAppLogger logger, Func<Task> quit)
    {
        _window = window;
        _displays = displays;
        _hdr = hdr;
        _settings = settings;
        _logger = logger;
        _quit = quit;
        ToolStripManager.Renderer = new NightMenuRenderer();
        _menu.ShowImageMargin = false;
        _menu.Padding = new Padding(2, 4, 2, 4);
        _icon = new NotifyIcon
        {
            Text = "NightBloom",
            Icon = CreateIcon(),
            Visible = true,
            ContextMenuStrip = _menu
        };
        _icon.DoubleClick += (_, _) => _window.Dispatcher.Invoke(_window.ActivateFromTray);
        _menu.Items.Add(new ToolStripMenuItem(Loc.T("Tray.Loading")) { Enabled = false });
        _menu.Opening += OnMenuOpening;
    }

    public void ShowHdrNotification(DisplayInfo display, HdrOperationResult result)
    {
        if (!_settings.ShowNotifications) return;
        _icon.ShowBalloonTip(3000, "NightBloom",
            result.Success
                ? Loc.F("Status.HdrResult", display.FriendlyName, Loc.T(result.State == HdrState.Enabled ? "State.Enabled" : "State.Disabled"))
                : Loc.F("Tray.Failed", display.FriendlyName, result.Message),
            result.Success ? ToolTipIcon.Info : ToolTipIcon.Error);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _menu.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }

    private async Task RebuildMenuAsync()
    {
        try
        {
            _cache = await _displays.GetDisplaysAsync();
            BuildMenu(_cache);
        }
        catch (Exception ex)
        {
            _logger.LogError("Impossible d’actualiser le menu de notification.", ex);
            _menu.Items.Clear();
            _menu.Items.Add(new ToolStripMenuItem(Loc.T("Tray.Unavailable")) { Enabled = false });
            _menu.Items.Add(Loc.T("Tray.Open"), null, (_, _) => _window.Dispatcher.Invoke(_window.ActivateFromTray));
            _menu.Items.Add(Loc.T("Tray.Quit"), null, async (_, _) => await _quit());
        }
    }

    private void BuildMenu(IReadOnlyList<DisplayInfo> current)
    {
        var selected = _displays.SelectDisplay(current, _settings.DefaultMonitorId);
        _menu.Items.Clear();
        _menu.Items.Add(new ToolStripMenuItem(selected is null ? Loc.T("Tray.NoMonitor") : $"{selected.FriendlyName} — {selected.StateText}") { Enabled = false });
        _menu.Items.Add(new ToolStripSeparator());
        AddAction(Loc.T("Action.Enable"), selected, true);
        AddAction(Loc.T("Action.Disable"), selected, false);
        var toggle = new ToolStripMenuItem(Loc.T("Tray.Toggle")) { Enabled = selected?.CanControlHdr == true };
        toggle.Click += async (_, _) => { if (selected is not null) await ChangeAsync(selected, selected.HdrState != HdrState.Enabled); };
        _menu.Items.Add(toggle);
        if (current.Count > 1)
        {
            var monitors = new ToolStripMenuItem(Loc.T("Tray.Monitors"));
            foreach (var display in current)
            {
                var item = new ToolStripMenuItem($"{display.FriendlyName} — {display.StateText}") { Enabled = display.CanControlHdr };
                item.DropDownItems.Add(Loc.T("Tray.On"), null, async (_, _) => await ChangeAsync(display, true));
                item.DropDownItems.Add(Loc.T("Tray.Off"), null, async (_, _) => await ChangeAsync(display, false));
                item.DropDownItems.Add(Loc.T("Tray.Switch"), null, async (_, _) => await ChangeAsync(display, display.HdrState != HdrState.Enabled));
                monitors.DropDownItems.Add(item);
            }
            _menu.Items.Add(monitors);
        }
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(Loc.T("Tray.Open"), null, (_, _) => _window.Dispatcher.Invoke(_window.ActivateFromTray));
        _menu.Items.Add(Loc.T("Tray.Quit"), null, async (_, _) => await _quit());
    }

    private async void OnMenuOpening(object? sender, CancelEventArgs e)
    {
        if (_allowMenuOpen)
        {
            _allowMenuOpen = false;
            return;
        }
        e.Cancel = true;

        // Le menu s'ouvre tout de suite avec le dernier état connu; la relecture suit en arrière-plan.
        if (_cache.Count > 0)
        {
            BuildMenu(_cache);
            if (!_icon.Visible) return;
            _allowMenuOpen = true;
            _menu.Show(Cursor.Position);
            await RefreshCacheAsync();
            return;
        }

        await RebuildMenuAsync();
        if (!_icon.Visible) return;
        _allowMenuOpen = true;
        _menu.Show(Cursor.Position);
    }

    private async Task RefreshCacheAsync()
    {
        try { _cache = await _displays.GetDisplaysAsync(); }
        catch (Exception ex) { _logger.LogError("Relecture de l’état HDR pour le menu impossible.", ex); }
    }

    private void AddAction(string text, DisplayInfo? display, bool enabled)
    {
        var item = new ToolStripMenuItem(text) { Enabled = display?.CanControlHdr == true };
        item.Click += async (_, _) => { if (display is not null) await ChangeAsync(display, enabled); };
        _menu.Items.Add(item);
    }

    private async Task ChangeAsync(DisplayInfo display, bool enabled)
    {
        var result = await _hdr.SetStateAsync(display, enabled);
        ShowHdrNotification(display, result);
        await RefreshCacheAsync();
        var refresh = _window.Dispatcher.InvokeAsync(_window.RefreshDisplaysAsync);
        await refresh.Task.Unwrap();
    }

    private static Icon CreateIcon()
    {
        var executablePath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(executablePath))
        {
            var associatedIcon = Icon.ExtractAssociatedIcon(executablePath);
            if (associatedIcon is not null)
            {
                using (associatedIcon)
                {
                    return (Icon)associatedIcon.Clone();
                }
            }
        }

        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            using var background = new SolidBrush(Color.FromArgb(235, 94, 40));
            graphics.FillRoundedRectangle(background, new RectangleF(1, 3, 30, 22), 5);
            using var screen = new SolidBrush(Color.FromArgb(37, 36, 34));
            graphics.FillRoundedRectangle(screen, new RectangleF(4, 6, 24, 16), 3);
            using var font = new Font("Segoe UI", 7, FontStyle.Bold, GraphicsUnit.Pixel);
            using var text = new SolidBrush(Color.White);
            graphics.DrawString("HDR", font, text, new PointF(7, 10));
            using var stand = new Pen(Color.FromArgb(235, 94, 40), 3);
            graphics.DrawLine(stand, 16, 24, 16, 29);
            graphics.DrawLine(stand, 10, 29, 22, 29);
        }
        var handle = bitmap.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}

internal sealed class NightMenuRenderer() : ToolStripProfessionalRenderer(new NightColorTable())
{
    private static readonly Color Text = Color.FromArgb(255, 252, 242);
    private static readonly Color Muted = Color.FromArgb(204, 197, 185);

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Text : Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Muted;
        base.OnRenderArrow(e);
    }

    private sealed class NightColorTable : ProfessionalColorTable
    {
        private static readonly Color Background = Color.FromArgb(37, 36, 34);
        private static readonly Color Hover = Color.FromArgb(64, 61, 57);
        private static readonly Color Border = Color.FromArgb(87, 83, 76);

        public override Color ToolStripDropDownBackground => Background;
        public override Color ImageMarginGradientBegin => Background;
        public override Color ImageMarginGradientMiddle => Background;
        public override Color ImageMarginGradientEnd => Background;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Background;
    }
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, RectangleF bounds, float radius)
    {
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        var d = radius * 2;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        graphics.FillPath(brush, path);
    }
}
