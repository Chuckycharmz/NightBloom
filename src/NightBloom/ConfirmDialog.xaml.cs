using System.Windows;
using System.Windows.Input;

namespace NightBloom;

/// <summary>Demande de confirmation aux couleurs de l'application, à la place de la MessageBox système.</summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(string heading, string message, string confirmText, bool destructive)
    {
        Heading = heading;
        Message = message;
        ConfirmText = confirmText;
        InitializeComponent();
        DataContext = this;
        if (destructive)
        {
            ConfirmButton.Style = (Style)FindResource("DangerButton");
        }
        else
        {
            ConfirmButton.Style = (Style)FindResource("PrimaryButton");
            ConfirmButton.IsDefault = true;
            IconShell.Background = (System.Windows.Media.Brush)FindResource("AccentSoftBrush");
            IconShell.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBorderBrush");
            Glyph.Data = (System.Windows.Media.Geometry)FindResource("IconInfo");
            Glyph.Foreground = (System.Windows.Media.Brush)FindResource("AccentTextBrush");
        }
        // Une action destructrice ne doit jamais être validée par un simple appui sur Entrée.
        Loaded += (_, _) => (destructive ? CancelButton : ConfirmButton).Focus();
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    public string Heading { get; }
    public string Message { get; }
    public string ConfirmText { get; }

    public static bool Ask(Window owner, string heading, string message, string confirmText, bool destructive = false)
    {
        var dialog = new ConfirmDialog(heading, message, confirmText, destructive) { Owner = owner };
        return dialog.ShowDialog() == true;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
