namespace NightBloom.Services;

public static class AppPaths
{
    public const string ProductName = "NightBloom";
    private const string LegacyFolderName = "HDRGameSwitcher";

    public static string DataRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductName);

    /// <summary>Reprend les paramètres et profils enregistrés sous l'ancien nom HDR Game Switcher, une seule fois.</summary>
    public static void MigrateLegacyData()
    {
        try
        {
            var target = Path.Combine(DataRoot, "settings.json");
            if (File.Exists(target)) return;
            var legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyFolderName, "settings.json");
            if (!File.Exists(legacy)) return;
            Directory.CreateDirectory(DataRoot);
            File.Copy(legacy, target, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sans migration, l'application démarre simplement avec les valeurs par défaut.
        }
    }
}
