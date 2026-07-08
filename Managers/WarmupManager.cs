using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;

namespace Brics.Managers;

/// <summary>
/// Interface para gerenciamento de aquecimento
/// </summary>
public interface IWarmupManager
{
    void StartWarmup();
    void EndWarmup();
    bool IsWarmupActive();
    void SetMatchManager(IMatchManager matchManager);
    HookResult OnItemPurchase(EventItemPurchase @event, GameEventInfo info);
    HookResult OnPlayerSpawn(EventPlayerSpawn @event);
    void OnHumanPlayerConnected();
    void OnHumanPlayerDisconnected();
    void ResetState();
}

/// <summary>
/// Gerenciador de Aquecimento (Warmup) antes da partida MIX
/// Configura modo mata-mata com tempo infinito
/// </summary>
public class WarmupManager : IWarmupManager
{
    private readonly BasePlugin _plugin;
    private IMatchManager? _matchManager;
    private bool _isWarmupActive = false;
    private CounterStrikeSharp.API.Modules.Timers.Timer? _reminderTimer = null;
    private readonly Random _random = new Random();

    public WarmupManager(BasePlugin plugin)
    {
        _plugin = plugin;
    }

    public void SetMatchManager(IMatchManager matchManager)
    {
        _matchManager = matchManager;
    }

