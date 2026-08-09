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
    public const string ApiUrl = "https://mixcs2.pt/api/cargos";
    public const string ApiToken = "";
    public const string MatchApiUrl = "https://mixcs2.pt/sala/partida-id-1";
    public const string MatchApiToken = "";
    public const int MinPlayersReady = 10;

    // Ranks e estatisticas
    public const bool RankEnabled = true;
    public const string RankApiUrl = "https://seudominio.com/api/ranks/matches/end";
    public const string RankApiToken = "TOKEN_SECRETO";

    // Gravacao e envio de demos
    public const bool DemoEnabled = true;
    public const string DemoPrefix = "brics";
    public const string DemoApiUrl = "https://seudominio.com/api/demos";
    public const string DemoApiToken = "TOKEN_SECRETO";
    public const bool DemoAutoRecord = true;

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
            MatchApiToken = MatchApiToken,
            MinPlayersReady = MinPlayersReady,
            RankEnabled = RankEnabled,
            RankApiUrl = RankApiUrl,
            RankApiToken = RankApiToken,
            DemoEnabled = DemoEnabled,
            DemoPrefix = DemoPrefix,
            DemoApiUrl = DemoApiUrl,
            DemoApiToken = DemoApiToken,
            DemoAutoRecord = DemoAutoRecord
        };
    }
}
