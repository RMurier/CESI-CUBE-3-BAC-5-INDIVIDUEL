using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Chat.Api.Hubs;

/// <summary>
/// Canal en direct, du serveur vers le navigateur seulement. Chaque message est adressé aux deux participants
/// d'après leur jeton : aucun client ne choisit ce qu'il écoute. L'envoi passe par l'API (ConversationEndpoints).
/// </summary>
[Authorize]
public sealed class ChatHub : Hub;

/// <summary>Le "sub" du jeton n'est pas remappé (MapInboundClaims = false) : SignalR ne le trouverait pas seul.</summary>
public sealed class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
}
