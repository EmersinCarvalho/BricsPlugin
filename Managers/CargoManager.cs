using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

/// <summary>
/// Gerenciador de cargos dos jogadores
/// Interface para desacoplar de dependências
/// </summary>
public interface ICargoManager
{
    string GetCargoNome(int cargoId);
    bool TemCodinome(int cargoId);
    string GetCodinomeTag(int cargoId);
    char GetCodinomeChatColor(int cargoId);
    int? GetPlayerRank(string steamId);
    Task UpdateRanksFromApi();
    Task UpdateIfNeeded();
    void ProcessPlayerRank(CCSPlayerController player, string steamId, string playerName);
    string GetPlayerInfo(CCSPlayerController player);
    Task ForceUpdate();
}

/// <summary>
/// Implementação do gerenciador de cargos dos jogadores
/// </summary>
public class CargoManager : ICargoManager
{
    private readonly BasePlugin _plugin;
    private readonly string _apiUrl;
    private readonly string _apiToken;
    private Dictionary<string, int> _playerRanks = new Dictionary<string, int>();
    private DateTime _lastUpdate = DateTime.MinValue;
    private readonly TimeSpan _cacheExpiration = TimeSpan.FromMinutes(5);
    private bool _isUpdating = false;

    public CargoManager(BasePlugin plugin, string apiUrl, string apiToken)
    {
        _plugin = plugin;
        _apiUrl = apiUrl;
        _apiToken = apiToken;
    }

    /// <summary>
    /// Obtém o nome do cargo baseado no ID
    /// </summary>
    public string GetCargoNome(int cargoId)
    {
        return cargoId switch
        {
            1 => "MEMBRO",
            2 => "VIP",
            3 => "ADM",
            4 => "ADM E VIP",
            5 => "MASTER",
            6 => "CEO",
            _ => "DESCONHECIDO"
        };
    }

    /// <summary>
    /// Verifica se o cargo tem direito a codinome
    /// </summary>
    public bool TemCodinome(int cargoId)
    {
        return cargoId == 2 || cargoId == 4 || cargoId == 6;
    }

    /// <summary>
    /// Obtém o texto do codinome baseado no cargo
    /// </summary>
    public string GetCodinomeTag(int cargoId)
    {
        return cargoId switch
        {
            2 => "★VIP",      // VIP com estrela
            4 => "★VIP",      // ADM E VIP com estrela
            6 => "★CEO",      // CEO com estrela
            _ => ""
        };
    }

    /// <summary>
    /// Obtém a cor do chat para o codinome
    /// </summary>
    public char GetCodinomeChatColor(int cargoId)
    {
        return cargoId switch
        {
            2 => ChatColors.Blue,      // VIP - Azul
            4 => ChatColors.Blue,      // ADM E VIP - Azul
            6 => ChatColors.Red,       // CEO - Vermelho
            _ => ChatColors.Default
        };
    }

    /// <summary>
    /// Obtém o cargo de um jogador pelo SteamID
    /// </summary>
    public int? GetPlayerRank(string steamId)
    {
        if (_playerRanks.ContainsKey(steamId))
        {
            return _playerRanks[steamId];
        }
        return null;
    }

    /// <summary>
    /// Verifica se o cache está expirado
    /// </summary>
    private bool IsCacheExpired()
    {
        return DateTime.Now - _lastUpdate > _cacheExpiration;
    }