    /// <summary>
    /// Inicia o aquecimento com configurações de mata-mata
    /// </summary>
    public void StartWarmup()
    {
        if (_isWarmupActive)
        {
            Console.WriteLine("[Brics] [Warmup] Aquecimento já está ativo");
            return;
        }

        Console.WriteLine("[Brics] [Warmup] Iniciando modo aquecimento (Mata-Mata Infinito)");
        _isWarmupActive = true;

        Server.NextFrame(() =>
        {
            try
            {
                Console.WriteLine("[Brics] [Warmup] Aplicando configurações de warmup...");
                
                // Modo Deathmatch — usa spawns aleatórios no mapa, não CT/T fixos
                
                // Configurações de Deathmatch/Mata-Mata
                Server.ExecuteCommand("game_type 1");
                Server.ExecuteCommand("game_mode 2");
                Server.ExecuteCommand("mp_respawn_on_death_ct 1");         // Respawn automático CT
                Server.ExecuteCommand("mp_respawn_on_death_t 1");          // Respawn automático T
                Server.ExecuteCommand("mp_respawnwavetime_ct 0");          // Respawn instantâneo CT
                Server.ExecuteCommand("mp_respawnwavetime_t 0");           // Respawn instantâneo T
                Server.ExecuteCommand("mp_respawn_immunitytime 0");        // Sem imunidade ao respawn
                Server.ExecuteCommand("mp_dm_teammode 0");                 // Free-for-all (todos contra todos)
                Server.ExecuteCommand("mp_dm_bonus_percent_respawn 0");    // Sem bônus de respawn
                Server.ExecuteCommand("mp_randomspawn 1");                 // Spawns aleatórios pelo mapa
                Server.ExecuteCommand("mp_randomspawn_los 0");             // Sem checagem de linha de visão no spawn
                Server.ExecuteCommand("mp_free_armor 2");                  // Armadura + capacete grátis
                Server.ExecuteCommand("mp_friendlyfire 0");                // Sem fogo amigo (todos são inimigos)
                Server.ExecuteCommand("mp_teammates_are_enemies 1");       // Free-for-all: todos são inimigos
                Server.ExecuteCommand("mp_autokick 0");                    // Desativa kick automático
                Server.ExecuteCommand("mp_tkpunish 0");                    // Sem punição por TK
                Server.ExecuteCommand("mp_damage_scale_ct_body 1");        // Dano normal
                Server.ExecuteCommand("mp_damage_scale_t_body 1");         // Dano normal
                
                // Economia
                Server.ExecuteCommand("mp_maxmoney 60000");                // Dinheiro máximo
                Server.ExecuteCommand("mp_startmoney 60000");              // Dinheiro inicial
                Server.ExecuteCommand("mp_buytime 9999");                  // Tempo de compra infinito
                Server.ExecuteCommand("mp_buy_anywhere 1");                // Comprar em qualquer lugar
                Server.ExecuteCommand("mp_buy_during_immunity 0");         // Pode comprar durante imunidade
                Server.ExecuteCommand("mp_afterroundmoney 60000");         // Dinheiro após cada round
                Server.ExecuteCommand("mp_playercashawards 0");            // Sem prêmio por kill
                Server.ExecuteCommand("mp_teamcashawards 0");              // Sem prêmio de time
                Server.ExecuteCommand("sv_buy_status_override 0");         // Permite compra sempre (0 = sem restrições)
                Server.ExecuteCommand("mp_weapons_allow_map_placed 1");    // Permite armas no mapa
                
                // Restringe compra de granadas — apenas armas permitidas no aquecimento
                
                // Tempo de round e partida
                Server.ExecuteCommand("mp_roundtime 20");                  // 20 minutos de round
                Server.ExecuteCommand("mp_roundtime_defuse 20");           // 20 minutos para defuse
                Server.ExecuteCommand("mp_roundtime_hostage 20");          // 20 minutos para resgate
                Server.ExecuteCommand("mp_freezetime 0");                  // Sem freezetime
                Server.ExecuteCommand("mp_ignore_round_win_conditions 1"); // Ignora condições de vitória
                
                // Desativa limites de morte
                Server.ExecuteCommand("mp_death_drop_gun 0");              // Nao solta arma ao morrer
                Server.ExecuteCommand("mp_death_drop_grenade 0");          // Nao solta granadas ao morrer
                Server.ExecuteCommand("mp_death_drop_defuser 0");          // Nao solta kit defuse ao morrer
                Server.ExecuteCommand("mp_death_drop_c4 0");               // Nao solta C4 ao morrer
                Server.ExecuteCommand("mp_defuser_allocation 0");           // Sem kit de defuse automático
                
                // Bots para preencher o aquecimento — saem conforme jogadores entram
                Server.ExecuteCommand("bot_chatter off");                  // Desliga chat de bots
                Server.ExecuteCommand("bot_join_after_player 1");          // Bots entram após jogadores (preenche slots)
                Server.ExecuteCommand("bot_quota_mode fill");              // Mantém total = quota
                Server.ExecuteCommand("mp_autoteambalance 0");             // Desativa balanceamento automático
                Server.ExecuteCommand("mp_limitteams 0");                  // Remove limite de diferença entre times
                Server.ExecuteCommand("mp_autokick 0");                    // Não kicka por inatividade
                
                // Aguarda 1 segundo e reinicia para aplicar game_type/game_mode
                _plugin.AddTimer(1.0f, () =>
                {
                    Server.ExecuteCommand("mp_restartgame 1");
                    Console.WriteLine("[Brics] [Warmup] Round reiniciado para aplicar configurações");
                    
                    // Define quota de bots após o restart (preenche slots vazios até 10)
                    _plugin.AddTimer(1.5f, () => UpdateBotQuota());
                });

                // Aguarda 2 segundos para mostrar mensagem (após restart)
                _plugin.AddTimer(2.0f, () =>
                {
                    PrintWarmupReminder();
                    
                    // Inicia timer que repete a mensagem a cada 15 segundos
                    _reminderTimer = _plugin.AddTimer(15.0f, () =>
                    {
                        if (_isWarmupActive)
                            PrintWarmupReminder();
                    }, TimerFlags.REPEAT);
                });
                
                Console.WriteLine("[Brics] [Warmup] Configurações de warmup enviadas");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Brics] [Warmup] Erro ao iniciar warmup: {ex.Message}");
            }
        });
    }

    /// <summary>
    /// Exibe a mensagem de lembrete com jogadores faltando
    /// </summary>
    private void PrintWarmupReminder()
    {
        Server.PrintToChatAll($" {ChatColors.Green}[BRICS]{ChatColors.Default} Modo Aquecimento! Digite {ChatColors.Green}!mix{ChatColors.Default} quando estiver pronto.");

        if (_matchManager != null)
        {
            var missing = _matchManager.GetMissingPlayers();
            if (missing.Count > 0)
            {
                var mix = _matchManager.GetCurrentMix();
                var readyCount = mix?.PlayersReady.Count ?? 0;
                var minPlayers = readyCount + missing.Count;
                Server.PrintToChatAll($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando ({readyCount}/{minPlayers}): {string.Join(", ", missing)}");
            }
        }
    }

    /// <summary>
    /// Finaliza o aquecimento e restaura configurações competitivas
    /// </summary>
    public void EndWarmup()
    {
        if (!_isWarmupActive)
        {
            Console.WriteLine("[Brics] [Warmup] Aquecimento não está ativo");
            return;
        }

        Console.WriteLine("[Brics] [Warmup] Finalizando modo aquecimento");
        _isWarmupActive = false;
        
        // Para o timer de lembrete
        if (_reminderTimer != null)
        {
            _reminderTimer.Kill();
            _reminderTimer = null;
        }

        Server.NextFrame(() =>
        {
            try
            {
                // Finaliza o warmup — remove todos os bots
                Server.ExecuteCommand("bot_quota_mode normal");
                Server.ExecuteCommand("bot_join_after_player 0");
                Server.ExecuteCommand("bot_quota 0");
                Server.ExecuteCommand("bot_kick");
                Server.ExecuteCommand("bot_kick all");
                Server.ExecuteCommand("mp_warmup_pausetimer 0");
                Server.ExecuteCommand("mp_warmup_end");
                
                // Restaura modo competitivo (sobrescreve o game_type 1 / game_mode 2 do warmup)
                Server.ExecuteCommand("game_type 0");                      // Classic
                Server.ExecuteCommand("game_mode 1");                      // Competitive
                
                // Restaura configurações competitivas
                Server.ExecuteCommand("mp_respawn_on_death_ct 0");         // Desativa respawn CT
                Server.ExecuteCommand("mp_respawn_on_death_t 0");          // Desativa respawn T
                Server.ExecuteCommand("mp_free_armor 0");                  // Remove armadura grátis
                Server.ExecuteCommand("mp_friendlyfire 0");                // Desativa fogo amigo
                Server.ExecuteCommand("mp_teammates_are_enemies 0");       // Restaura modo normal
                Server.ExecuteCommand("mp_randomspawn 0");                 // Desativa spawns aleatórios
                Server.ExecuteCommand("mp_buytime 20");                    // Tempo de compra normal (20s)
                Server.ExecuteCommand("mp_buy_anywhere 0");                // Comprar só na spawn
                Server.ExecuteCommand("mp_roundtime 1.92");                // 1:55 minutos
                Server.ExecuteCommand("mp_roundtime_defuse 1.92");         // 1:55 minutos
                Server.ExecuteCommand("mp_freezetime 15");                 // 15s de freezetime
                Server.ExecuteCommand("mp_maxmoney 16000");                // Dinheiro máximo padrão

                Server.PrintToChatAll($" {ChatColors.Green}[BRICS]{ChatColors.Default} Aquecimento finalizado! Iniciando partida...");
                Console.WriteLine("[Brics] [Warmup] Aquecimento finalizado");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Brics] [Warmup] Erro ao finalizar warmup: {ex.Message}");
            }
        });
    }

    /// <summary>
    /// Verifica se o aquecimento está ativo
    /// </summary>
    public bool IsWarmupActive()
    {
        return _isWarmupActive;
    }

    /// <summary>
    /// Reseta o estado interno sem aplicar configurações — usado antes de changelevel
    /// </summary>
    public void ResetState()
    {
        _isWarmupActive = false;
        if (_reminderTimer != null)
        {
            _reminderTimer.Kill();
            _reminderTimer = null;
        }
        Console.WriteLine("[Brics] [Warmup] Estado resetado");
    }

    private const int MaxBotsWarmup = 5;

    /// <summary>
    /// Calcula e aplica a quota de bots: MaxBots - jogadores humanos reais
    /// </summary>
    private void UpdateBotQuota()
    {
        if (!_isWarmupActive) return;

        var humanCount = Utilities.GetPlayers()
            .Count(p => p != null && p.IsValid && !p.IsBot);

        var quota = Math.Max(0, MaxBotsWarmup - humanCount);
        Server.ExecuteCommand($"bot_quota {quota}");
        Console.WriteLine($"[Brics] [Warmup] Bots: quota={quota} (humanos={humanCount})");
    }

    /// <summary>
    /// Chamado quando um jogador humano entra — reduz um bot
    /// </summary>
    public void OnHumanPlayerConnected()
    {
        if (!_isWarmupActive) return;
        _plugin.AddTimer(2.0f, () => UpdateBotQuota());
    }

    /// <summary>
    /// Chamado quando um jogador humano sai — adiciona um bot de volta
    /// </summary>
    public void OnHumanPlayerDisconnected()
    {
        if (!_isWarmupActive) return;
        _plugin.AddTimer(1.0f, () => UpdateBotQuota());
    }

    // Utilitários bloqueados durante o aquecimento
    private static readonly HashSet<string> _blockedItems = new(StringComparer.OrdinalIgnoreCase)
    {
        "weapon_hegrenade",
        "weapon_smokegrenade",
        "weapon_flashbang",
        "weapon_molotov",
        "weapon_incgrenade",
        "weapon_decoy",
        "weapon_tagrenade",
        "weapon_snowball",
    };

    /// <summary>
    /// Intercepta compras durante o aquecimento — bloqueia utilitários e devolve o dinheiro
    /// </summary>
    public HookResult OnItemPurchase(EventItemPurchase @event, GameEventInfo info)
    {
        if (!_isWarmupActive)
            return HookResult.Continue;

        var player = @event.Userid;
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        var weapon = @event.Weapon;
        if (!_blockedItems.Contains(weapon))
            return HookResult.Continue;

        // Remove o item comprado
        var pawn = player.PlayerPawn?.Value;
        if (pawn?.WeaponServices != null)
        {
            var toRemove = pawn.WeaponServices.MyWeapons
                .Select(w => w.Value)
                .FirstOrDefault(w => w != null && w.DesignerName.Contains(weapon, StringComparison.OrdinalIgnoreCase));

            toRemove?.Remove();
        }

        player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Utilitários bloqueados durante o aquecimento!");
        Console.WriteLine($"[Brics] [Warmup] {player.PlayerName} tentou comprar {weapon} — bloqueado");

        return HookResult.Continue;
    }

    public HookResult OnPlayerSpawn(EventPlayerSpawn @event)
    {
        return HookResult.Continue;
    }

    private void TeleportToRandomMapSpawn(CCSPlayerController player)
    {
        if (!_isWarmupActive || !player.IsValid || !player.PawnIsAlive)
            return;

        try
        {
            var spawns = Utilities.FindAllEntitiesByDesignerName<CBaseEntity>("info_player_terrorist")
                .Concat(Utilities.FindAllEntitiesByDesignerName<CBaseEntity>("info_player_counterterrorist"))
                .Where(spawn => spawn != null && spawn.IsValid && spawn.AbsOrigin != null)
                .ToList();

            if (spawns.Count == 0)
                return;

            var spawnPoint = spawns[_random.Next(spawns.Count)];
            var pawn = player.PlayerPawn?.Value;
            if (pawn == null || !pawn.IsValid)
                return;

            pawn.Teleport(spawnPoint.AbsOrigin!, spawnPoint.AbsRotation, new Vector(0, 0, 0));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Warmup] Erro ao mover spawn aleatorio: {ex.Message}");
        }
    }
}
