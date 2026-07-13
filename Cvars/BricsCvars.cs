using Brics;

namespace Brics.Cvars;

/// <summary>
/// Configuracao embutida do plugin. Altere estes valores e recompile a DLL.
/// </summary>
public static class BricsCvars
{
    public const bool Enabled = true;
    public const string MensagemBoasVindas = "BEM VINDO AO SERVIDOR BRICS, {NOME}!\nUse !help E VEJA OS COMANDOS DISPONIVEIS!";
    public const bool MostrarNoChat = true;
    public const bool MostrarNoCentro = true;
    public const string CorMensagem = "Green";

    public const string ApiUrl = "https://mixcs2.pt/api/cargos";
    public const string ApiToken = "";
    public const string MatchApiUrl = "https://mixcs2.pt/sala/partida-id-1";
    public const string MatchApiToken = "";
    public const int MinPlayersReady = 10;

    public const bool RankEnabled = true;
    public const string RankApiUrl = "https://mixcs2.pt/api/ranks/matches/end";
    public const string RankApiToken = "B11380924DBDCFE2DDFAA74C837A4740";
    public const bool NoShowEnabled = true;
    public const string NoShowApiUrl = "https://mixcs2.pt/api/ranks/matches/no-shows";

    public const bool DemoEnabled = true;
    public const string DemoPrefix = "brics";
    public const string DemoApiUrl = "https://seudominio.com/api/demos";
    public const string DemoApiToken = "TOKEN_SECRETO";
    public const bool DemoAutoRecord = true;
    public const bool DemoServerStorageEnabled = true;
    public const string DemoServerStorageFolder = "demos";
    public const int DemoServerStorageMaxFiles = 7;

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
            NoShowEnabled = NoShowEnabled,
            NoShowApiUrl = NoShowApiUrl,
            DemoEnabled = DemoEnabled,
            DemoPrefix = DemoPrefix,
            DemoApiUrl = DemoApiUrl,
            DemoApiToken = DemoApiToken,
            DemoAutoRecord = DemoAutoRecord,
            DemoServerStorageEnabled = DemoServerStorageEnabled,
            DemoServerStorageFolder = DemoServerStorageFolder,
            DemoServerStorageMaxFiles = DemoServerStorageMaxFiles
        };
    }
}
