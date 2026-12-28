using PdfSharp.Fonts;

namespace PolarDev.Reports.Export;

/// <summary>La tipografía de los PDF, resuelta a un archivo real del sistema (verificado en el original).
///
/// POR QUÉ EXISTE: PdfSharpCore, cuando no encuentra la tipografía pedida, no avisa ni elige otra: dibuja
/// **cajas** en lugar de letras. Se descubrió mirando el PDF renderizado con **dos motores distintos**
/// (`pdftoppm` y Ghostscript) y descartando primero que faltaran tipografías en la máquina --había 1017
/// instaladas--: la marca se veía como una fila de rectángulos huecos. Una marca que no se lee no identifica
/// nada, así que la tipografía es parte de la función y no un detalle estético.
///
/// La causa era que se pedía "Helvetica" **por nombre de familia** y esa familia no existe en el equipo, así
/// que el resolvedor por defecto devolvía el glifo vacío. Acá se resuelve a un archivo del sistema, con una
/// lista de candidatas y la posibilidad de fijarla por configuración (`Watermark:FontPath`) -- el mismo
/// criterio que `Ocr:BinaryPath` y `Watermark:ImagePath`: los archivos de infraestructura los pone quien
/// despliega, y la aplicación no los adivina.</summary>
public sealed class ReportFonts : IFontResolver
{
    // El nombre es interno: cualquier familia que pida la marca se resuelve a esta misma cara, porque la marca
    // es una sola y no necesita variantes. Así la marca no depende de que la máquina tenga "Helvetica", "Arial"
    // ni ninguna otra en particular.
    private const string Cara = "MarcaDeAgua";
    private readonly byte[]? _datos;

    public ReportFonts(string? configuredPath = null)
    {
        foreach (var ruta in Candidates(configuredPath))
        {
            if (ruta is null || !File.Exists(ruta)) continue;
            try { _datos = File.ReadAllBytes(ruta); Fuente = ruta; break; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* se prueba la siguiente */ }
        }
    }

    /// <summary>El archivo que se usó, para poder decirlo en la trazabilidad. Es la diferencia entre "la marca
    /// salió" y "la marca salió y se puede leer".</summary>
    public string? Fuente { get; }

    /// <summary>Falso cuando no se encontró ninguna tipografía: en ese caso el llamador NO debe usar este
    /// resolvedor, porque dibujaría cajas.</summary>
    public bool Disponible => _datos is not null;

    public string DefaultFontName => Cara;

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(Cara);

    public byte[] GetFont(string faceName) =>
        _datos ?? throw new InvalidOperationException("No hay tipografía para la marca de agua.");

    /// <summary>Las rutas que se prueban, en orden. La configurada manda; después van las habituales de Linux y
    /// las de Windows, porque el producto se despliega en los dos.</summary>
    private static IEnumerable<string?> Candidates(string? configured)
    {
        yield return string.IsNullOrWhiteSpace(configured) ? null : configured.Trim();
        var raices = new[] { "/usr/share/fonts", "/usr/local/share/fonts", "/usr/share/fonts/truetype" };
        var relativas = new[]
        {
            "TTF/DejaVuSans.ttf", "dejavu/DejaVuSans.ttf", "truetype/dejavu/DejaVuSans.ttf",
            "liberation/LiberationSans-Regular.ttf", "truetype/liberation/LiberationSans-Regular.ttf",
            "noto/NotoSans-Regular.ttf", "truetype/noto/NotoSans-Regular.ttf",
        };
        foreach (var raiz in raices)
            foreach (var relativa in relativas)
                yield return Path.Combine(raiz, relativa);
        yield return @"C:\Windows\Fonts\segoeui.ttf";
        yield return @"C:\Windows\Fonts\arial.ttf";
    }
}

/// <summary>Resuelve una sola vez la tipografía del proceso para los PDF (mismo criterio que el gestor).</summary>
public static class ReportTypography
{
    private static ReportFonts? _tipografia;

    public static ReportFonts? Tipografia(string? fontPath = null)
    {
        if (_tipografia is not null) return _tipografia;
        var resolutor = new ReportFonts(fontPath);
        if (!resolutor.Disponible) return null;
        _tipografia = resolutor;
        // PDFsharp no deja cambiar el resolvedor después de usarlo. Si el host ya puso el suyo (por ejemplo la
        // marca de agua), se reusa: ambos resuelven cualquier familia a la misma cara «MarcaDeAgua».
        if (PdfSharp.Fonts.GlobalFontSettings.FontResolver is null)
            PdfSharp.Fonts.GlobalFontSettings.FontResolver = resolutor;
        return _tipografia;
    }
}
