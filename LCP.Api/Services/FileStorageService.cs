namespace LCP.Api.Services;

/// <summary>
/// Interfaz para el servicio de almacenamiento de archivos y documentos (remitos, licencias, seguros, comprobantes).
/// </summary>
public interface IFileStorageService
{
    Task<string> GuardarArchivoAsync(Stream stream, string nombreArchivo, string subcarpeta = "documentos");
}

/// <summary>
/// Implementación segura para almacenamiento en disco local (wwwroot/uploads).
/// Incluye validación estricta de extensiones permitidas (whitelist), sanitización contra Path Traversal
/// y generación de nombres únicos no predecibles (GUID).
/// </summary>
public class FileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _env;

    // Whitelist de extensiones seguras permitidas en la plataforma logística
    private static readonly HashSet<string> ExtensionesPermitidas = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".webp", ".doc", ".docx", ".xls", ".xlsx"
    };

    // Tamaño máximo permitido: 25 MB por archivo
    private const long MaxFileSizeBytes = 25 * 1024 * 1024;

    public FileStorageService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<string> GuardarArchivoAsync(Stream stream, string nombreArchivo, string subcarpeta = "documentos")
    {
        if (stream == null || stream.Length == 0)
        {
            throw new ArgumentException("El archivo proporcionado está vacío o no es válido.");
        }

        if (stream.Length > MaxFileSizeBytes)
        {
            throw new InvalidOperationException($"El archivo excede el tamaño máximo permitido de {MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        // Sanitización contra Directory/Path Traversal
        var nombreSanitizado = Path.GetFileName(nombreArchivo);
        var ext = Path.GetExtension(nombreSanitizado);

        if (string.IsNullOrWhiteSpace(ext) || !ExtensionesPermitidas.Contains(ext))
        {
            throw new InvalidOperationException($"Extensión '{ext}' no permitida. Solo se admiten documentos PDF, Word, Excel e imágenes JPG/PNG/WebP.");
        }

        // Sanitizar el nombre de la subcarpeta para prevenir escape de directorio
        var subcarpetaSanitizada = Path.GetFileName(subcarpeta);
        if (string.IsNullOrWhiteSpace(subcarpetaSanitizada))
        {
            subcarpetaSanitizada = "documentos";
        }

        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var uploadsFolder = Path.Combine(webRoot, "uploads", subcarpetaSanitizada);

        if (!Directory.Exists(uploadsFolder))
        {
            Directory.CreateDirectory(uploadsFolder);
        }

        // Nombre de archivo criptográficamente único para evitar colisiones y ejecución directa de nombres maliciosos
        var nombreUnico = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var rutaCompleta = Path.Combine(uploadsFolder, nombreUnico);

        using (var fileStream = new FileStream(rutaCompleta, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await stream.CopyToAsync(fileStream);
        }

        return $"/uploads/{subcarpetaSanitizada}/{nombreUnico}";
    }
}
