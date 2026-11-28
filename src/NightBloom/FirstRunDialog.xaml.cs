using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using NightBloom.Localization;
using NightBloom.Services;

namespace NightBloom;

/// <summary>Bilan HDR des écrans : affiché au premier lancement puis depuis Réglages. Lecture seule, rien n'est modifié.</summary>
public partial class FirstRunDialog : Window
{
    private FirstRunDialog(IReadOnlyList<HdrCapabilityRow> report)
    {
        InitializeComponent();
        Rows = report.Select(row => new Item(row, this)).ToArray();
        Summary = HdrCapabilityReport.Outcome(report) switch
        {
            HdrReportOutcome.NoDisplay => Loc.T("FirstRun.NoDisplay"),
            HdrReportOutcome.NoneCompatible => Loc.T("FirstRun.NoneCompatible"),
            _ => Loc.F("FirstRun.SomeCompatible", report.Count(row => row.Supported), report.Count)
        };
        DataContext = this;
        Loaded += (_, _) => CloseButton.Focus();
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    public IReadOnlyList<Item> Rows { get; }
    public bool HasRows => Rows.Count > 0;
    public string Summary { get; }

    public static void ShowReport(Window owner, IReadOnlyList<HdrCapabilityRow> report)
    {
        var dialog = new FirstRunDialog(report);
        if (owner.IsVisible) dialog.Owner = owner;
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.ShowDialog();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    public sealed class Item
    {
        internal Item(HdrCapabilityRow row, FrameworkElement resources)
        {
            Name = row.DisplayName;
            Supported = row.Supported;
            CapabilityText = Loc.T(row.Supported ? "Capability.Supported" : "FirstRun.NotAvailable");
            StateText = Loc.T(row.Enabled ? "State.Enabled" : "State.Disabled");
            AccessibleText = row.Supported ? $"{Name}, {CapabilityText}, {StateText}" : $"{Name}, {CapabilityText}";
            Icon = (Geometry)resources.FindResource(row.Supported ? "IconMonitorCheck" : "IconMonitorOff");
            IconBrush = (System.Windows.Media.Brush)resources.FindResource(row.Enabled ? "SuccessBrush" : row.Supported ? "AccentTextBrush" : "SubtleBrush");
        }

        public string Name { get; }
        public bool Supported { get; }
        public string CapabilityText { get; }
        public string StateText { get; }
        public string AccessibleText { get; }
        public Geometry Icon { get; }
        public System.Windows.Media.Brush IconBrush { get; }
    }
}
