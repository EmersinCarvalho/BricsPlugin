using Brics;

namespace Brics.Cvars;

/// <summary>
/// Fonte unica das configuracoes do plugin.
/// Altere os valores abaixo e recompile a DLL para aplica-los.
/// </summary>
public static class BricsCvars
{
    // Geral e mensagem de boas-vindas
    public const bool Enabled = true; 
    public const string MensagemBoasVindas = "BEM VINDO AO SERVIDOR BRICS, {NOME}!\nUse !help E VEJA OS COMANDOS DISPONIVEIS!";
    public const bool MostrarNoChat = true;
    public const bool MostrarNoCentro = true;
    public const string CorMensagem = "Green";

    // API de cargos e sistema MIX
    public const string ApiUrl = "https://api.mixcs2.pt/api/cargos";
    public const string ApiToken = "B11380924DBDCFE2DDFAA74C837A4740";
    // GET and room-close POST share the backend and registered server identity.
    public static string BackendBaseUrl => Environment.GetEnvironmentVariable("BRICS_BACKEND_BASE_URL") ?? "https://api.mixcs2.pt";
    public static long ServerId => Environment.GetEnvironmentVariable("BRICS_SERVER_ID") is { } value
        ? (long.TryParse(value, out var id) ? id : 0) : 0;
    public static string MatchApiUrl => BuildMatchApiUrl(ServerId);

    public static string BuildMatchApiUrl(long serverId) => serverId > 0
        ? $"{BackendBaseUrl.TrimEnd('/')}/sala/partida-id-{serverId}"
        : string.Empty;
    // Mesmo valor de BRICS_ROOM_CLOSE_API_TOKEN no backend. Altere e recompile a DLL.
    public const string RoomCloseApiToken = "B11380924DBDCFE2DDFAA74C837A4740";
    // Token provisório do backend MIX/MVP. A variável de ambiente permite trocá-lo
    // no servidor sem recompilar; o valor abaixo preserva a configuração atual.
    private const string DefaultMatchApiToken = "B11380924DBDCFE2DDFAA74C837A4740";
    public static string MatchApiToken => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_MATCH_API_TOKEN"))
        ? DefaultMatchApiToken
        : Environment.GetEnvironmentVariable("BRICS_MATCH_API_TOKEN")!;
    public const int MinPlayersReady = 10;

    // Ranks e estatisticas
    public const bool RankEnabled = true;
    public const string RankApiUrl = "https://api.mixcs2.pt/api/ranks/matches/end";
    public const string RankApiToken = "B11380924DBDCFE2DDFAA74C837A4740";

    // Gravacao e envio de demos
    public const bool DemoEnabled = true;
    public const string DemoApiUrl = "https://api.mixcs2.pt/api/demos";
    public const string DemoApiToken = "B11380924DBDCFE2DDFAA74C837A4740";
    public const bool DemoAutoRecord = true;
    public const string DemoFolder = "Brics/demos";

    // MVP Music. BackendBaseUrl e MatchApiToken sao reutilizados para evitar outra infraestrutura/credencial.
    public const bool MvpMusicEnabled = true;
    public const bool MvpMusicChatMessages = true;
    public const bool MvpMusicSuppressDefaultMusic = true;
    // true: deixa a musica padrao do CS2 tocar quando nao ha preferencia MVP valida; false: silencia-a.
    public const bool MvpMusicKeepDefaultWhenNoSelection = true;
    public const string MvpMusicPageUrl = "https://mixcs2.pt/musicas-mvp";
    public const float MvpMusicRefreshIntervalSeconds = 60f;
    public const bool MvpMusicDiagnosticLogs = false;

