using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

/// <summary>
/// Interface para gerenciamento de mensagens de chat
/// </summary>
public interface IChatManager
{
    bool ProcessChatMessage(CCSPlayerController player, string mensagem, bool isTeamChat);
}

/// <summary>
/// Gerenciador de mensagens de chat com tags personalizadas
/// </summary>
public class ChatManager : IChatManager
{
    private readonly ICargoManager _cargoManager;

    public ChatManager(ICargoManager cargoManager)
    {
        _cargoManager = cargoManager;
    }

    /// <summary>
    /// Processa e envia mensagens de chat com tags customizadas
    /// Retorna true se processou a mensagem, false se deve usar chat padrão
    /// </summary>
    public bool ProcessChatMessage(CCSPlayerController player, string mensagem, bool isTeamChat)
    {
        if (player == null || !player.IsValid || player.IsBot)
            return false;

        // Se a mensagem é um comando (! ou /), não processa - deixa outros plugins lidarem
        if (mensagem.StartsWith("!") || mensagem.StartsWith("/"))
            return false;

        // Obtém o cargo do jogador
        var steamId = player.SteamID.ToString();
        var cargo = _cargoManager.GetPlayerRank(steamId);

        // Se não tem cargo ou não tem direito a codinome, deixa usar chat padrão
        if (!cargo.HasValue || !_cargoManager.TemCodinome(cargo.Value))
            return false;

        // Obtém a tag e cor do codinome
        var tag = _cargoManager.GetCodinomeTag(cargo.Value);
        var tagColor = _cargoManager.GetCodinomeChatColor(cargo.Value);
        
        // Envia a mensagem customizada
        Server.NextFrame(() =>
        {
            string prefixo = isTeamChat ? $"{ChatColors.LightBlue}(TEAM){ChatColors.Default} " : "";
            
            foreach (var p in Utilities.GetPlayers().Where(p => p.IsValid && !p.IsBot))
            {
                // Se for chat de time, só envia para jogadores do mesmo time
                if (isTeamChat && p.TeamNum != player.TeamNum)
                    continue;
                
                p.PrintToChat($" {prefixo}{tagColor}[{tag}]{ChatColors.Default} {player.PlayerName}{ChatColors.Default}: {mensagem}");
            }
        });

        return true; // Mensagem foi processada com sucesso
    }
}
