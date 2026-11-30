using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using LCP.Api.Services;
using LCP.Shared.DTOs;

namespace LCP.Api.Hubs;

/// <summary>
/// HUB SIGNALR: Comunicación Bidireccional de Chat e Incidentes en Tiempo Real
/// ===========================================================================
/// PATRÓN DE DISEÑO & PROTOCOLO:
/// - Implementa WebSockets / Long Polling mediante ASP.NET Core SignalR.
/// - Maneja el concepto de "Grupos" (Groups) para aislar cada conversación/operación.
/// - Autenticación JWT vía Query String ('access_token') validada en handshake inicial.
/// </summary>
[Authorize]
public class ChatIncidentesHub : Hub
{
    private readonly IChatAuthorizationService _chatAuth;

    public ChatIncidentesHub(IChatAuthorizationService chatAuth)
    {
        _chatAuth = chatAuth;
    }

    /// <summary>
    /// Vincula la conexión activa del cliente a la sala de chat correspondiente tras verificar autorización.
    /// </summary>
    public async Task UnirseConversacion(string conversacionId)
    {
        var user = Context.User;
        if (user == null || string.IsNullOrWhiteSpace(conversacionId)) return;

        var userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int currentUserId)) return;

        bool autorizado = await _chatAuth.PuedeAccederAConversacionAsync(conversacionId, currentUserId, user);
        if (autorizado)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, conversacionId);
        }
    }

    /// <summary>
    /// Remueve la conexión activa del grupo al abandonar la pantalla o cerrar el chat.
    /// </summary>
    public async Task SalirConversacion(string conversacionId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, conversacionId);
    }

    /// <summary>
    /// Difunde un mensaje a todos los miembros actualmente suscritos al grupo de la conversación.
    /// </summary>
    public async Task EnviarMensaje(MensajeChatDto mensaje)
    {
        var user = Context.User;
        if (user == null || mensaje == null || string.IsNullOrWhiteSpace(mensaje.ConversacionId)) return;

        var userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int currentUserId)) return;

        bool autorizado = await _chatAuth.PuedeAccederAConversacionAsync(mensaje.ConversacionId, currentUserId, user);
        if (autorizado)
        {
            await Clients.Group(mensaje.ConversacionId).SendAsync("RecibirMensaje", mensaje);
        }
    }

    /// <summary>
    /// Emite una alerta prioritaria de incidente en ruta a todos los integrantes del grupo (Cliente, Operador, Chofer).
    /// </summary>
    public async Task ReportarIncidente(MensajeChatDto incidente)
    {
        var user = Context.User;
        if (user == null || incidente == null || string.IsNullOrWhiteSpace(incidente.ConversacionId)) return;

        var userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int currentUserId)) return;

        bool autorizado = await _chatAuth.PuedeAccederAConversacionAsync(incidente.ConversacionId, currentUserId, user);
        if (autorizado)
        {
            await Clients.Group(incidente.ConversacionId).SendAsync("RecibirMensaje", incidente);
            await Clients.Group(incidente.ConversacionId).SendAsync("AlertaIncidente", incidente);
        }
    }
}
