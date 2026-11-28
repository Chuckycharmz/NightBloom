using System.Reflection;

namespace NightBloom.Services;

/// <summary>Nature de la build en cours, fixée à la compilation (voir NightBloom.csproj).</summary>
public static class AppBuild
{
    public const string PortableMetadataKey = "NightBloomPortable";

    /// <summary>Vrai seulement pour l'EXE portable publié en fichier unique; faux pour « dotnet build » / « dotnet run ».</summary>
    public static bool IsPortable(Assembly assembly) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Any(attribute => attribute.Key == PortableMetadataKey && string.Equals(attribute.Value, "true", StringComparison.OrdinalIgnoreCase));

    public static bool IsPortable() => IsPortable(typeof(AppBuild).Assembly);
}
