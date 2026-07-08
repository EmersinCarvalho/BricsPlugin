using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

/// <summary>
/// Interface para o gerenciador do round de faca
/// </summary>
public interface IKnifeRoundManager
{
    bool IsActive { get; }
    bool IsWaitingForSideChoice { get; }
    void StartKnifeRound(MatchApiResponse config);
    bool RestartKnifeRound(CCSPlayerController player);
    void CancelKnifeRound();
    bool ChooseSide(CCSPlayerController player, bool chooseCt);
    void OnRoundEnd(CsTeam winnerTeam);
    bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam);
    void SetLiveManager(IMatchRoundLiveManager liveManager);
}

/// <summary>
/// Gerenciador do Round de Faca (Knife Round)
/// Funciona como o padrão FACEIT: após warmup, todos jogam apenas com facas,
/// o time vencedor escolhe o lado (!ct / !tr) e a partida inicia.
/// </summary>
public class KnifeRoundManager : IKnifeRoundManager
{
    private readonly BasePlugin _plugin;
    private MatchApiResponse? _matchConfig;
    private bool _isActive = false;
    private bool _waitingForSideChoice = false;
    private CsTeam _knifeWinnerSide = CsTeam.None;
    private IMatchRoundLiveManager? _liveManager;
    private int _flowGeneration;

    public bool IsActive => _isActive;
    public bool IsWaitingForSideChoice => _waitingForSideChoice;

    public KnifeRoundManager(BasePlugin plugin)
    {
        _plugin = plugin;
    }

    public void SetLiveManager(IMatchRoundLiveManager liveManager)
    {
        _liveManager = liveManager;
    }

    /// <summary>
    /// Inicia o round de faca com as configurações da partida
    /// Team1 = CT, Team2 = T durante o knife round
    /// </summary>
    public void StartKnifeRound(MatchApiResponse config)
    {
        var generation = ++_flowGeneration;
        _liveManager?.StopLive();

        _matchConfig = config;
        _isActive = true;
        _waitingForSideChoice = false;
        _knifeWinnerSide = CsTeam.None;

        Console.WriteLine($"[Brics] [Knife] Iniciando round de faca: {config.Team1.Name} (CT) vs {config.Team2.Name} (T)");

        ApplyKnifeSettings();

        // Remove bots
        DisableAndKickBots();

        // Força os times corretos
        EnforceTeams();
        AddFlowTimer(0.5f, generation, EnforceTeams);
        AddFlowTimer(1.5f, generation, EnforceTeams);

        // Reinicia o jogo após pequeno delay para aplicar configurações
        AddFlowTimer(2.0f, generation, () =>
        {
            // Remove bots novamente após delay (garantia)
            DisableAndKickBots();
            EnforceTeams();
            ApplyKnifeSettings();
            Server.ExecuteCommand("mp_restartgame 3");
            AddFlowTimer(0.2f, generation, DisableAndKickBots);
            AddFlowTimer(1.5f, generation, DisableAndKickBots);
            AddFlowTimer(3.2f, generation, DisableAndKickBots);
            AddFlowTimer(0.2f, generation, ApplyKnifeSettings);
            AddFlowTimer(3.2f, generation, ApplyKnifeSettings);
            AddFlowTimer(0.2f, generation, EnforceTeams);
            AddFlowTimer(1.5f, generation, EnforceTeams);
            AddFlowTimer(3.2f, generation, EnforceTeams);

            AddFlowTimer(3.5f, generation, () =>
            {
                // Remove bots uma última vez após restart
                DisableAndKickBots();
                ApplyKnifeSettings();
                EnforceTeams();

                Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} ★ ROUND DE FACA! ★");
                Server.PrintToChatAll($" {ChatColors.Blue}[CT]{ChatColors.Default} {config.Team1.Name}  {ChatColors.Orange}|{ChatColors.Default}  {ChatColors.Orange}[T]{ChatColors.Default} {config.Team2.Name}");
                Server.PrintToChatAll($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Vencedor digita {ChatColors.Green}!ct{ChatColors.Default} para jogar de CT ou {ChatColors.Green}!tr{ChatColors.Default} para jogar de TR.");
            });
        });
    }

