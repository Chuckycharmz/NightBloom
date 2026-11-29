using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using NightBloom.Localization;
using NightBloom.Models;
using Binding = System.Windows.Data.Binding;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace NightBloom.Common;

/// <summary>Traduit un <see cref="StatusTone"/> en pinceau; le paramètre "soft" renvoie la teinte de fond.</summary>
public sealed class ToneToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush NeutralText = Frozen("#A5A79B");
    private static readonly SolidColorBrush PositiveText = Frozen("#9CC47F");
    private static readonly SolidColorBrush WarningText = Frozen("#E9B44C");
    private static readonly SolidColorBrush NegativeText = Frozen("#FF6B6B");
    private static readonly SolidColorBrush NeutralSoft = Frozen("#181817");
    private static readonly SolidColorBrush PositiveSoft = Frozen("#151A12");
    private static readonly SolidColorBrush WarningSoft = Frozen("#1C1912");
    private static readonly SolidColorBrush NegativeSoft = Frozen("#1E1414");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var tone = value is StatusTone status ? status : StatusTone.Neutral;
        var soft = string.Equals(parameter as string, "soft", StringComparison.OrdinalIgnoreCase);
        return tone switch
        {
            StatusTone.Positive => soft ? PositiveSoft : PositiveText,
            StatusTone.Warning => soft ? WarningSoft : WarningText,
            StatusTone.Negative => soft ? NegativeSoft : NegativeText,
            _ => soft ? NeutralSoft : NeutralText
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

/// <summary>Visible quand la valeur est non nulle et non vide; "invert" inverse la règle.</summary>
public sealed class PresenceToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var present = value switch
        {
            null => false,
            string text => !string.IsNullOrWhiteSpace(text),
            bool flag => flag,
            int count => count > 0,
            _ => true
        };
        if (string.Equals(parameter as string, "invert", StringComparison.OrdinalIgnoreCase)) present = !present;
        return present ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class BooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is true;
        if (string.Equals(parameter as string, "invert", StringComparison.OrdinalIgnoreCase)) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Visible;
}

/// <summary>Vrai quand la valeur vaut le paramètre; sert aux boutons radio liés à une énumération ou un index.</summary>
public sealed class EqualsToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null) return Binding.DoNothing;
        var text = parameter.ToString()!;
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (type.IsEnum) return Enum.Parse(type, text, true);
        if (type == typeof(int)) return int.Parse(text, CultureInfo.InvariantCulture);
        return text;
    }
}

/// <summary>Associe un état métier à son icône Lucide.</summary>
public sealed class IconSelectorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value switch
        {
            GameRuntimeStatus.Running => "IconPlay",
            GameRuntimeStatus.Missing => "IconFileQuestion",
            GameRuntimeStatus.Inaccessible => "IconLock",
            GameRuntimeStatus.Stopped => "IconTimer",
            GameHdrAction.Enable => "IconSun",
            GameHdrAction.Disable => "IconMoon",
            GameHdrAction.NoChange => "IconMinus",
            StatusTone.Positive => "IconCircleCheck",
            StatusTone.Warning => "IconWarning",
            StatusTone.Negative => "IconAlert",
            StatusTone.Neutral => "IconInfo",
            _ => null
        };
        return key is null ? null : System.Windows.Application.Current.TryFindResource(key);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Icône haute définition d'un exécutable, mise en cache par chemin.</summary>
public sealed class ExecutableIconConverter : IValueConverter
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string path || string.IsNullOrWhiteSpace(path)) return null;
        if (Cache.TryGetValue(path, out var cached)) return cached;
        var image = Load(path);
        Cache[path] = image;
        return image;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;

    private static System.Windows.Media.Imaging.BitmapSource? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var icon = System.Drawing.Icon.ExtractIcon(path, 0, 64) ?? System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon is null) return null;
            var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

/// <summary>Nom lisible du moniteur ciblé par un profil: [identifiant, liste des écrans].</summary>
public sealed class MonitorNameConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var id = values.ElementAtOrDefault(0) as string;
        if (string.IsNullOrWhiteSpace(id)) return Loc.T("Monitor.None");
        var match = (values.ElementAtOrDefault(1) as IEnumerable<ViewModels.DisplayViewModel>)?
            .FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
        return match?.FriendlyName ?? Loc.T("Monitor.Disconnected");
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => [];
}

/// <summary>Insère la valeur dans le texte localisé dont la clé est passée en paramètre.</summary>
public sealed class LocFormatConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Loc.F(parameter as string ?? string.Empty, value);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
