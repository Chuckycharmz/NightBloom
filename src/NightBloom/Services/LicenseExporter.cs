using System.Reflection;

namespace NightBloom.Services;

public sealed record LicenseExportResult(bool Success, IReadOnlyList<string> Files, string? ExistingFile = null);

/// <summary>Extrait le guide et les licences intégrés à l'EXE (« --export-licenses »), sans jamais écraser un fichier.</summary>
public static class LicenseExporter
{
    public const string ResourcePrefix = "NightBloom.Notices.";

    public static LicenseExportResult Export(Assembly assembly, string directory)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var target = Path.GetFullPath(directory);
        var entries = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => (Resource: name, Path: Path.Combine(target, name[ResourcePrefix.Length..])))
            .OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (entries.Length == 0) throw new InvalidOperationException("Aucune notice n’est intégrée à cet exécutable.");

        // Tout est vérifié avant d'écrire : un refus ne laisse jamais une exportation partielle.
        var existing = entries.FirstOrDefault(entry => File.Exists(entry.Path) || Directory.Exists(entry.Path));
        if (existing.Path is not null) return new(false, [], existing.Path);

        Directory.CreateDirectory(target);
        var written = new List<string>();
        foreach (var (resource, path) in entries)
        {
            using var source = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Ressource introuvable : {resource}");
            using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            source.CopyTo(destination);
            written.Add(path);
        }
        return new(true, written);
    }
}