    /// <summary>
    /// Chamado quando o round termina — detecta o vencedor do knife
    /// </summary>
    public void OnRoundEnd(CsTeam winnerTeam)
    {
        if (!_isActive || _waitingForSideChoice) return;
        if (winnerTeam == CsTeam.None || winnerTeam == CsTeam.Spectator) return;

        // A faca terminou: invalida callbacks de preparacao que ainda poderiam
        // executar ApplyKnifeSettings/mp_warmup_end e desfazer a pausa infinita.
        _flowGeneration++;
        _knifeWinnerSide = winnerTeam;
        _waitingForSideChoice = true;

        string winnerName = winnerTeam == CsTeam.CounterTerrorist
            ? _matchConfig?.Team1.Name ?? "CT"
            : _matchConfig?.Team2.Name ?? "T";

        Console.WriteLine($"[Brics] [Knife] {winnerName} venceu o round de faca!");

        // Ativa warmup infinito até a escolha do lado
        Server.ExecuteCommand("mp_warmuptime 999999");
        Server.ExecuteCommand("mp_warmup_pausetimer 1");
        Server.ExecuteCommand("mp_warmup_start");
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} ★ {winnerName} venceu o round de faca! ★");
        Server.PrintToChatAll($" {ChatColors.Green}[BRICS]{ChatColors.Default} Capitão de {ChatColors.Yellow}{winnerName}{ChatColors.Default}: use {ChatColors.Green}!ct{ChatColors.Default} para jogar de CT ou {ChatColors.Green}!tr{ChatColors.Default} para jogar de TR.");
    }

    public bool ChooseSide(CCSPlayerController player, bool chooseCt)
    {
        if (!_waitingForSideChoice) return false;

        var steamId = player.SteamID.ToString();
        if (!IsPlayerInWinnerTeam(steamId))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas o time vencedor pode escolher o lado!");
            return true;
        }

        // Durante a faca o Team1 sempre esta de CT e o Team2 de TR. O comando,
        // porem, representa o lado escolhido pelo vencedor, nao o lado do Team1.
        // Quando o Team2 vence, a relacao precisa ser invertida.
        bool winnerIsTeam1 = _knifeWinnerSide == CsTeam.CounterTerrorist;
        bool team1IsCT = winnerIsTeam1 ? chooseCt : !chooseCt;
        bool winnerStayedOnCurrentSide =
            (_knifeWinnerSide == CsTeam.CounterTerrorist && chooseCt) ||
            (_knifeWinnerSide == CsTeam.Terrorist && !chooseCt);

        string sideMsg = winnerStayedOnCurrentSide ? "ficou no lado atual" : "trocou de lado";
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} {player.PlayerName} {sideMsg}!");

        Console.WriteLine($"[Brics] [Knife] Escolha: vencedor={_knifeWinnerSide}, lado={(chooseCt ? "CT" : "TR")}, Team1={(team1IsCT ? "CT" : "TR")}");

        ResetKnifeFlowAndContinue(() => StartCompetitiveMatch(team1IsCT));

        return true;
    }

    public bool RestartKnifeRound(CCSPlayerController player)
    {
        if (_matchConfig == null || (!_isActive && !_waitingForSideChoice))
            return false;

        Console.WriteLine($"[Brics] [Knife] Round de faca reiniciado por {player.PlayerName}");
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Round de faca reiniciado por {ChatColors.Yellow}{player.PlayerName}{ChatColors.Default}.");

        var config = _matchConfig;
        ResetKnifeFlowAndContinue(() => StartKnifeRound(config));

        return true;
    }

    public void CancelKnifeRound()
    {
        _flowGeneration++;
        _isActive = false;
        _waitingForSideChoice = false;
        _knifeWinnerSide = CsTeam.None;
        _matchConfig = null;
        _liveManager?.StopLive();
        Console.WriteLine("[Brics] [Knife] Estado da faca cancelado");
    }

    /// <summary>
    /// Fluxo base compartilhado pelo !rr e pela conclusao do round de faca.
    /// </summary>
    private void ResetKnifeFlowAndContinue(Action continuation)
    {
        var generation = ++_flowGeneration;

        _liveManager?.StopLive();
        _knifeWinnerSide = CsTeam.None;
        _waitingForSideChoice = false;
        _isActive = false;

        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand("mp_warmup_end");

        AddFlowTimer(1.0f, generation, continuation);
    }

    private void AddFlowTimer(float delay, int generation, Action callback)
    {
        _plugin.AddTimer(delay, () =>
        {
            if (generation != _flowGeneration)
                return;

            callback();
        });
    }

    /// <summary>
    /// Intercepta tentativas de mudança de time durante o knife round
    /// Retorna true se o jogador foi redirecionado (bloquear o evento)
    /// </summary>
    public bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam)
    {
        if (!_isActive || _matchConfig == null) return false;
        if (!player.IsValid || player.IsBot) return false;

        var steamId = player.SteamID.ToString();
        CsTeam correctTeam = GetCorrectTeam(steamId);

        if (correctTeam == CsTeam.None) return false;

        // Se tentar ir para o time errado, força o correto
        if (newTeam != correctTeam)
        {
            _plugin.AddTimer(0.1f, () =>
            {
                if (player.IsValid)
                {
                    player.ChangeTeam(correctTeam);
                    player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Você pertence ao time {(correctTeam == CsTeam.CounterTerrorist ? "CT" : "T")}!");
                }
            });
            return true;
        }

        return false;
    }

    /// <summary>
    /// Força todos os jogadores para seus times corretos
    /// Team1 = CT, Team2 = T
    /// </summary>
    private void EnforceTeams()
    {
        if (_matchConfig == null) return;

        MatchTeamGuard.Enforce(_matchConfig, team1IsCT: true, "Knife");
    }

    private void ApplyKnifeSettings()
    {
        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand("mp_warmup_end");
        Server.ExecuteCommand("mp_unpause_match");

        Server.ExecuteCommand("mp_give_player_c4 0");
        Server.ExecuteCommand("mp_ct_default_primary \"\"");
        Server.ExecuteCommand("mp_ct_default_secondary \"weapon_knife\"");
        Server.ExecuteCommand("mp_t_default_primary \"\"");
        Server.ExecuteCommand("mp_t_default_secondary \"weapon_knife\"");

        Server.ExecuteCommand("mp_roundtime 1.5");
        Server.ExecuteCommand("mp_roundtime_defuse 1.5");
        Server.ExecuteCommand("mp_freezetime 16");
        Server.ExecuteCommand("mp_maxmoney 0");
        Server.ExecuteCommand("mp_startmoney 0");
        Server.ExecuteCommand("mp_afterroundmoney 0");
        Server.ExecuteCommand("mp_buy_anywhere 0");
        Server.ExecuteCommand("mp_buytime 0");
        Server.ExecuteCommand("mp_free_armor 0");
        Server.ExecuteCommand("mp_friendlyfire 0");

        Server.ExecuteCommand("mp_respawn_on_death_ct 0");
        Server.ExecuteCommand("mp_respawn_on_death_t 0");
        Server.ExecuteCommand("mp_ignore_round_win_conditions 0");
        Server.ExecuteCommand("mp_teammates_are_enemies 0");
        Server.ExecuteCommand("mp_randomspawn 0");
        Server.ExecuteCommand("mp_autoteambalance 0");
        Server.ExecuteCommand("mp_limitteams 0");
    }

    /// <summary>
    /// Delega o início da partida ao MatchRoundLiveManager
    /// </summary>
    private void StartCompetitiveMatch(bool team1StaysCT)
    {
        if (_matchConfig == null) return;

        Console.WriteLine($"[Brics] [Knife] Delegando para MatchRoundLiveManager (Team1={( team1StaysCT ? "CT" : "T")})");

        if (_liveManager != null)
        {
            _liveManager.StartLive(_matchConfig, team1StaysCT);
        }
        else
        {
            // Fallback sem LiveManager
            Console.WriteLine("[Brics] [Knife] LiveManager não configurado, usando fallback");
            Server.ExecuteCommand("mp_give_player_c4 1");
            Server.ExecuteCommand("mp_ct_default_primary \"\"");
            Server.ExecuteCommand("mp_ct_default_secondary \"\"");
            Server.ExecuteCommand("mp_t_default_primary \"\"");
            Server.ExecuteCommand("mp_t_default_secondary \"\"");
            Server.ExecuteCommand("mp_roundtime 1.92");
            Server.ExecuteCommand("mp_freezetime 15");
            Server.ExecuteCommand("mp_maxmoney 16000");
            Server.ExecuteCommand("mp_startmoney 800");
            Server.ExecuteCommand("mp_unpause_match");
            _plugin.AddTimer(2.0f, () => Server.ExecuteCommand("mp_restartgame 5"));
        }
    }

    private CsTeam GetCorrectTeam(string steamId)
    {
        if (_matchConfig == null) return CsTeam.None;
        if (_matchConfig.Team1.Players.ContainsKey(steamId)) return CsTeam.CounterTerrorist;
        if (_matchConfig.Team2.Players.ContainsKey(steamId)) return CsTeam.Terrorist;
        return CsTeam.None;
    }

    private bool IsPlayerInWinnerTeam(string steamId)
    {
        if (_matchConfig == null) return false;
        return _knifeWinnerSide == CsTeam.CounterTerrorist
            ? _matchConfig.Team1.Players.ContainsKey(steamId)
            : _matchConfig.Team2.Players.ContainsKey(steamId);
    }

    private void DisableAndKickBots()
    {
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_join_after_player 0");
        Server.ExecuteCommand("bot_quota 0");
        Server.ExecuteCommand("bot_kick");
        Server.ExecuteCommand("bot_kick all");
        KickAllBots();
    }

    /// <summary>
    /// Remove todos os bots do servidor via API do CS#
    /// </summary>
    private void KickAllBots()
    {
        var bots = Utilities.GetPlayers()
            .Where(p => p != null && p.IsValid && p.IsBot)
            .ToList();

        foreach (var bot in bots)
        {
            try
            {
                Server.ExecuteCommand($"kickid {bot.UserId}");
                Console.WriteLine($"[Brics] [Knife] Bot removido: {bot.PlayerName}");
            }
            catch { }
        }

        Console.WriteLine($"[Brics] [Knife] {bots.Count} bot(s) removido(s)");
    }
}
