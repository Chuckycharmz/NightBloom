using System.Windows;
using System.Windows.Media;
using Control = System.Windows.Controls.Control;

namespace NightBloom.Controls;

/// <summary>Icône vectorielle au trait, dessinée sur une grille 24x24 et mise à l'échelle sans perte.</summary>
public sealed class AppIcon : Control
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(AppIcon), new PropertyMetadata(null));

    public static readonly DependencyProperty StrokeWidthProperty = DependencyProperty.Register(
        nameof(StrokeWidth), typeof(double), typeof(AppIcon), new PropertyMetadata(2.0));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(System.Windows.Media.Brush), typeof(AppIcon), new PropertyMetadata(null));

    static AppIcon() => DefaultStyleKeyProperty.OverrideMetadata(typeof(AppIcon), new FrameworkPropertyMetadata(typeof(AppIcon)));

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double StrokeWidth
    {
        get => (double)GetValue(StrokeWidthProperty);
        set => SetValue(StrokeWidthProperty, value);
    }

    public System.Windows.Media.Brush? Fill
    {
        get => (System.Windows.Media.Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }
}
