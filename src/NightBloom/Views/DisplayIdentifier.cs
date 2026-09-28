using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NightBloom.Localization;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace NightBloom.Views;

/// <summary>Affiche brièvement un repère plein écran sur chaque moniteur, comme les Paramètres Windows.</summary>
public static class DisplayIdentifier
{
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;

    public static void ShowAll(IReadOnlyList<(string GdiDeviceName, string Label, bool Highlighted)> targets, TimeSpan duration)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var windows = new List<Window>();
        foreach (var (gdiDeviceName, label, highlighted) in targets)
        {
            var screen = screens.FirstOrDefault(s => string.Equals(s.DeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
            if (screen is null) continue;
            windows.Add(Create(screen.Bounds, label, highlighted));
        }
        if (windows.Count == 0) return;

        var timer = new DispatcherTimer { Interval = duration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            foreach (var window in windows) window.Close();
        };
        timer.Start();
    }

    private static Window Create(System.Drawing.Rectangle bounds, string label, bool highlighted)
    {
        var bloom = new LinearGradientBrush(
            [new GradientStop(Hex("#FFFCF2"), 0), new GradientStop(Hex("#F2733F"), 0.55), new GradientStop(Hex("#EB5E28"), 1)],
            new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        var window = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            Topmost = true,
            ResizeMode = ResizeMode.NoResize,
            IsHitTestVisible = false,
            Focusable = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x25, 0x24, 0x22)),
                BorderBrush = highlighted ? bloom : new SolidColorBrush(Hex("#403D39")),
                BorderThickness = new Thickness(highlighted ? 5 : 3),
                CornerRadius = new CornerRadius(28),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(72, 36, 72, 44),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = label,
                            FontSize = 180,
                            FontWeight = FontWeights.SemiBold,
                            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
                            Foreground = highlighted ? bloom : new SolidColorBrush(Hex("#FFFCF2")),
                            HorizontalAlignment = HorizontalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = Loc.T(highlighted ? "Identify.Shortcut" : "Identify.Detected"),
                            FontSize = 22,
                            Foreground = new SolidColorBrush(Hex("#CCC5B9")),
                            HorizontalAlignment = HorizontalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = "NightBloom",
                            FontSize = 13,
                            Margin = new Thickness(0, 10, 0, 0),
                            Foreground = new SolidColorBrush(Hex("#8E887E")),
                            HorizontalAlignment = HorizontalAlignment.Center
                        }
                    }
                }
            }
        };

        window.Show();
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowPos(handle, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoActivate | SwpShowWindow);
        return window;
    }

    private static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