    // Live Match State (POST /sala/live-state). Reutiliza BackendBaseUrl e BRICS_LIVE_STATE_API_TOKEN / BRICS_MATCH_API_TOKEN.
    public static bool LiveMatchEnabled => ParseBoolEnv("BRICS_LIVE_MATCH_ENABLED", true);
    public static string LiveMatchApiUrl => Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_API_URL")?.Trim() ?? string.Empty;
    public static string LiveMatchApiToken => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_API_TOKEN"))
        ? MatchApiToken
        : Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_API_TOKEN")!.Trim();
    public static int LiveMatchSyncIntervalSeconds => Math.Max(5, ParseIntEnv("BRICS_LIVE_STATE_SYNC_INTERVAL_SECONDS", 30));
    public static int LiveMatchTimeoutSeconds => Math.Clamp(ParseIntEnv("BRICS_LIVE_STATE_TIMEOUT_SECONDS", 5), 1, 30);
    public static int LiveMatchMaxRetries => Math.Clamp(ParseIntEnv("BRICS_LIVE_STATE_MAX_RETRIES", 3), 0, 10);
    public static bool LiveMatchDebug => ParseBoolEnv("BRICS_LIVE_STATE_DEBUG", false);

    public static string BuildLiveMatchApiUrl(string? configuredUrl, string backendBaseUrl)
    {
        var explicitUrl = configuredUrl?.Trim();
        if (!string.IsNullOrWhiteSpace(explicitUrl))
            return explicitUrl;

        var baseUrl = backendBaseUrl?.Trim().TrimEnd('/') ?? string.Empty;
        return string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : $"{baseUrl}/sala/live-state";
    }

    private static bool ParseBoolEnv(string name, bool defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name)?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return defaultValue;

        if (bool.TryParse(raw, out var parsed))
            return parsed;

        return raw switch
        {
            "1" => true,
            "0" => false,
            _ => defaultValue
        };
    }

    private static int ParseIntEnv(string name, int defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name)?.Trim();
        return int.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

    public static BricsConfig CreateConfig()
    {
        return new BricsConfig
        {
            Enabled = Enabled,
            MensagemBoasVindas = MensagemBoasVindas,
            MostrarNoChat = MostrarNoChat,
            MostrarNoCentro = MostrarNoCentro,
            CorMensagem = CorMensagem,
            ApiUrl = ApiUrl,
            ApiToken = ApiToken,
            MatchApiUrl = MatchApiUrl,
            BackendBaseUrl = BackendBaseUrl,
            ServerId = ServerId,
            RoomCloseApiToken = RoomCloseApiToken,
            MatchApiToken = MatchApiToken,
            MinPlayersReady = MinPlayersReady,
            RankEnabled = RankEnabled,
            RankApiUrl = RankApiUrl,
            RankApiToken = RankApiToken,
            DemoEnabled = DemoEnabled,
            DemoApiUrl = DemoApiUrl,
            DemoApiToken = DemoApiToken,
            DemoAutoRecord = DemoAutoRecord,
            DemoFolder = DemoFolder,
            MvpMusicEnabled = MvpMusicEnabled,
            MvpMusicChatMessages = MvpMusicChatMessages,
            MvpMusicSuppressDefaultMusic = MvpMusicSuppressDefaultMusic,
            MvpMusicKeepDefaultWhenNoSelection = MvpMusicKeepDefaultWhenNoSelection,
            MvpMusicPageUrl = MvpMusicPageUrl,
            MvpMusicRefreshIntervalSeconds = MvpMusicRefreshIntervalSeconds,
            MvpMusicDiagnosticLogs = MvpMusicDiagnosticLogs,
            LiveMatchEnabled = LiveMatchEnabled,
            LiveMatchApiUrl = LiveMatchApiUrl,
            LiveMatchApiToken = LiveMatchApiToken,
            LiveMatchSyncIntervalSeconds = LiveMatchSyncIntervalSeconds,
            LiveMatchTimeoutSeconds = LiveMatchTimeoutSeconds,
            LiveMatchMaxRetries = LiveMatchMaxRetries,
            LiveMatchDebug = LiveMatchDebug
        };
    }
}
