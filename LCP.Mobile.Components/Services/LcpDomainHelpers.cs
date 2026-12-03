using LCP.Shared.Enums;

namespace LCP.Mobile.Components.Services;

/// <summary>
/// HELPER DE DOMINIO Y REGLAS LOGÍSTICAS COMPARTIDAS (LCP.Mobile)
/// ================================================================
/// PROPÓSITO ACADÉMICO Y ARQUITECTURAL:
/// - Centraliza las reglas de negocio transversales de la aplicación móvil para evitar
///   duplicación de código entre vistas Razor (Principio DRY).
/// - Mantiene paridad 1:1 con la matriz de rutas argentinas, control de acceso por roles (RBAC)
///   y cálculo de cronogramas implementados en LCP.Web (MVC).
/// </summary>
public static class LcpDomainHelpers
{
    public const string NodoCentralSantaRosa = "Santa Rosa, La Pampa (Predio Central LCP)";
    public const decimal VelocidadPromedioCamionKmh = 70m;
    public const long MaxUploadFileSizeBytes = 10 * 1024 * 1024; // Límite de 10 MB igual que LCP.Api

    /// <summary>
    /// Matriz oficial de ciudades conectadas al nodo pivotante de Santa Rosa, La Pampa.
    /// Cada entrada almacena el nombre normalizado y su distancia vial de tramo simple en km.
    /// </summary>
    public sealed record CiudadRutaInfo(string Nombre, decimal KmASantaRosa);

    public static readonly IReadOnlyList<CiudadRutaInfo> CiudadesArgentina = new List<CiudadRutaInfo>
    {
        new("Buenos Aires (CABA)", 615),
        new("General Pico, La Pampa", 135),
        new("Bahía Blanca, Buenos Aires", 330),
        new("Córdoba Capital", 610),
        new("Río Cuarto, Córdoba", 410),
        new("Rosario, Santa Fe", 590),
        new("Neuquén Capital", 520),
        new("Mendoza Capital", 580),
        new("San Rafael, Mendoza", 490),
        new("San Carlos de Bariloche, Río Negro", 920),
        new("Mar del Plata, Buenos Aires", 690),
        new("San Luis Capital", 460),
        new("Trelew, Chubut", 780),
        new("Viedma, Río Negro", 510),
        new("Santa Fe Capital", 660),
        new("San Miguel de Tucumán", 1180),
        new("Salta Capital", 1350),
        new("Corrientes Capital", 1120),
        new("Comodoro Rivadavia, Chubut", 1160),
        new("Río Gallegos, Santa Cruz", 1950)
    };

    /// <summary>
    /// Calcula la distancia total de operación según ciudad y modalidad de transporte:
    /// - Chofer Propio: tramo simple directo (Origen <-> LCP).
    /// - Flota Oficial LCP: doble viaje (Base LCP <-> Cliente = tramo * 2).
    /// </summary>
    public static (decimal DistanciaTotalKm, decimal DistanciaTramoSimpleKm, double HorasTramo) CalcularRuta(
        string? ciudadCliente,
        ModalidadTransporte modalidad)
    {
        var match = CiudadesArgentina.FirstOrDefault(c =>
            string.Equals(c.Nombre, ciudadCliente, StringComparison.OrdinalIgnoreCase));

        decimal kmSimple = match?.KmASantaRosa ?? 615m;
        decimal kmTotal = modalidad == ModalidadTransporte.FlotaLCP ? kmSimple * 2m : kmSimple;
        double horasTramo = kmSimple > 0
            ? Math.Max(0.5, (double)kmSimple / (double)VelocidadPromedioCamionKmh)
            : 0.5;

        return (kmTotal, kmSimple, horasTramo);
    }

    /// <summary>
    /// Resuelve la URL absoluta de un comprobante, DNI, CV, licencia o póliza alojado en LCP.Api (/uploads/...),
    /// garantizando que las imágenes y PDFs puedan previsualizarse en dispositivos móviles sin apuntar a localhost.
    /// </summary>
    public static string ResolveUploadUrl(string? baseUrl, string? rutaRelativa)
    {
        if (string.IsNullOrWhiteSpace(rutaRelativa)) return string.Empty;
        var clean = rutaRelativa.Trim();
        if (clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return clean;
        }

        var apiRoot = string.IsNullOrWhiteSpace(baseUrl)
            ? "https://logisticacentropais.runasp.net"
            : baseUrl.Trim().TrimEnd('/');

        if (!clean.StartsWith("/"))
        {
            clean = "/" + clean;
        }

        return apiRoot + clean;
    }

    public static bool EsImagenArchivo(string? rutaUrl)
    {
        if (string.IsNullOrWhiteSpace(rutaUrl)) return false;
        var lower = rutaUrl.Trim().ToLowerInvariant();
        return lower.EndsWith(".jpg") || lower.EndsWith(".jpeg") ||
               lower.EndsWith(".png") || lower.EndsWith(".webp") ||
               lower.EndsWith(".gif");
    }

    /// <summary>
    /// Matriz RBAC idéntica a _Layout.cshtml de LCP.Web para habilitar módulos según RolUsuario.
    /// </summary>
    public static bool PuedeVerDarsenasPatio(RolUsuario? rol) =>
        rol is RolUsuario.Operador or RolUsuario.Administrador or RolUsuario.Auditor;

    public static bool EsCliente(RolUsuario? rol) => rol == RolUsuario.Cliente;

    public static bool EsConductor(RolUsuario? rol) => rol == RolUsuario.Conductor;

    public static bool EsAdministrador(RolUsuario? rol) => rol == RolUsuario.Administrador;

    public static bool PuedeVerSolicitudes(RolUsuario? rol) =>
        rol is RolUsuario.Operador or RolUsuario.Cliente or RolUsuario.Administrador or RolUsuario.Conductor;

    public static bool PuedeCrearSolicitud(RolUsuario? rol) => rol == RolUsuario.Cliente;

    public static bool PuedeGestionarPatioYTurnos(RolUsuario? rol) =>
        rol is RolUsuario.Operador or RolUsuario.Administrador;

    public static bool PuedeVerFacturacion(RolUsuario? rol) =>
        rol is RolUsuario.Auditor or RolUsuario.Cliente or RolUsuario.Administrador;

    public static bool PuedeAuditarFinanzas(RolUsuario? rol) =>
        rol is RolUsuario.Auditor or RolUsuario.Administrador;

    public static bool PuedeVerInventario(RolUsuario? rol) =>
        rol is RolUsuario.Cliente or RolUsuario.Operador or RolUsuario.Administrador;

    public static string NombreLegibleDocumento(string? tipoDocumento) => tipoDocumento switch
    {
        "Factura" => "Factura Comercial",
        "FacturaPagoDarsena" => "Factura Alquiler de Dársena",
        "Remito" or "RemitoConformado" => "Remito Firmado de Entrega",
        "ConstanciaPago" => "Comprobante de Pago / Transferencia",
        "CartaDePorte" => "Carta de Porte",
        "LicenciaConducirLINTI" or "LicenciaConducir" => "Licencia de Conducir / LINTI",
        "CedulaVerdeCamion" => "Cédula / Título Camión",
        "SeguroCamionART" or "SeguroCamion" => "Póliza de Seguro / ART",
        "DocumentoIdentidadDNI" => "DNI / Identidad",
        "CurriculumVitaeCV" => "Currículum Vitae (CV)",
        _ => string.IsNullOrWhiteSpace(tipoDocumento) ? "Documento Adjunto" : tipoDocumento
    };
}