    /// <summary>
    /// Atualiza os dados de cargos da API
    /// </summary>
    public async Task UpdateRanksFromApi()
    {
        // Verifica se a API está configurada
        if (string.IsNullOrWhiteSpace(_apiUrl))
        {
            Console.WriteLine("[Brics] [RankManager] URL da API não configurada!");
            return;
        }

        // Evita múltiplas atualizações simultâneas
        if (_isUpdating)
        {
            Console.WriteLine("[Brics] [RankManager] Atualização já em andamento...");
            return;
        }

        _isUpdating = true;

        try
        {
            Console.WriteLine($"[Brics] [RankManager] Buscando dados da API: {_apiUrl}");

            using (var httpClient = new HttpClient())
            {
                // Timeout de 10 segundos
                httpClient.Timeout = TimeSpan.FromSeconds(10);

                // Adiciona headers se configurado
                if (!string.IsNullOrWhiteSpace(_apiToken))
                {
                    httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiToken}");
                }

                var response = await httpClient.GetAsync(_apiUrl);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[Brics] [RankManager] Erro HTTP: {response.StatusCode}");
                    return;
                }

                var jsonContent = await response.Content.ReadAsStringAsync();
                var rankData = JsonSerializer.Deserialize<CargoApiResponse>(jsonContent);

                if (rankData == null || !rankData.Success)
                {
                    Console.WriteLine("[Brics] [RankManager] Resposta inválida da API!");
                    return;
                }

                // Limpa o cache anterior
                _playerRanks.Clear();

                // Popula o novo cache (apenas cargos 2, 3, 4 e 6)
                int carregados = 0;
                foreach (var data in rankData.Data)
                {
                    if (!string.IsNullOrWhiteSpace(data.SteamId))
                    {
                        // Filtra apenas os cargos que interessam: 2 (VIP), 3 (ADM), 4 (ADM E VIP), 6 (CEO)
                        if (data.CargoId == 2 || data.CargoId == 3 || data.CargoId == 4 || data.CargoId == 6)
                        {
                            _playerRanks[data.SteamId] = data.CargoId;
                            carregados++;
                            Console.WriteLine($"[Brics] [RankManager] - SteamID: {data.SteamId} => Cargo: {data.CargoId} ({GetCargoNome(data.CargoId)})");
                        }
                    }
                }

                _lastUpdate = DateTime.Now;
                Console.WriteLine($"[Brics] [RankManager] ✓ {carregados} cargos relevantes carregados (de {rankData.Count} total)!");
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"[Brics] [RankManager] Erro de rede: {ex.Message}");
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[Brics] [RankManager] Erro ao processar JSON: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [RankManager] Erro inesperado: {ex.Message}");
        }
        finally
        {
            _isUpdating = false;
        }
    }

    /// <summary>
    /// Atualiza os cargos se necessário (verifica cache)
    /// </summary>
    public async Task UpdateIfNeeded()
    {
        if (IsCacheExpired() || _playerRanks.Count == 0)
        {
            await UpdateRanksFromApi();
        }
    }

    /// <summary>
    /// Processa o cargo do jogador (executa na thread principal)
    /// </summary>
    public void ProcessPlayerRank(CCSPlayerController player, string steamId, string playerName)
    {
        Console.WriteLine($"[Brics] [RankManager] ProcessPlayerRank para: {playerName} (SteamID: {steamId})");
        
        if (player == null || !player.IsValid)
        {
            Console.WriteLine("[Brics] [RankManager] Jogador inválido");
            return;
        }

        // Verifica se precisa atualizar o cache
        if (IsCacheExpired() || _playerRanks.Count == 0)
        {
            Console.WriteLine("[Brics] [RankManager] Cache expirado, atualizando...");
            Task.Run(async () => 
            {
                await UpdateRanksFromApi();
                // Após atualizar, processa novamente na thread principal
                Server.NextFrame(() => ApplyRankToPlayer(player, steamId, playerName));
            });
        }
        else
        {
            // Cache válido, aplica imediatamente
            ApplyRankToPlayer(player, steamId, playerName);
        }
    }

    /// <summary>
    /// Aplica o cargo ao jogador (executa na thread principal)
    /// </summary>
    private void ApplyRankToPlayer(CCSPlayerController player, string steamId, string playerName)
    {
        if (player == null || !player.IsValid)
        {
            Console.WriteLine($"[Brics] [RankManager] Jogador {playerName} não está mais válido");
            return;
        }

        var cargo = GetPlayerRank(steamId);

        if (cargo.HasValue)
        {
            var cargoNome = GetCargoNome(cargo.Value);
            Console.WriteLine($"[Brics] [RankManager] {playerName} tem cargo: {cargoNome} (ID: {cargo.Value})");

            // Aplica codinome se necessário
            if (TemCodinome(cargo.Value))
            {
                var codinomeTag = GetCodinomeTag(cargo.Value);
                Console.WriteLine($"[Brics] [RankManager] Cargo {cargo.Value} tem direito a codinome: [{codinomeTag}]");
                
                // Aplica imediatamente e reaaplica para garantir
                ApplyClanTag(player, codinomeTag);
                _plugin.AddTimer(1.0f, () => ApplyClanTag(player, codinomeTag));
                _plugin.AddTimer(3.0f, () => ApplyClanTag(player, codinomeTag));
                _plugin.AddTimer(5.0f, () => ApplyClanTag(player, codinomeTag));
            }
            else
            {
                Console.WriteLine($"[Brics] [RankManager] {playerName} não tem codinome (Cargo: {cargo.Value} - {cargoNome})");
                // Remove a tag se o jogador perdeu o codinome
                ApplyClanTag(player, "");
                _plugin.AddTimer(1.0f, () => ApplyClanTag(player, ""));
            }
        }
        else
        {
            Console.WriteLine($"[Brics] [RankManager] Cargo não encontrado para {playerName} (SteamID: {steamId})");
            Console.WriteLine($"[Brics] [RankManager] Total de cargos no cache: {_playerRanks.Count}");
            // Remove a tag se o jogador não tem cargo registrado
            ApplyClanTag(player, "");
        }
    }

    /// <summary>
    /// Aplica o clan tag ao jogador
    /// </summary>
    private void ApplyClanTag(CCSPlayerController player, string tag)
    {
        if (player == null)
        {
            Console.WriteLine("[Brics] [RankManager] ApplyClanTag: player é null");
            return;
        }
        
        if (!player.IsValid)
        {
            Console.WriteLine($"[Brics] [RankManager] ApplyClanTag: player não é válido");
            return;
        }

        try
        {
            var playerName = player.PlayerName;
            Console.WriteLine($"[Brics] [RankManager] Aplicando tag [{tag}] para {playerName}...");
            
            // Define o clan tag
            player.Clan = tag;
            
            // Força atualização do estado
            Utilities.SetStateChanged(player, "CCSPlayerController", "m_szClan");
            
            Console.WriteLine($"[Brics] [RankManager] ✓ Tag [{tag}] aplicada para {playerName} | Clan atual: '{player.Clan}'");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [RankManager] ✗ Erro ao aplicar tag [{tag}]: {ex.Message}");
            Console.WriteLine($"[Brics] [RankManager] Stack: {ex.StackTrace}");
        }
    }

    /// <summary>
    /// Obtém informações de um jogador
    /// </summary>
    public string GetPlayerInfo(CCSPlayerController player)
    {
        if (player == null || !player.IsValid)
            return "Jogador inválido";

        var steamId = player.SteamID.ToString();
        var cargo = GetPlayerRank(steamId);

        if (cargo.HasValue)
        {
            var cargoNome = GetCargoNome(cargo.Value);
            var codinome = TemCodinome(cargo.Value) ? $"[{GetCodinomeTag(cargo.Value)}]" : "SEM TAG";
            return $"{player.PlayerName} | Cargo: {cargoNome} (ID: {cargo.Value}) | Codinome: {codinome}";
        }

        return $"{player.PlayerName} | Sem cargo registrado";
    }

    /// <summary>
    /// Força atualização manual dos dados
    /// </summary>
    public async Task ForceUpdate()
    {
        _lastUpdate = DateTime.MinValue; // Força expiração do cache
        await UpdateRanksFromApi();
    }
}
