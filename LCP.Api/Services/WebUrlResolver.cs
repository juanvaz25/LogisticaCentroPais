namespace LCP.Api.Services;

/// <summary>
/// Resuelve la URL pública del portal web LCP según el entorno de ejecución,
/// evitando enlaces hacia localhost cuando la API corre en producción.
/// </summary>
public static class WebUrlResolver
{
    public const string ProductionWebUrl = "https://lcp.runasp.net";
    public const string LocalWebUrl = "http://localhost:5147";

    public static string GetWebBaseUrl(IConfiguration config, IHostEnvironment env)
    {
        var configured = config["SmtpSettings:WebBaseUrl"];
        if (string.IsNullOrWhiteSpace(configured) ||
            (!env.IsDevelopment() && configured.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
        {
            return env.IsDevelopment() ? LocalWebUrl : ProductionWebUrl;
        }

        return configured.TrimEnd('/');
    }

    public static string BuildConfirmEmailUrl(IConfiguration config, IHostEnvironment env, string token)
    {
        var baseUrl = GetWebBaseUrl(config, env);
        return $"{baseUrl}/Auth/ConfirmarEmail?token={Uri.EscapeDataString(token)}";
    }
}
