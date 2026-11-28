using System.Globalization;
using System.Windows;

namespace NightBloom.Localization;

public sealed record LanguageOption(string Code, string Name);

/// <summary>Textes de l'interface: dictionnaire XAML fusionné dans l'application (DynamicResource) et lu aussi depuis le code.</summary>
public static class Loc
{
    private static ResourceDictionary? _merged;
    private static Dictionary<string, string> _strings = [];

    public static IReadOnlyList<LanguageOption> Languages { get; } = [new("fr", "Français"), new("en", "English")];

    /// <summary>Langue de Windows quand l'utilisateur n'a rien choisi : français si Windows est en français, sinon anglais.</summary>
    public static string WindowsLanguage(CultureInfo? culture = null) =>
        (culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName == "fr" ? "fr" : "en";

    public static string Current { get; private set; } = WindowsLanguage();

    public static string Normalize(string? code) =>
        Languages.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))?.Code ?? WindowsLanguage();

    /// <summary>À appeler sur le fil de l'interface; la copie en mémoire reste lisible depuis les autres fils.</summary>
    public static void Apply(string? code)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        code = Normalize(code);
        if (_merged is not null && code == Current) return;
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"/NightBloom;component/Localization/Strings.{code}.xaml", UriKind.Relative)
        };
        if (_merged is not null) app.Resources.MergedDictionaries.Remove(_merged);
        app.Resources.MergedDictionaries.Add(dictionary);
        _merged = dictionary;
        _strings = dictionary.Keys.OfType<string>().ToDictionary(key => key, key => dictionary[key] as string ?? key);
        Current = code;
    }

    public static string T(string key) => _strings.TryGetValue(key, out var value) ? value : key;

    /// <summary>Charge des textes déjà lus, sans dictionnaire WPF (hôtes sans Application, tests).</summary>
    public static void Load(string code, IReadOnlyDictionary<string, string> strings)
    {
        _strings = new Dictionary<string, string>(strings, StringComparer.Ordinal);
        Current = Normalize(code);
    }

    public static string F(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);
}
