using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

/// <summary>
/// Interface para gerenciamento de skins
/// </summary>
public interface ISkinManager
{
    HookResult OnSkinCommand(CCSPlayerController? player, CommandInfo commandInfo);
}

/// <summary>
/// Gerenciador de bloqueio de comandos de skins - Cooldown de 1h para não-VIPs
/// </summary>
public class SkinManager : ISkinManager
{
    private readonly ICargoManager _cargoManager;
    private readonly HashSet<int> _cargosComCooldown = new HashSet<int> { 1, 3, 5 }; // MEMBRO, ADM, MASTER

    // Lista de comandos de skin conhecidos
    private readonly HashSet<string> _comandosSkin = new HashSet<string>
    {
        "!ws", "!knife", "!knives", "!skins", "!skin", 
        "!gloves", "!glove", "!agent", "!agents",
        "/ws", "/knife", "/knives", "/skins", "/skin",
        "/gloves", "/glove", "/agent", "/agents"
    };

    // Dicionário para rastrear último uso: SteamID -> DateTime
    private readonly Dictionary<string, DateTime> _ultimoUso = new Dictionary<string, DateTime>();

    // Cooldown de 1 hora
    private readonly TimeSpan _cooldownDuracao = TimeSpan.FromHours(1);

    public SkinManager(ICargoManager cargoManager)
    {
        _cargoManager = cargoManager;
        Console.WriteLine("[Brics] [SkinManager] Inicializado - Cooldown de 1h para: MEMBRO(1), ADM(3), MASTER(5)");
        Console.WriteLine("[Brics] [SkinManager] VIPs têm uso ilimitado!");
    }

    /// <summary>
    /// Verifica se o cargo tem permissão para usar skins sem cooldown (VIP)
    /// </summary>
    private bool IsVIP(int? cargoId)
    {
        if (cargoId == null)
            return false;

        // Cargos 2, 4, 6 (VIP, ADM_E_VIP, CEO) são VIPs - sem cooldown
        return !_cargosComCooldown.Contains(cargoId.Value);
    }

    /// <summary>
    /// Verifica o cooldown do jogador e retorna o tempo restante (se houver)
    /// </summary>
    private TimeSpan? GetTempoRestanteCooldown(string steamId)
    {
        if (!_ultimoUso.ContainsKey(steamId))
            return null; // Nunca usou, sem cooldown

        var ultimoUso = _ultimoUso[steamId];
        var tempoPassado = DateTime.Now - ultimoUso;

        if (tempoPassado >= _cooldownDuracao)
            return null; // Cooldown expirado

        return _cooldownDuracao - tempoPassado; // Tempo restante
    }

    /// <summary>
    /// Registra o uso do comando
    /// </summary>
    private void RegistrarUso(string steamId)
    {
        _ultimoUso[steamId] = DateTime.Now;
    }

    /// <summary>
    /// Formata o tempo restante de forma legível
    /// </summary>
    private string FormatarTempoRestante(TimeSpan tempo)
    {
        if (tempo.TotalMinutes < 1)
            return $"{tempo.Seconds} segundos";
        else if (tempo.TotalHours < 1)
            return $"{tempo.Minutes} minutos";
        else
            return $"{tempo.Hours}h {tempo.Minutes}min";
    }

    /// <summary>
    /// Processa comandos de chat para detectar comandos de skin
    /// </summary>
    public HookResult OnSkinCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        // Obtém a mensagem completa
        var mensagem = commandInfo.GetCommandString;
        
        // Remove "say " ou "say_team " do início
        if (mensagem.StartsWith("say_team "))
            mensagem = mensagem.Substring(9).Trim();
        else if (mensagem.StartsWith("say "))
            mensagem = mensagem.Substring(4).Trim();
        
        // Remove aspas se existirem
        mensagem = mensagem.Trim('"').ToLower();

        // Verifica se é um comando de skin
        bool isComandoSkin = false;
        foreach (var cmd in _comandosSkin)
        {
            if (mensagem.StartsWith(cmd))
            {
                isComandoSkin = true;
                break;
            }
        }

        // Se não for comando de skin, continua normalmente
        if (!isComandoSkin)
            return HookResult.Continue;

        // Obtém o cargo do jogador
        var steamId = player.SteamID.ToString();
        var cargoId = _cargoManager.GetPlayerRank(steamId);

        // VIPs têm uso ilimitado
        if (IsVIP(cargoId))
        {
            // VIP - mostra mensagem de agradecimento e deixa passar
            player.PrintToChat($" {ChatColors.Gold}★ VIP{ChatColors.Default} Obrigado por ser VIP! {ChatColors.Green}Aproveite suas skins ilimitadas!{ChatColors.Default}");
            
            var cargoNomeVip = cargoId.HasValue ? _cargoManager.GetCargoNome(cargoId.Value) : "VIP";
            Console.WriteLine($"[Brics] [SkinManager] VIP usando skins: {player.PlayerName} (Cargo: {cargoNomeVip})");
            
            return HookResult.Continue;
        }

        // Não é VIP - verifica cooldown
        var tempoRestante = GetTempoRestanteCooldown(steamId);

        if (tempoRestante.HasValue)
        {
            // Ainda está em cooldown - bloqueia
            var tempoFormatado = FormatarTempoRestante(tempoRestante.Value);
            
            player.PrintToChat($" {ChatColors.Red}[Brics]{ChatColors.Default} Você já usou este comando recentemente!");
            player.PrintToChat($" {ChatColors.Yellow}⏱ Tempo restante:{ChatColors.Default} {tempoFormatado}");
            player.PrintToChat($" {ChatColors.Gold}💎 VIPs{ChatColors.Default} têm uso {ChatColors.Green}ilimitado{ChatColors.Default} de skins!");
            player.PrintToChat($" {ChatColors.LightBlue}Adquira VIP em nosso site para remover o cooldown!");

            var cargoNome = cargoId.HasValue ? _cargoManager.GetCargoNome(cargoId.Value) : "MEMBRO";
            Console.WriteLine($"[Brics] [SkinManager] Cooldown ativo: {player.PlayerName} (Cargo: {cargoNome}) - {tempoFormatado} restantes");

            return HookResult.Handled;
        }

        // Cooldown expirado ou primeira vez - permite e registra uso
        RegistrarUso(steamId);

        player.PrintToChat($" {ChatColors.Yellow}⚠{ChatColors.Default} Você pode usar skins {ChatColors.Red}APENAS 1x por hora{ChatColors.Default}!");
        player.PrintToChat($" {ChatColors.Gold}💎 Seja VIP{ChatColors.Default} e tenha {ChatColors.Green}acesso ILIMITADO{ChatColors.Default} às skins!");
        player.PrintToChat($" {ChatColors.LightBlue}👉 Adquira seu VIP agora em nosso site!");
        player.PrintToChat($" {ChatColors.Yellow}⏱ Próximo uso deste comando:{ChatColors.Default} em 1 hora");

        var cargoNomePermitido = cargoId.HasValue ? _cargoManager.GetCargoNome(cargoId.Value) : "MEMBRO";
        Console.WriteLine($"[Brics] [SkinManager] Comando permitido: {player.PlayerName} (Cargo: {cargoNomePermitido}) - Cooldown de 1h iniciado");

        // Permite o comando passar
        return HookResult.Continue;
    }
}
