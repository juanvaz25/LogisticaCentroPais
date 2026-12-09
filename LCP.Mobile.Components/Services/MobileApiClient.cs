using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LCP.Shared.DTOs;
using LCP.Shared.Enums;
using Microsoft.AspNetCore.Components.Forms;

namespace LCP.Mobile.Components.Services;

/// <summary>
/// CLIENTE HTTP UNIFICADO PARA LA APP MÓVIL MAUI BLAZOR HYBRID
/// ==========================================================
/// ARQUITECTURA DE INTEGRACIÓN (CAPA CLIENTE -> API REST):
/// - La app móvil nunca se conecta directamente a SQL Server ni utiliza EF Core local; consume
///   exclusivamente los mismos endpoints REST de LCP.Api que el portal web MVC (LCP.Web).
/// - Cada solicitud protegida adjunta automáticamente el JWT almacenado mediante `Authorization: Bearer`.
/// - Incluye soporte de carga de archivos (`MultipartFormDataContent` con `IBrowserFile`)
///   para legajos de RRHH (DNI/CV), conductores (Licencia/Cédula/Seguro), facturas y remitos.
/// </summary>
public class MobileApiClient : IMobileApiClient
{
    private readonly HttpClient _http;
    private readonly ITokenStorage _tokenStorage;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public MobileApiClient(HttpClient http, ITokenStorage tokenStorage)
    {
        _http = http;
        _http.Timeout = TimeSpan.FromSeconds(25); // Margen seguro también para subida de imágenes móviles
        _tokenStorage = tokenStorage;
    }

    private async Task<string> PrepareHttpClientAsync()
    {
        var baseUrl = await _tokenStorage.GetApiBaseUrlAsync();
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = "https://logisticacentropais.runasp.net";
        }

        var normalizedBase = baseUrl.Trim().TrimEnd('/') + "/";
        if (_http.BaseAddress == null || _http.BaseAddress.ToString().TrimEnd('/') != normalizedBase.TrimEnd('/'))
        {
            _http.BaseAddress = new Uri(normalizedBase);
        }

        var token = await _tokenStorage.GetTokenAsync();
        _http.DefaultRequestHeaders.Authorization = !string.IsNullOrWhiteSpace(token)
            ? new AuthenticationHeaderValue("Bearer", token)
            : null;

