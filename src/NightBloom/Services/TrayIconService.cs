using System.Drawing;
using System.ComponentModel;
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
    private readonly Icon _hdrOnIcon = LoadTrayIcon("NightBloom.Tray_HDR_On.ico");
    private readonly Icon _hdrOffIcon = LoadTrayIcon("NightBloom.Tray_HDR_Off.ico");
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
            Icon = _hdrOffIcon,
            Visible = true,
            ContextMenuStrip = _menu
        };
        _icon.DoubleClick += (_, _) => _window.Dispatcher.Invoke(_window.ActivateFromTray);
        _menu.Items.Add(new ToolStripMenuItem(Loc.T("Tray.Loading")) { Enabled = false });
        _menu.Opening += OnMenuOpening;
        _ = RefreshCacheAsync();
    }

    public void ShowHdrNotification(DisplayInfo display, HdrOperationResult result)
    {
        _ = RefreshCacheAsync();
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
        _icon.Dispose();
        _hdrOnIcon.Dispose();
        _hdrOffIcon.Dispose();
    }

    private async Task RebuildMenuAsync()
    {
        try
        {
            _cache = await _displays.GetDisplaysAsync();
            UpdateIcon();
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
        try
        {
            _cache = await _displays.GetDisplaysAsync();
            UpdateIcon();
        }
        catch (Exception ex) { _logger.LogError("Relecture de l’état HDR pour le menu impossible.", ex); }
    }

    /// <summary>Orange flower while HDR is on for any display, grey otherwise; the tooltip says which.</summary>
    private void UpdateIcon()
    {
        if (!_icon.Visible) return;
        var on = _cache.Any(d => d.HdrState == HdrState.Enabled);
        _icon.Icon = on ? _hdrOnIcon : _hdrOffIcon;
        _icon.Text = $"NightBloom · HDR {Loc.T(on ? "State.Enabled" : "State.Disabled")}";
    }

    private static Icon LoadTrayIcon(string resourceName)
    {
        using var stream = typeof(TrayIconService).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded icon {resourceName}.");
        return new Icon(stream, SystemInformation.SmallIconSize);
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
