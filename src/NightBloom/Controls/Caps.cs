using System.Globalization;
using System.Windows;
using TextBlock = System.Windows.Controls.TextBlock;

namespace NightBloom.Controls;

/// <summary>
/// Étiquette en MAJUSCULES : WPF n'a pas de text-transform. Accepte une DynamicResource, donc suit le changement de langue.
/// </summary>
public static class Caps
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(Caps), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);
    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is TextBlock text) text.Text = (e.NewValue as string)?.ToUpper(CultureInfo.CurrentUICulture) ?? string.Empty;
    }
}
