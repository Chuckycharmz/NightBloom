namespace NightBloom.Models;

/// <summary>Forme d'un écran dans le « mur d'écrans » : son vrai ratio, ramené dans une boîte d'aperçu.</summary>
public static class ScreenShape
{
    public const double FallbackRatio = 16.0 / 9.0;

    /// <summary>Largeur / hauteur d'après la résolution Windows (déjà pivotée pour un écran en portrait); 16:9 si inconnue.</summary>
    public static double AspectRatio(int pixelWidth, int pixelHeight) =>
        pixelWidth > 0 && pixelHeight > 0 ? (double)pixelWidth / pixelHeight : FallbackRatio;

    /// <summary>Plus grand rectangle au ratio donné qui tient dans la boîte, sans déformation.</summary>
    public static (double Width, double Height) Fit(double ratio, double maxWidth, double maxHeight)
    {
        if (!double.IsFinite(ratio) || ratio <= 0) ratio = FallbackRatio;
        var width = maxWidth;
        var height = width / ratio;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * ratio;
        }
        return (Math.Round(width, 1), Math.Round(height, 1));
    }
}