        return normalizedBase.TrimEnd('/');
    }

    /// <summary>
    /// Helper centralizado para extraer mensajes de error estructurados ({ "mensaje": "..." } o ModelState)
    /// devueltos por ASP.NET Core Web API.
    /// </summary>
    private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response, string fallback)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw)) return fallback;

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("mensaje", out var msgProp) ||
                doc.RootElement.TryGetProperty("Mensaje", out msgProp))
            {
                return msgProp.GetString() ?? fallback;
            }

            if (doc.RootElement.TryGetProperty("title", out var titleProp))
            {
                return titleProp.GetString() ?? fallback;
            }
        }
        catch { }

        return $"{fallback} (HTTP {(int)response.StatusCode})";
    }

    private static async Task<(bool Ok, string Msg)> BuildMutationResultAsync(HttpResponseMessage response, string okMsg, string errMsg)
    {
        if (response.IsSuccessStatusCode)
        {
            var serverMsg = await ExtractErrorMessageAsync(response, okMsg);
            // Si ExtractErrorMessageAsync devolvió el fallback HTTP 200, retornamos okMsg limpio
            return (true, serverMsg.Contains("(HTTP ") ? okMsg : serverMsg);
        }

        return (false, await ExtractErrorMessageAsync(response, errMsg));
    }

    /// <summary>
    /// Construye contenido multipart/form-data leyendo un stream seguro de Blazor (máx. 10 MB).
    /// </summary>
    private static async Task<MultipartFormDataContent> BuildFileFormAsync(IBrowserFile archivo, string fieldName)
    {
        var content = new MultipartFormDataContent();
        var stream = archivo.OpenReadStream(LcpDomainHelpers.MaxUploadFileSizeBytes);
        var streamContent = new StreamContent(stream);
        var contentType = string.IsNullOrWhiteSpace(archivo.ContentType)
            ? "application/octet-stream"
            : archivo.ContentType;
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(streamContent, fieldName, archivo.Name);
        return content;
    }

    // ==========================================
    // 1. AUTENTICACIÓN & PERFIL
    // ==========================================

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/Auth/login", request);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
                if (result != null && result.Exitoso && result.Usuario != null)
                {
                    var exp = result.Expiracion > DateTime.UtcNow ? result.Expiracion : DateTime.UtcNow.AddMinutes(30);
                    await _tokenStorage.SetTokenAsync(result.Token, exp);
                    await _tokenStorage.SetUserAsync(result.Usuario);
                    return result;
                }
            }

            try
            {
                var errResult = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
                if (errResult != null) return errResult;
            }
            catch { }

            return new LoginResponseDto
            {
                Exitoso = false,
                Mensaje = response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    ? "Credenciales incorrectas o cuenta no habilitada en LCP.Api."
                    : $"Error del servidor LCP.Api (HTTP {(int)response.StatusCode})."
            };
        }
        catch (Exception ex)
        {
            return new LoginResponseDto
            {
                Exitoso = false,
                Mensaje = $"No se pudo conectar con el servidor LCP.Api ({_http.BaseAddress}): {ex.Message}"
            };
        }
    }

    public async Task<UsuarioDto?> GetCurrentProfileAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/Auth/me");
            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<UsuarioDto>(_jsonOptions);
                if (user != null)
                {
                    await _tokenStorage.SetUserAsync(user);
                    return user;
                }
            }
        }
        catch { }

        return await _tokenStorage.GetUserAsync();
    }

    public async Task<(bool Exitoso, string Mensaje)> CambiarPasswordAsync(CambiarPasswordDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/Auth/cambiar-password", dto);
            return await BuildMutationResultAsync(
                response,
                "Contraseña definitiva actualizada exitosamente.",
                "No se pudo cambiar la contraseña. Verificá que la clave provisoria actual sea correcta.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión con la API: {ex.Message}");
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> RegistrarEmpresaAsync(RegistroEmpresaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/Auth/registro-empresa", dto);
            return await BuildMutationResultAsync(
                response,
                "Solicitud enviada con éxito. Revisá tu correo para confirmar tu dirección y habilitar la revisión del Administrador.",
                "No se pudo registrar la empresa. Verificá que el CUIT o correo no existan previamente.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión con la API: {ex.Message}");
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> PostulacionChoferAsync(PostulacionChoferDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/Auth/postulacion-chofer", dto);
            return await BuildMutationResultAsync(
                response,
                "Postulación recibida con éxito. Confirmá tu correo electrónico desde el enlace enviado para remitir tu solicitud a LCP.",
                "No se pudo procesar la postulación. Verificá que el CUIL o correo no estén ya registrados.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión con la API: {ex.Message}");
        }
    }

    // ==========================================
    // 2. SOLICITUDES DE OPERACIÓN
    // ==========================================

    public async Task<List<SolicitudOperacionDto>> GetSolicitudesAsync(string? estado = null, int? clienteId = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = "api/solicitudes";
            if (!string.IsNullOrWhiteSpace(estado))
            {
                url += $"?estado={Uri.EscapeDataString(estado)}";
            }

            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var list = await response.Content.ReadFromJsonAsync<List<SolicitudOperacionDto>>(_jsonOptions);
                if (list != null)
                {
                    if (clienteId.HasValue)
                    {
                        list = list.Where(s => s.ClienteEmpresaId == clienteId.Value).ToList();
                    }
                    return list;
                }
            }
        }
        catch { }

        return new List<SolicitudOperacionDto>();
    }

    public async Task<SolicitudOperacionDto?> GetSolicitudByIdAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync($"api/solicitudes/{id}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<SolicitudOperacionDto>(_jsonOptions);
            }
        }
        catch { }

        return null;
    }

    public async Task<(SolicitudOperacionDto? Solicitud, string Mensaje)> CrearSolicitudAsync(CrearSolicitudDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/solicitudes", dto);
            if (response.IsSuccessStatusCode)
            {
                var creada = await response.Content.ReadFromJsonAsync<SolicitudOperacionDto>(_jsonOptions);
                return (creada, "Solicitud creada exitosamente.");
            }

            var msg = await ExtractErrorMessageAsync(response, "No se pudo registrar la solicitud. Verifique su contrato activo y capacidad en dársena.");
            return (null, msg);
        }
        catch (Exception ex)
        {
            return (null, $"Error de comunicación con la API: {ex.Message}");
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> AsignarSolicitudAsync(AsignarSolicitudDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/solicitudes/{dto.SolicitudId}/asignar", dto);
            return await BuildMutationResultAsync(response, "Turno y recursos programados con éxito.", "No se pudo programar la solicitud.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<bool> CambiarEstadoSolicitudAsync(int id, EstadoSolicitud nuevoEstado)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/solicitudes/{id}/estado", nuevoEstado);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> CancelarSolicitudAsync(CancelarSolicitudDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync($"api/solicitudes/{dto.SolicitudId}/cancelar", dto);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<(bool Exitoso, string Mensaje)> CompletarDescargaAsync(CompletarDescargaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync($"api/solicitudes/{dto.SolicitudId}/completar-descarga", dto);
            return await BuildMutationResultAsync(response, "Operación física completada e inventario actualizado.", "No se pudo completar la operación en dársena.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de comunicación: {ex.Message}");
        }
    }

    // ==========================================
    // 3. DÁRSENAS Y CONTRATOS DE ALQUILER
    // ==========================================

    public async Task<List<DarsenaDto>> GetDarsenasAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/darsenas");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<DarsenaDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<DarsenaDto>();
    }

    public async Task<bool> ActualizarEstadoDarsenaAsync(ActualizarEstadoDarsenaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/darsenas/{dto.DarsenaId}/estado", dto);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<List<ContratoAlquilerDarsenaDto>> GetMisContratosAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/contratos");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<ContratoAlquilerDarsenaDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<ContratoAlquilerDarsenaDto>();
    }

    public async Task<(ContratoAlquilerDarsenaDto? Contrato, string Mensaje)> CrearContratoDarsenaAsync(CrearContratoDarsenaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/contratos", dto);
            if (response.IsSuccessStatusCode)
            {
                var creado = await response.Content.ReadFromJsonAsync<ContratoAlquilerDarsenaDto>(_jsonOptions);
                return (creado, "Solicitud de alquiler enviada al Auditor Técnico.");
            }
            return (null, await ExtractErrorMessageAsync(response, "No se pudo enviar la solicitud de alquiler."));
        }
        catch (Exception ex)
        {
            return (null, $"Error de comunicación: {ex.Message}");
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> CargarFacturaContratoAsync(int contratoId, IBrowserFile archivo)
    {
        try
        {
            await PrepareHttpClientAsync();
            using var content = await BuildFileFormAsync(archivo, "archivo");
            var response = await _http.PostAsync($"api/contratos/{contratoId}/cargar-factura", content);
            return await BuildMutationResultAsync(
                response,
                "Factura/comprobante cargado exitosamente. Aguarde habilitación del Auditor.",
                "No se pudo cargar el comprobante de pago.");
        }
        catch (Exception ex)
        {
            return (false, $"Error al subir archivo (máx. 10 MB): {ex.Message}");
        }
    }

    public async Task<bool> AprobarContratoDarsenaAsync(int id, AprobarSolicitudDarsenaDto? dto = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/contratos/{id}/aprobar-auditor", dto ?? new AprobarSolicitudDarsenaDto());
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> RechazarContratoDarsenaAsync(int id, RechazarSolicitudDarsenaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/contratos/{id}/rechazar-auditor", dto);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> HabilitarContratoDarsenaAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/contratos/{id}/habilitar-darsena", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    // ==========================================
    // 4. INVENTARIO
    // ==========================================

    public async Task<List<LoteInventarioDto>> GetInventarioAsync(int? clienteId = null, int? darsenaId = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = "api/inventario";
            if (darsenaId.HasValue)
            {
                url += $"?darsenaId={darsenaId.Value}";
            }

            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var list = await response.Content.ReadFromJsonAsync<List<LoteInventarioDto>>(_jsonOptions);
                if (list != null)
                {
                    if (clienteId.HasValue)
                    {
                        list = list.Where(l => l.ClienteEmpresaId == clienteId.Value).ToList();
                    }
                    return list;
                }
            }
        }
        catch { }

        return new List<LoteInventarioDto>();
    }

    // ==========================================
    // 5. VIAJES / CONDUCTOR
    // ==========================================

    public async Task<List<ViajeDto>> GetMisViajesAsync()
    {
        var sols = await GetSolicitudesAsync();
        return sols
            .Where(s => s.ConductorAsignadoId.HasValue || s.Estado == EstadoSolicitud.Programada || s.Estado == EstadoSolicitud.EnCurso)
            .Select(MapViajeFromSolicitud)
            .ToList();
    }

    public async Task<ViajeDto?> GetViajeByIdAsync(int id)
    {
        var s = await GetSolicitudByIdAsync(id);
        if (s != null) return MapViajeFromSolicitud(s);
        var list = await GetMisViajesAsync();
        return list.FirstOrDefault(v => v.Id == id || v.SolicitudOperacionId == id);
    }

    private static ViajeDto MapViajeFromSolicitud(SolicitudOperacionDto s) => new()
    {
        Id = s.ViajeId ?? s.Id,
        SolicitudOperacionId = s.Id,
        CodigoSolicitud = s.CodigoSolicitud,
        ConductorId = s.ConductorAsignadoId ?? 0,
        ConductorNombre = s.ConductorNombreCompleto ?? "Conductor",
        PatenteCamion = s.ConductorPatente ?? "S/P",
        Origen = s.CiudadOrigen ?? LcpDomainHelpers.NodoCentralSantaRosa,
        Destino = s.CiudadDestino ?? LcpDomainHelpers.NodoCentralSantaRosa,
        PuertaIngresoAsignada = s.ViajeInfo?.PuertaIngresoAsignada ?? "Acceso San Martín 245",
        EstadoViaje = s.EstadoViaje ?? (s.Estado == EstadoSolicitud.EnCurso ? EstadoViaje.EnRuta : EstadoViaje.Asignado),
        ObservacionesChofer = s.ViajeInfo?.ObservacionesChofer
    };

    public async Task<bool> ActualizarEstadoViajeAsync(int solicitudId, ActualizarViajeRequestDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/solicitudes/{solicitudId}/viaje", dto);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    // ==========================================
    // 6. LIQUIDACIONES / FINANZAS
    // ==========================================

    public async Task<List<LiquidacionDto>> GetLiquidacionesAsync(int? clienteId = null, EstadoLiquidacion? estado = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = "api/liquidaciones";
            if (estado.HasValue)
            {
                url += $"?estado={estado.Value}";
            }

            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var list = await response.Content.ReadFromJsonAsync<List<LiquidacionDto>>(_jsonOptions);
                if (list != null)
                {
                    if (clienteId.HasValue)
                    {
                        list = list.Where(l => l.ClienteEmpresaId == clienteId.Value).ToList();
                    }
                    return list;
                }
            }
        }
        catch { }

        return new List<LiquidacionDto>();
    }

    public async Task<KpisLiquidacionDto?> GetKpisLiquidacionesAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/liquidaciones/kpis");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<KpisLiquidacionDto>(_jsonOptions);
            }
        }
        catch { }

        return null;
    }

    public async Task<(bool Exitoso, string Mensaje)> AuditarLiquidacionAsync(AuditarLiquidacionDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync($"api/liquidaciones/{dto.LiquidacionId}/auditar", dto);
            return await BuildMutationResultAsync(response, "Liquidación auditada correctamente.", "No se pudo auditar la liquidación.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    // ==========================================
    // 7. CALENDARIO
    // ==========================================

    public async Task<List<TareaCalendarioDto>> GetTareasCalendarioAsync(DateTime? fecha = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = fecha.HasValue ? $"api/calendario?fecha={fecha.Value:yyyy-MM-dd}" : "api/calendario";
            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<TareaCalendarioDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<TareaCalendarioDto>();
    }

    public async Task<TareaCalendarioDto?> CrearTareaCalendarioAsync(CrearTareaCalendarioDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/calendario", dto);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<TareaCalendarioDto>(_jsonOptions);
            }
        }
        catch { }

        return null;
    }

    public async Task<bool> CambiarEstadoTareaAsync(int tareaId, string nuevoEstado)
    {
        try
        {
            await PrepareHttpClientAsync();
            if (nuevoEstado.Equals("Completada", StringComparison.OrdinalIgnoreCase))
            {
                var response = await _http.PutAsync($"api/calendario/{tareaId}/completar", null);
                return response.IsSuccessStatusCode;
            }
            return true;
        }
        catch { return false; }
    }

    public async Task<bool> EliminarTareaCalendarioAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.DeleteAsync($"api/calendario/{id}");
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    // ==========================================
    // 8. CHAT & INCIDENTES
    // ==========================================

    public async Task<List<ConversacionResumenDto>> GetConversacionesChatAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/chat/conversaciones");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<ConversacionResumenDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<ConversacionResumenDto>();
    }

    public async Task<List<MensajeChatDto>> GetHistorialChatAsync(string conversacionId)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync($"api/chat/historial/{Uri.EscapeDataString(conversacionId)}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<MensajeChatDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<MensajeChatDto>();
    }

    public async Task<MensajeChatDto?> EnviarMensajeChatAsync(EnviarMensajeDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/chat/enviar", dto);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<MensajeChatDto>(_jsonOptions);
            }
        }
        catch { }

        return null;
    }

    public async Task<List<UsuarioDto>> GetContactosChatAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/chat/contactos");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<UsuarioDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<UsuarioDto>();
    }

    public async Task<bool> MarcarMensajesLeidosAsync(string? conversacionId = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = string.IsNullOrEmpty(conversacionId)
                ? "api/chat/marcar-todos-leidos"
                : $"api/chat/marcar-leidos/{Uri.EscapeDataString(conversacionId)}";
            var response = await _http.PostAsync(url, null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    // ==========================================
    // 9. DOCUMENTOS ADJUNTOS (MULTIPART UPLOAD)
    // ==========================================

    public async Task<DocumentoAdjuntoDto?> SubirDocumentoAsync(
        IBrowserFile archivo,
        string tipoDocumento,
        int? solicitudId = null,
        int? liquidacionId = null,
        int? conductorId = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            using var content = await BuildFileFormAsync(archivo, "archivo");
            content.Add(new StringContent(tipoDocumento), "tipoDocumento");
            if (solicitudId.HasValue) content.Add(new StringContent(solicitudId.Value.ToString()), "solicitudOperacionId");
            if (liquidacionId.HasValue) content.Add(new StringContent(liquidacionId.Value.ToString()), "liquidacionId");
            if (conductorId.HasValue) content.Add(new StringContent(conductorId.Value.ToString()), "conductorId");

            var response = await _http.PostAsync("api/documentos/subir", content);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<DocumentoAdjuntoDto>(_jsonOptions);
            }
        }
        catch { }

        return null;
    }

    public async Task<List<DocumentoAdjuntoDto>> GetDocumentosPorSolicitudAsync(int solicitudId)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync($"api/documentos/solicitud/{solicitudId}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<DocumentoAdjuntoDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<DocumentoAdjuntoDto>();
    }

    public async Task<List<DocumentoAdjuntoDto>> GetDocumentosPorLiquidacionAsync(int liquidacionId)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync($"api/documentos/liquidacion/{liquidacionId}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<DocumentoAdjuntoDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<DocumentoAdjuntoDto>();
    }

    public async Task<List<DocumentoAdjuntoDto>> GetDocumentosPorConductorAsync(int conductorId)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync($"api/documentos/conductor/{conductorId}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<DocumentoAdjuntoDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<DocumentoAdjuntoDto>();
    }

    public async Task<string> ResolveUploadUrlAsync(string? rutaRelativa)
    {
        var baseUrl = await _tokenStorage.GetApiBaseUrlAsync();
        return LcpDomainHelpers.ResolveUploadUrl(baseUrl, rutaRelativa);
    }

    // ==========================================
    // 10. ADMINISTRACIÓN (RRHH, FLOTA, APROBACIONES, TARIFAS)
    // ==========================================

    public async Task<List<UsuarioDto>> GetUsuariosAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/usuarios");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<UsuarioDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<UsuarioDto>();
    }

    public async Task<(bool Exitoso, string Mensaje)> CrearPersonalAsync(CrearPersonalDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/usuarios", dto);
            return await BuildMutationResultAsync(
                response,
                $"Personal {dto.Nombre} {dto.Apellido} incorporado con éxito. Se envió verificación por email.",
                "No se pudo registrar al personal.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<bool> ToggleActivoUsuarioAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/usuarios/{id}/toggle-activo", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<(bool Exitoso, string Mensaje)> ReenviarConfirmacionPersonalAsync(int usuarioId)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsync($"api/usuarios/{usuarioId}/reenviar-confirmacion", null);
            return await BuildMutationResultAsync(response, "Correo de verificación reenviado con éxito.", "No se pudo reenviar el correo.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<List<ConductorDetalleDto>> GetConductoresDetalleAsync(EstadoPostulacionAlta? estado = null, TipoConductor? tipo = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = "api/conductores";
            var query = new List<string>();
            if (estado.HasValue) query.Add($"estado={estado.Value}");
            if (tipo.HasValue) query.Add($"tipo={tipo.Value}");
            if (query.Any()) url += "?" + string.Join("&", query);

            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<ConductorDetalleDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<ConductorDetalleDto>();
    }

    public async Task<(bool Exitoso, string Mensaje)> CrearConductorFlotaAsync(CrearConductorFlotaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/conductores/flota-lcp", dto);
            return await BuildMutationResultAsync(
                response,
                $"Chofer {dto.Nombre} {dto.Apellido} incorporado a la Flota Oficial LCP.",
                "No se pudo dar de alta al conductor de flota.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> CrearChoferPropioAsync(PostulacionChoferDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PostAsJsonAsync("api/conductores", dto);
            return await BuildMutationResultAsync(
                response,
                $"Chofer propio {dto.Nombre} {dto.Apellido} registrado correctamente.",
                "No se pudo registrar el chofer propio.");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<bool> AprobarConductorAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/conductores/{id}/aprobar", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> RechazarConductorAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/conductores/{id}/rechazar", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> DarDeBajaConductorAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/conductores/{id}/baja", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<List<ClienteEmpresaDetalleDto>> GetClientesDetalleAsync(EstadoPostulacionAlta? estado = null)
    {
        try
        {
            await PrepareHttpClientAsync();
            var url = estado.HasValue ? $"api/clientes?estado={estado.Value}" : "api/clientes";
            var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<ClienteEmpresaDetalleDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<ClienteEmpresaDetalleDto>();
    }

    public async Task<bool> AprobarClienteAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/clientes/{id}/aprobar", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> RechazarClienteAsync(int id)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsync($"api/clientes/{id}/rechazar", null);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<List<TarifaConfiguracionDto>> GetTarifasAsync()
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.GetAsync("api/tarifas");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<TarifaConfiguracionDto>>(_jsonOptions) ?? new();
            }
        }
        catch { }

        return new List<TarifaConfiguracionDto>();
    }

    public async Task<bool> ActualizarTarifaAsync(ActualizarTarifaDto dto)
    {
        try
        {
            await PrepareHttpClientAsync();
            var response = await _http.PutAsJsonAsync("api/tarifas", dto);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}
