using Microsoft.Win32;

namespace NightBloom.Services;

/// <summary>Valeurs de la clé Run de l'utilisateur; isolées pour être remplaçables en test.</summary>
public interface IRunKeyStore
{
    string? Read(string name);
    void Write(string name, string value);
    void Delete(string name);
}

public sealed class RegistryRunKeyStore : IRunKeyStore
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? Read(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return key?.GetValue(name) as string;
    }

    public void Write(string name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void Delete(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        key?.DeleteValue(name, false);
    }
}

public sealed class StartupService : IStartupService
{
    private const string ValueName = AppPaths.ProductName;
    private const string LegacyValueName = "HDRGameSwitcher";

    private readonly IAppLogger _logger;
    private readonly IRunKeyStore _store;
    private readonly string _executablePath;

    public StartupService(IAppLogger logger, IRunKeyStore? store = null, string? executablePath = null)
    {
        _logger = logger;
        _store = store ?? new RegistryRunKeyStore();
        _executablePath = executablePath
            ?? Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, $"{AppPaths.ProductName}.exe");
    }

    private string ExpectedCommand => $"\"{_executablePath}\" --minimized";

    /// <summary>L'entrée de l'ancien nom pointe vers un exécutable renommé: elle est remplacée sans perdre le choix de l'utilisateur.</summary>
    public void MigrateLegacyEntry()
    {
        try
        {
            if (_store.Read(LegacyValueName) is null) return;
            _store.Delete(LegacyValueName);
            _store.Write(ValueName, ExpectedCommand);
            _logger.Info("Démarrage automatique migré vers NightBloom.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _logger.LogError("Migration du démarrage automatique impossible.", ex);
        }
    }

    /// <summary>L'EXE portable a été déplacé après l'activation : l'entrée existante est réécrite vers l'emplacement actuel.
    /// Jamais depuis une build de développement, pour ne pas détourner l'entrée de l'EXE réellement utilisé.</summary>
    public bool RepairMovedEntry()
    {
        if (!IsPublishedApp(_executablePath))
        {
            _logger.Info("Build de développement : l’entrée de démarrage automatique n’est pas réécrite.");
            return false;
        }
        try
        {
            var current = _store.Read(ValueName);
            if (current is null || string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase)) return false;
            _store.Write(ValueName, ExpectedCommand);
            _logger.Info("Démarrage automatique mis à jour vers le nouvel emplacement de NightBloom.");
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _logger.LogError("Mise à jour du chemin de démarrage automatique impossible.", ex);
            return false;
        }
    }

    public bool IsEnabled() => string.Equals(_store.Read(ValueName), ExpectedCommand, StringComparison.OrdinalIgnoreCase);

    /// <summary>EXE publié en fichier unique : hors d'un dossier bin\ et sans NightBloom.dll à côté.</summary>
    public static bool IsPublishedApp(string executablePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? string.Empty;
        var inBin = directory.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase));
        return !inBin && !File.Exists(Path.Combine(directory, $"{AppPaths.ProductName}.dll"));
    }

    /// <summary>N'écrit que si l'état change : une entrée pointant vers une autre copie n'est pas supprimée par simple enregistrement.</summary>
    public void SetEnabled(bool enabled)
    {
        if (IsEnabled() == enabled) return;
        if (enabled) _store.Write(ValueName, ExpectedCommand);
        else _store.Delete(ValueName);
        if (IsEnabled() != enabled) throw new InvalidOperationException("Windows n’a pas confirmé la modification du démarrage automatique.");
        _logger.Info(enabled ? "Démarrage automatique activé." : "Démarrage automatique désactivé.");
    }
}
