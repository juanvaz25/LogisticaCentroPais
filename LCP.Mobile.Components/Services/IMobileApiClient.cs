using LCP.Shared.DTOs;
using LCP.Shared.Enums;
using Microsoft.AspNetCore.Components.Forms;

namespace LCP.Mobile.Components.Services;

/// <summary>
/// INTERFAZ DEL CLIENTE HTTP MÓVIL (LCP.Mobile)
/// ==========================================
/// Define el contrato completo contra LCP.Api con paridad 1:1 respecto a ILcpApiClient (LCP.Web MVC),
/// incluyendo soporte para carga multipart de documentos respaldatorios (DNI, CV, licencias, seguros y facturas).
/// </summary>
public interface IMobileApiClient
{
    // 1. Autenticación & Seguridad & Registro Público
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
    Task<UsuarioDto?> GetCurrentProfileAsync();
    Task<(bool Exitoso, string Mensaje)> CambiarPasswordAsync(CambiarPasswordDto dto);
    Task<(bool Exitoso, string Mensaje)> RegistrarEmpresaAsync(RegistroEmpresaDto dto);
    Task<(bool Exitoso, string Mensaje)> PostulacionChoferAsync(PostulacionChoferDto dto);

    // 2. Solicitudes de Operación y Despacho/Descarga en Muelle
    Task<List<SolicitudOperacionDto>> GetSolicitudesAsync(string? estado = null, int? clienteId = null);
    Task<SolicitudOperacionDto?> GetSolicitudByIdAsync(int id);
    Task<(SolicitudOperacionDto? Solicitud, string Mensaje)> CrearSolicitudAsync(CrearSolicitudDto dto);
    Task<(bool Exitoso, string Mensaje)> AsignarSolicitudAsync(AsignarSolicitudDto dto);
    Task<bool> CambiarEstadoSolicitudAsync(int id, EstadoSolicitud nuevoEstado);
    Task<bool> CancelarSolicitudAsync(CancelarSolicitudDto dto);
    Task<(bool Exitoso, string Mensaje)> CompletarDescargaAsync(CompletarDescargaDto dto);

    // 3. Dársenas y Contratos de Alquiler
    Task<List<DarsenaDto>> GetDarsenasAsync();
    Task<bool> ActualizarEstadoDarsenaAsync(ActualizarEstadoDarsenaDto dto);
    Task<List<ContratoAlquilerDarsenaDto>> GetMisContratosAsync();
    Task<(ContratoAlquilerDarsenaDto? Contrato, string Mensaje)> CrearContratoDarsenaAsync(CrearContratoDarsenaDto dto);
    Task<(bool Exitoso, string Mensaje)> CargarFacturaContratoAsync(int contratoId, IBrowserFile archivo);
    Task<bool> AprobarContratoDarsenaAsync(int id, AprobarSolicitudDarsenaDto? dto = null);
    Task<bool> RechazarContratoDarsenaAsync(int id, RechazarSolicitudDarsenaDto dto);
    Task<bool> HabilitarContratoDarsenaAsync(int id);

    // 4. Inventario y Stock en Dársenas
    Task<List<LoteInventarioDto>> GetInventarioAsync(int? clienteId = null, int? darsenaId = null);

    // 5. Viajes / Hoja de Ruta del Conductor
    Task<List<ViajeDto>> GetMisViajesAsync();
    Task<ViajeDto?> GetViajeByIdAsync(int id);
    Task<bool> ActualizarEstadoViajeAsync(int solicitudId, ActualizarViajeRequestDto dto);

    // 6. Liquidaciones & Auditoría Financiera
    Task<List<LiquidacionDto>> GetLiquidacionesAsync(int? clienteId = null, EstadoLiquidacion? estado = null);
    Task<KpisLiquidacionDto?> GetKpisLiquidacionesAsync();
    Task<(bool Exitoso, string Mensaje)> AuditarLiquidacionAsync(AuditarLiquidacionDto dto);

    // 7. Agenda y Calendario
    Task<List<TareaCalendarioDto>> GetTareasCalendarioAsync(DateTime? fecha = null);
    Task<TareaCalendarioDto?> CrearTareaCalendarioAsync(CrearTareaCalendarioDto dto);
    Task<bool> CambiarEstadoTareaAsync(int tareaId, string nuevoEstado);
    Task<bool> EliminarTareaCalendarioAsync(int id);

    // 8. Chat Operativo Tripartito & Lectura
    Task<List<ConversacionResumenDto>> GetConversacionesChatAsync();
    Task<List<MensajeChatDto>> GetHistorialChatAsync(string conversacionId);
    Task<MensajeChatDto?> EnviarMensajeChatAsync(EnviarMensajeDto dto);
    Task<List<UsuarioDto>> GetContactosChatAsync();
    Task<bool> MarcarMensajesLeidosAsync(string? conversacionId = null);

    // 9. Documentación Digital Adjunta (Facturas, Remitos, Licencias, Seguros, DNI, CV)
    Task<DocumentoAdjuntoDto?> SubirDocumentoAsync(
        IBrowserFile archivo,
        string tipoDocumento,
        int? solicitudId = null,
        int? liquidacionId = null,
        int? conductorId = null);
    Task<List<DocumentoAdjuntoDto>> GetDocumentosPorSolicitudAsync(int solicitudId);
    Task<List<DocumentoAdjuntoDto>> GetDocumentosPorLiquidacionAsync(int liquidacionId);
    Task<List<DocumentoAdjuntoDto>> GetDocumentosPorConductorAsync(int conductorId);
    Task<string> ResolveUploadUrlAsync(string? rutaRelativa);

    // 10. Administración (Personal Interno RRHH, Conductores Flota/Propios, Empresas Clientes, Tarifario)
    Task<List<UsuarioDto>> GetUsuariosAsync();
    Task<(bool Exitoso, string Mensaje)> CrearPersonalAsync(CrearPersonalDto dto);
    Task<bool> ToggleActivoUsuarioAsync(int id);
    Task<(bool Exitoso, string Mensaje)> ReenviarConfirmacionPersonalAsync(int usuarioId);

    Task<List<ConductorDetalleDto>> GetConductoresDetalleAsync(EstadoPostulacionAlta? estado = null, TipoConductor? tipo = null);
    Task<(bool Exitoso, string Mensaje)> CrearConductorFlotaAsync(CrearConductorFlotaDto dto);
    Task<(bool Exitoso, string Mensaje)> CrearChoferPropioAsync(PostulacionChoferDto dto);
    Task<bool> AprobarConductorAsync(int id);
    Task<bool> RechazarConductorAsync(int id);
    Task<bool> DarDeBajaConductorAsync(int id);

    Task<List<ClienteEmpresaDetalleDto>> GetClientesDetalleAsync(EstadoPostulacionAlta? estado = null);
    Task<bool> AprobarClienteAsync(int id);
    Task<bool> RechazarClienteAsync(int id);

    Task<List<TarifaConfiguracionDto>> GetTarifasAsync();
    Task<bool> ActualizarTarifaAsync(ActualizarTarifaDto dto);
}
