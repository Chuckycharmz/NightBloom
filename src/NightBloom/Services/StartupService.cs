using Microsoft.Win32;

namespace NightBloom.Services;

public sealed class StartupService(IAppLogger logger) : IStartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = AppPaths.ProductName;
    private const string LegacyValueName = "HDRGameSwitcher";

    /// <summary>L'entrée de l'ancien nom pointe vers un exécutable renommé: elle est remplacée sans perdre le choix de l'utilisateur.</summary>
    public void MigrateLegacyEntry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key?.GetValue(LegacyValueName) is null) return;
            key.DeleteValue(LegacyValueName, false);
            key.SetValue(ValueName, ExpectedCommand, RegistryValueKind.String);
            logger.Info("Démarrage automatique migré vers NightBloom.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            logger.LogError("Migration du démarrage automatique impossible.", ex);
        }
    }

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return string.Equals(key?.GetValue(ValueName) as string, ExpectedCommand, StringComparison.OrdinalIgnoreCase);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (enabled) key.SetValue(ValueName, ExpectedCommand, RegistryValueKind.String);
        else key.DeleteValue(ValueName, false);
        if (IsEnabled() != enabled) throw new InvalidOperationException("Windows n’a pas confirmé la modification du démarrage automatique.");
        logger.Info(enabled ? "Démarrage automatique activé." : "Démarrage automatique désactivé.");
    }

    private static string ExpectedCommand => $"\"{Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, $"{AppPaths.ProductName}.exe")}\" --minimized";
}
