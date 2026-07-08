using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

/// <summary>
/// Interface para gerenciamento de boas-vindas
/// </summary>
public interface IWelcomeManager
{
    void SendWelcomeMessage(CCSPlayerController player);
}

/// <summary>
/// Gerenciador de mensagens de boas-vindas aos jogadores
/// </summary>
public class WelcomeManager : IWelcomeManager
{
    private readonly bool _enabled;
    private readonly string _mensagemBoasVindas;
    private readonly bool _mostrarNoChat;
    private readonly bool _mostrarNoCentro;
    private readonly string _corMensagem;

    public WelcomeManager(bool enabled, string mensagemBoasVindas, bool mostrarNoChat, bool mostrarNoCentro, string corMensagem)
    {
        _enabled = enabled;
        _mensagemBoasVindas = mensagemBoasVindas;
        _mostrarNoChat = mostrarNoChat;
        _mostrarNoCentro = mostrarNoCentro;
        _corMensagem = corMensagem;
    }

    /// <summary>
    /// Envia mensagem de boas-vindas ao jogador
    /// </summary>
    public void SendWelcomeMessage(CCSPlayerController player)
    {
        if (player == null || !player.IsValid || !player.PlayerPawn.IsValid)
            return;

        // Mensagem padrão em inglês (hard-coded)
        string mensagemPadrao = "Welcome to server, {NOME}!";
        
        // Se config estiver habilitada, usa mensagem customizada, senão usa padrão
        string mensagem = _enabled ? _mensagemBoasVindas : mensagemPadrao;
        mensagem = mensagem.Replace("{NOME}", player.PlayerName);
        
        // Obter a cor da configuração (só se config estiver habilitada)
        char cor = _enabled ? ObterCor(_corMensagem) : ChatColors.Green;

        bool mostrarChat = _enabled ? _mostrarNoChat : true;
        bool mostrarCentro = _enabled ? _mostrarNoCentro : false;

        if (mostrarChat)
        {
            // Divide a mensagem em linhas e envia apenas para o jogador que está entrando
            string[] linhas = mensagem.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string linha in linhas)
            {
                if (!string.IsNullOrWhiteSpace(linha))
                {
                    player.PrintToChat($" {cor}★{ChatColors.Default} {linha.Trim()}");
                }
            }
        }

        if (mostrarCentro)
        {
            // Mensagem no centro da tela apenas para o jogador
            player.PrintToCenter(mensagem);
        }
    }

    /// <summary>
    /// Obtém a cor baseada no nome
    /// </summary>
    private char ObterCor(string nomeCor)
    {
        return nomeCor.ToLower() switch
        {
            "green" => ChatColors.Green,
            "red" => ChatColors.Red,
            "blue" => ChatColors.Blue,
            "gold" => ChatColors.Gold,
            "yellow" => ChatColors.Yellow,
            "purple" => ChatColors.Purple,
            "lightblue" => ChatColors.LightBlue,
            "olive" => ChatColors.Olive,
            "lime" => ChatColors.Lime,
            "lightred" => ChatColors.LightRed,
            _ => ChatColors.Green
        };
    }
}
