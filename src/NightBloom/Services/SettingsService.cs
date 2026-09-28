using System.Text.Json;
using System.Text.Json.Serialization;
using NightBloom.Models;

namespace NightBloom.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly IAppLogger _logger;

    public SettingsService(IAppLogger logger, string? baseDirectory = null)
    {
        _logger = logger;
        var root = baseDirectory ?? AppPaths.DataRoot;
        SettingsPath = Path.Combine(root, "settings.json");
    }

    public string SettingsPath { get; }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(SettingsPath)) return AppSettings.CreateDefault();
        try
        {
            await using var stream = new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
            var result = await JsonSerializer.DeserializeAsync<AppSettings>(stream, _options, cancellationToken).ConfigureAwait(false) ?? AppSettings.CreateDefault();
            return Normalize(result);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogError("Impossible de charger les paramètres; les valeurs par défaut sont utilisées.", ex);
            return AppSettings.CreateDefault();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        Normalize(settings);
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"settings.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, settings, _options, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            if (File.Exists(SettingsPath)) File.Replace(temporary, SettingsPath, null, true);
            else File.Move(temporary, SettingsPath);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.GameDetectionIntervalSeconds = Math.Clamp(settings.GameDetectionIntervalSeconds, 1, 60);
        settings.GlobalHotkey = string.IsNullOrWhiteSpace(settings.GlobalHotkey) ? "Ctrl+Shift+H" : settings.GlobalHotkey.Trim();
        settings.GameProfiles ??= [];
        settings.Language = Localization.Loc.Normalize(settings.Language);
        return settings;
    }
}
