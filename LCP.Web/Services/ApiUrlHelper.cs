namespace LCP.Web.Services;

/// <summary>
/// Resuelve la URL pública de la API central y normaliza las rutas de archivos adjuntos (/uploads/...),
/// garantizando que facturas, comprobantes y documentos cargados en LCP.Api se visualicen correctamente tanto en desarrollo como en hosting.
/// </summary>
public static class ApiUrlHelper
{
    public const string ProductionApiUrl = "https://logisticacentropais.runasp.net";
    public const string LocalApiUrl = "http://localhost:5152";

    public static string GetApiBaseUrl(IConfiguration config, IHostEnvironment env)
    {
        var apiBaseUrl = config["ApiSettings:BaseUrl"];
        if (string.IsNullOrWhiteSpace(apiBaseUrl) ||
            apiBaseUrl.Contains("tu-api", StringComparison.OrdinalIgnoreCase) ||
            (!env.IsDevelopment() && apiBaseUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
        {
            return env.IsDevelopment() ? LocalApiUrl : ProductionApiUrl;
        }

        return apiBaseUrl.TrimEnd('/');
    }

    public static string ResolveUploadUrl(IConfiguration config, IHostEnvironment env, string? ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta))
        {
            return "#";
        }

        var trimmed = ruta.Trim();
        var apiBaseUrl = GetApiBaseUrl(config, env);

        if (trimmed.StartsWith("http://localhost:5152", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://localhost:5152", StringComparison.OrdinalIgnoreCase))
        {
            var idx = trimmed.IndexOf("/uploads", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return $"{apiBaseUrl}{trimmed[idx..]}";
            }
            return trimmed.Replace("http://localhost:5152", apiBaseUrl, StringComparison.OrdinalIgnoreCase)
                          .Replace("https://localhost:5152", apiBaseUrl, StringComparison.OrdinalIgnoreCase);
        }

        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return $"{apiBaseUrl}{(trimmed.StartsWith('/') ? trimmed : "/" + trimmed)}";
    }
}
