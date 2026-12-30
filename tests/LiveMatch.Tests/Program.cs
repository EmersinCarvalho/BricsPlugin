using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Brics.Commands;
using Brics.Managers;
using Brics.Models;
using Brics.Services;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

// Optional isolated E2E mode against dotrak Express/Socket.IO test harness.
if (args.Length >= 4 && args[0] == "--e2e-url" && args[2] == "--e2e-token")
{
    var e2eUrl = args[1];
    var e2eToken = args[3];
    await RunIsolatedE2E(e2eUrl, e2eToken);
    return 0;
}

var passed = 0;

// 1. Snapshot immutability & no side effects on RankStatsManager
await Run("Snapshot e imutavel e nao reseta nem altera RankStatsManager", () =>
{
    var rankApi = new FakeRankApiClient();
    var rank = new RankStatsManager(rankApi, enabled: true);
    var cfg = MakeConfig(367, "de_mirage");
    var players = MakePlayers(cfg, team1IsCt: true);
    Utilities.Players = players;

    rank.StartMatch(cfg, team1IsCT: true);
    rank.RecordPlayerHurt(new EventPlayerHurt { Attacker = players[0], Userid = players[5], DmgHealth = 100 });
    rank.RecordPlayerDeath(new EventPlayerDeath { Attacker = players[0], Userid = players[5], Assister = players[1], Headshot = true });
    rank.RecordBombPlanted(new EventBombPlanted { Userid = players[0] });
    rank.RecordRoundMvp(new EventRoundMvp { Userid = players[0] });
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });

    var snap1 = rank.GetCurrentSnapshot();
    Check(snap1 != null && snap1.RoundsPlayed == 1 && snap1.Team1Rounds == 1 && snap1.Team2Rounds == 0);
    Check(snap1!.Players.Single(p => p.SteamId == "76561198000000101").Kills == 1);
    Check(snap1.Players.Single(p => p.SteamId == "76561198000000101").Headshots == 1);
    Check(snap1.Players.Single(p => p.SteamId == "76561198000000101").Damage == 100);
    Check(snap1.Players.Single(p => p.SteamId == "76561198000000101").Plants == 1);
    Check(snap1.Players.Single(p => p.SteamId == "76561198000000101").Mvps == 1);
    Check(snap1.Players.Single(p => p.SteamId == "76561198000000102").Assists == 1);
    Check(rank.IsTracking && rankApi.Sent.Count == 0);

    // FinishAndSendAsync ainda envia tudo corretamente sem campo extra quebrando contrato antigo.
    rank.FinishAndSendAsync().GetAwaiter().GetResult();
    Check(!rank.IsTracking && rankApi.Sent.Count == 1);
    Check(rankApi.Sent[0].Team1Rounds == 1 && rankApi.Sent[0].Team2Rounds == 0);
    Check(rank.GetCurrentSnapshot() == null);
    return Task.CompletedTask;
});

// 2. Ciclo completo: inicio 0x0, vitoria T1, vitoria T2, halftime 8x4, troca de lados, 12x12 overtime, final 13x9
await Run("Inicio 0x0, vitorias T1/T2, intervalo 8x4 e troca CT/TR sem inverter placar", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(367, "de_mirage");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rankApi = new FakeRankApiClient();
    var rank = new RankStatsManager(rankApi, enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    await WaitUntil(() => handler.Payloads.Count >= 1);
    var start = handler.Payloads[0];
    Check(start.Status == "live" && start.Round == 1 && start.TeamA.Score == 0 && start.TeamB.Score == 0);
    Check(start.TeamA.Side == "CT" && start.TeamB.Side == "TR" && start.ScoreSynced);

    // T1 ganha 1 round -> 1x0
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 2);
    Check(handler.Payloads[1].TeamA.Score == 1 && handler.Payloads[1].TeamB.Score == 0);

    // T2 ganha 1 round -> 1x1
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 3);
    Check(handler.Payloads[2].TeamA.Score == 1 && handler.Payloads[2].TeamB.Score == 1);

    // Avanca ate 8x4 (fim do 1º tempo = 12 rounds)
    for (var i = 0; i < 7; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    for (var i = 0; i < 3; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 4);
    var ht = handler.Payloads[3];
    Check(ht.Status == "halftime" && ht.Round == 12 && ht.TeamA.Score == 8 && ht.TeamB.Score == 4);
    Check(ht.TeamA.Side == "CT" && ht.TeamB.Side == "TR");

    // Troca de lados: Team1 -> TR, Team2 -> CT. Placar deve continuar 8x4!
    SwapSides(players);
    live.OnRoundStart();
    await WaitUntil(() => handler.Payloads.Count >= 5);
    var swapped = handler.Payloads[4];
    Check(swapped.Status == "live" && swapped.Round == 13);
    Check(swapped.TeamA.Side == "TR" && swapped.TeamB.Side == "CT");
    Check(swapped.TeamA.Score == 8 && swapped.TeamB.Score == 4);

    // Team2 (agora CT) ganha o round seguinte -> 8x5
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 6);
    var r13 = handler.Payloads[5];
    Check(r13.TeamA.Score == 8 && r13.TeamB.Score == 5 && r13.TeamA.Side == "TR" && r13.TeamB.Side == "CT");
    var r13T1 = r13.PlayerStats!.Single(p => p.SteamId == "76561198000000101");
    var r13T2 = r13.PlayerStats!.Single(p => p.SteamId == "76561198000000201");
    Check(r13T1.RoundsWon == 8 && r13T1.RoundsLost == 5);
    Check(r13T2.RoundsWon == 5 && r13T2.RoundsLost == 8);
});

await Run("Empate 12x12 e prolongamento preservam placar e lados", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(368, "de_inferno");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    for (var i = 0; i < 12; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    SwapSides(players);
    for (var i = 0; i < 12; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();

    await WaitUntil(() => handler.Payloads.Any(p => p.Status == "overtime"));
    var ot = handler.Payloads.Last();
    Check(ot.Status == "overtime" && ot.Round == 24 && ot.TeamA.Score == 12 && ot.TeamB.Score == 12);
    Check(ot.TeamA.Side == "TR" && ot.TeamB.Side == "CT");

    // Virada dentro do OT (round 27 -> 28: flips)
    for (var i = 0; i < 3; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist }); // T1 = 15
    SwapSides(players);
    live.OnRoundStart();
    await WaitUntil(() => handler.Payloads.Last().TeamA.Side == "CT");
    Check(handler.Payloads.Last().Status == "overtime" && handler.Payloads.Last().TeamA.Score == 15 && handler.Payloads.Last().TeamB.Score == 12);
    var otT1 = handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000101");
    var otT2 = handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000201");
    Check(otT1.RoundsWon == 15 && otT1.RoundsLost == 12);
    Check(otT2.RoundsWon == 12 && otT2.RoundsLost == 15);
});

await Run("Resultado final 13x9 envia finished, MVP e preserva envio oficial de ranking", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(369, "de_dust2");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rankApi = new FakeRankApiClient();
    var rank = new RankStatsManager(rankApi, enabled: true);
    var match = new FakeMatch { Current = new MixState { MatchId = 369, ServerId = 5, Configuration = cfg, IsStarted = true } };
    var liveRound = new FakeLive { IsLive = true, HasLiveStarted = true };
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    rank.RecordPlayerDeath(new EventPlayerDeath { Attacker = players[0], Userid = players[5], Headshot = true });
    rank.RecordRoundMvp(new EventRoundMvp { Userid = players[0] });
    for (var i = 0; i < 8; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    for (var i = 0; i < 4; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist });
    SwapSides(players);
    for (var i = 0; i < 5; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist });
    for (var i = 0; i < 5; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });

    // Ordem real do GameEventManager: QueueMatchFinished antes de FinishAndSendAsync.
    live.QueueMatchFinished();
    await rank.FinishAndSendAsync();

    await WaitUntil(() => handler.Payloads.Any(p => p.Status == "finished"));
    var fin = handler.Payloads.Last();
    Check(fin.Status == "finished" && fin.WinnerTeam == "teamA");
    Check(fin.TeamA.Score == 13 && fin.TeamB.Score == 9);
    Check(fin.Mvp != null && fin.Mvp.SteamId == "76561198000000101");
    var finT1 = fin.PlayerStats!.Single(p => p.SteamId == "76561198000000101");
    var finT2 = fin.PlayerStats!.Single(p => p.SteamId == "76561198000000201");
    Check(finT1.RoundsWon == 13 && finT1.RoundsLost == 9);
    Check(finT2.RoundsWon == 9 && finT2.RoundsLost == 13);
    Check(rankApi.Sent.Count == 1 && rankApi.Sent[0].Team1Rounds == 13 && rankApi.Sent[0].Team2Rounds == 9);
    _ = match; _ = liveRound;
});

await Run("Pausa e retoma restauram estado correto via PauseCommands", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(370, "de_mirage");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    await WaitUntil(() => handler.Payloads.Count == 1);

    var pauseCmd = new PauseCommands(new FakeCargo(6), live);
    var admin = new CCSPlayerController { SteamID = 76561198000000999 };
    pauseCmd.ProcessPauseCommand(admin, "!pause");
    await WaitUntil(() => handler.Payloads.Any(p => p.Status == "paused"));
    pauseCmd.ProcessPauseCommand(admin, "!unpause");
    await WaitUntil(() => handler.Payloads.Count >= 3 && handler.Payloads.Last().Status == "live");
});

await Run("Cancelamento nao atribui vencedor e nao sobrescreve finished", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(371, "de_nuke");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    live.QueueMatchCancelled("admin cancelou");
    await WaitUntil(() => handler.Payloads.Any(p => p.Status == "cancelled"));
    var cancelled = handler.Payloads.Last(p => p.Status == "cancelled");
    Check(cancelled.WinnerTeam == null);

    // Nova partida que termina em finished -> cancelamento tardio NAO pode sobrescrever.
    var cfg2 = MakeConfig(372, "de_nuke");
    rank.StartMatch(cfg2, team1IsCT: true);
    live.OnMatchLiveStarted(cfg2, 5, team1IsCT: true);
    live.QueueMatchFinished();
    live.QueueMatchCancelled("tardio");
    await WaitUntil(() => handler.Payloads.Any(p => p.RoomId == 372 && p.Status == "finished"));
    await Task.Delay(50);
    Check(!handler.Payloads.Any(p => p.RoomId == 372 && p.Status == "cancelled"));
});

await Run("Reconexao de jogador atualiza estado alive sem perder identidade ou placar", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(373, "de_ancient");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    await WaitUntil(() => handler.Payloads.Count >= 1);
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 2);

    players[0].Connected = PlayerConnectedState.Disconnected;
    players[0].PawnIsAlive = false;
    live.OnPlayerConnectionChanged();
    live.TriggerPeriodicSyncTick();
    await WaitUntil(() => handler.Payloads.Count >= 3);
    Check(handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000101").Alive == false);
    Check(handler.Payloads.Last().TeamA.Score == 1);

    players[0].Connected = PlayerConnectedState.Connected;
    players[0].PawnIsAlive = true;
    live.OnPlayerConnectionChanged();
    live.TriggerPeriodicSyncTick();
    await WaitUntil(() => handler.Payloads.Count >= 4);
    Check(handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000101").Alive == true);
    Check(handler.Payloads.Last().TeamA.Score == 1);
});

await Run("Reinicio do plugin retoma sequence monotonica e bloqueia regressao de finished", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(374, "de_anubis");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);

    long firstSeq;
    await using (var live1 = CreateManager(temp.Path, handler, rank, gameState))
    {
        rank.StartMatch(cfg, team1IsCT: true);
        live1.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
        await WaitUntil(() => handler.Payloads.Count >= 1);
        firstSeq = handler.Payloads[0].Sequence;
    }

    await using (var live2 = CreateManager(temp.Path, handler, rank, gameState))
    {
        live2.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
        await WaitUntil(() => handler.Payloads.Count >= 2);
        Check(handler.Payloads[1].Sequence > firstSeq, $"Expected > {firstSeq}, got {handler.Payloads[1].Sequence}");
        live2.QueueMatchFinished();
        await WaitUntil(() => handler.Payloads.Any(p => p.Status == "finished"));
    }

    await using (var live3 = CreateManager(temp.Path, handler, rank, gameState))
    {
        var countBefore = handler.Payloads.Count;
        live3.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
        await Task.Delay(50);
        Check(handler.Payloads.Count == countBefore, "Nao deve regredir finished -> live apos reinicio");
    }
});

await Run("Restauro de round reconcilia placar para baixo e envia nova sequence", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var cfg = MakeConfig(375, "de_mirage");
    var players = MakePlayers(cfg, team1IsCt: true);
    var gameState = new FakeGameState(players);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, gameState);

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    await WaitUntil(() => handler.Payloads.Count >= 1);
    for (var i = 0; i < 4; i++) rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 2);
    Check(handler.Payloads.Last().TeamA.Score == 4);

    // Jogo restaurou backup para 2x1
    gameState.Rules = new LiveGameRulesInfo(24, 6, CtScore: 2, TScore: 1, IsHalftime: false, IsPaused: false);
    live.OnRoundStart();
    await WaitUntil(() => handler.Payloads.Count >= 3);
    Check(handler.Payloads.Last().TeamA.Score == 2 && handler.Payloads.Last().TeamB.Score == 1);
    Check(handler.Payloads.Last().Sequence > handler.Payloads[1].Sequence);
    var resT1 = handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000101");
    var resT2 = handler.Payloads.Last().PlayerStats!.Single(p => p.SteamId == "76561198000000201");
    Check(resT1.RoundsWon == 2 && resT1.RoundsLost == 1);
    Check(resT2.RoundsWon == 1 && resT2.RoundsLost == 2);
});

await Run("Duas instancias simultaneas nao misturam estado nem sequencia", async () =>
{
    using var temp1 = new TempDir();
    using var temp2 = new TempDir();
    var handler = new RecordingHandler();
    var cfg1 = MakeConfig(401, "de_mirage");
    var cfg2 = MakeConfig(402, "de_inferno");
    var rank1 = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    var rank2 = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live1 = CreateManager(temp1.Path, handler, rank1, new FakeGameState(MakePlayers(cfg1, true)));
    await using var live2 = CreateManager(temp2.Path, handler, rank2, new FakeGameState(MakePlayers(cfg2, false)));

    rank1.StartMatch(cfg1, true);
    rank2.StartMatch(cfg2, false);
    live1.OnMatchLiveStarted(cfg1, serverId: 5, team1IsCT: true);
    live2.OnMatchLiveStarted(cfg2, serverId: 6, team1IsCT: false);

    await WaitUntil(() => handler.Payloads.Count >= 2);
    var p1 = handler.Payloads.Single(p => p.RoomId == 401);
    var p2 = handler.Payloads.Single(p => p.RoomId == 402);
    Check(p1.ServerId == 5 && p1.Map == "de_mirage" && p1.TeamA.Side == "CT");
    Check(p2.ServerId == 6 && p2.Map == "de_inferno" && p2.TeamA.Side == "TR");
});

await Run("API indisponivel faz retry com backoff, recupera e salva fallback para finished", async () =>
{
    using var temp = new TempDir();
    var attempts = 0;
    var handler = new RecordingHandler(req =>
    {
        var n = Interlocked.Increment(ref attempts);
        if (n <= 2) throw new HttpRequestException("offline");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":true,\"ignored\":false}}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(376, "de_mirage");
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, new FakeGameState(MakePlayers(cfg, true)), maxRetries: 3);

    rank.StartMatch(cfg, true);
    live.OnMatchLiveStarted(cfg, 5, true);
    await WaitUntil(() => attempts >= 3);
    Check(live.GetDiagnosticStatus().Contains("200:APPLIED"));

    // Agora falha total em finished -> fallback salvo em disco.
    using var temp2 = new TempDir();
    var alwaysFail = new RecordingHandler(_ => throw new HttpRequestException("down"));
    await using var liveFail = CreateManager(temp2.Path, alwaysFail, rank, new FakeGameState(MakePlayers(cfg, true)), maxRetries: 1);
    liveFail.OnMatchLiveStarted(cfg, 5, true);
    liveFail.QueueMatchFinished();
    await WaitUntil(() => Directory.Exists(Path.Combine(temp2.Path, "failed")) && Directory.GetFiles(Path.Combine(temp2.Path, "failed"), "*.json").Length == 1);
});

await Run("Timeout HTTP e retentado sem travar thread principal", async () =>
{
    using var temp = new TempDir();
    var attempts = 0;
    var handler = new RecordingHandler(_ =>
    {
        var n = Interlocked.Increment(ref attempts);
        if (n == 1) throw new TaskCanceledException("simulated timeout");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":true,\"ignored\":false}}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(377, "de_mirage");
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, new FakeGameState(MakePlayers(cfg, true)), maxRetries: 2);

    rank.StartMatch(cfg, true);
    live.OnMatchLiveStarted(cfg, 5, true);
    await WaitUntil(() => attempts >= 2);
    Check(live.GetDiagnosticStatus().Contains("200:APPLIED"));
});

await Run("Token invalido (401) nao entra em loop de retry e nao vaza token", async () =>
{
    using var temp = new TempDir();
    var secret = "SUPER_SECRET_TOKEN_XYZ";
    var attempts = 0;
    var handler = new RecordingHandler(_ =>
    {
        Interlocked.Increment(ref attempts);
        return new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"success\":false,\"message\":\"Unauthorized\"}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(378, "de_mirage");
    await using var live = CreateManager(temp.Path, handler, new RankStatsManager(new FakeRankApiClient(), true),
        new FakeGameState(MakePlayers(cfg, true)), token: secret, maxRetries: 3);

    live.OnMatchLiveStarted(cfg, 5, true);
    await WaitUntil(() => attempts >= 1);
    await Task.Delay(80);
    Check(attempts == 1, $"Nao deve repetir 401; attempts={attempts}");
    var diag = live.GetDiagnosticStatus();
    Check(!diag.Contains(secret) && diag.Contains("401:UNAUTHORIZED"));
});

await Run("Eventos duplicados/fora de ordem e fila cheia consolidam intermediarios sem perder finished", async () =>
{
    using var temp = new TempDir();
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var handler = new RecordingHandler(req =>
    {
        firstStarted.TrySetResult();
        gate.Task.Wait(TimeSpan.FromSeconds(2));
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":false,\"ignored\":true,\"reason\":\"STALE_OR_DUPLICATE\"}}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(379, "de_mirage");
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, new FakeGameState(MakePlayers(cfg, true)), queueCapacity: 2);

    rank.StartMatch(cfg, true);
    live.OnMatchLiveStarted(cfg, 5, true);
    await firstStarted.Task;

    // Enfileira 10 updates intermediarios enquanto o worker esta ocupado + finished.
    for (var i = 0; i < 10; i++)
    {
        rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
        live.QueueRoundEndUpdate();
    }
    live.QueueMatchFinished();
    gate.SetResult();

    await WaitUntil(() => handler.Payloads.Any(p => p.Status == "finished"));
    Check(handler.Payloads.Count <= 3, $"Intermediarios deveriam ser consolidados; count={handler.Payloads.Count}");
    Check(handler.Payloads.Last().Sequence > handler.Payloads.First().Sequence);
});

await Run("Modo desativado nao envia HTTP e preserva ranking oficial", async () =>
{
    using var temp = new TempDir();
    var handler = new RecordingHandler();
    var rankApi = new FakeRankApiClient();
    var rank = new RankStatsManager(rankApi, enabled: true);
    var opts = new LiveMatchConfigOptions(false, "https://api.test/sala/live-state", "tok");
    await using var live = new LiveMatchStateManager(opts, null, rank, new FakeGameState(new()), temp.Path, startPeriodicTimerAutomatically: false);

    var cfg = MakeConfig(380, "de_mirage");
    rank.StartMatch(cfg, true);
    live.OnMatchLiveStarted(cfg, 5, true);
    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    live.QueueMatchFinished();
    await rank.FinishAndSendAsync();

    Check(!live.IsEnabled && handler.Payloads.Count == 0 && rankApi.Sent.Count == 1);
    Check(live.GetDiagnosticStatus().Contains("DESATIVADO"));
});

await Run("HTTP 429 respeita Retry-After e encerra com DisposeAsync sem travar", async () =>
{
    using var temp = new TempDir();
    var attempts = 0;
    var handler = new RecordingHandler(_ =>
    {
        var n = Interlocked.Increment(ref attempts);
        if (n == 1)
        {
            var resp = new HttpResponseMessage((HttpStatusCode)429)
            {
                Content = new StringContent("{\"success\":false,\"message\":\"Too many requests\"}", Encoding.UTF8, "application/json")
            };
            resp.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(50));
            return resp;
        }
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":true,\"ignored\":false}}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(381, "de_mirage");
    await using var live = CreateManager(temp.Path, handler, new RankStatsManager(new FakeRankApiClient(), true),
        new FakeGameState(MakePlayers(cfg, true)), maxRetries: 2);
    live.OnMatchLiveStarted(cfg, 5, true);
    await WaitUntil(() => attempts >= 2);
    Check(live.GetDiagnosticStatus().Contains("200:APPLIED"));
});

await Run("Plants, defuses, roundsWon/roundsLost e serializacao camelCase sem HTTP extra", async () =>
{
    using var temp = new TempDir();
    var rawJsonBodies = new ConcurrentQueue<string>();
    var handler = new RecordingHandler(req =>
    {
        if (req.Content != null)
            rawJsonBodies.Enqueue(req.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":true,\"ignored\":false}}", Encoding.UTF8, "application/json")
        };
    });
    var cfg = MakeConfig(382, "de_mirage");
    var players = MakePlayers(cfg, team1IsCt: true);
    var rank = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    await using var live = CreateManager(temp.Path, handler, rank, new FakeGameState(players));

    rank.StartMatch(cfg, team1IsCT: true);
    live.OnMatchLiveStarted(cfg, 5, team1IsCT: true);
    await WaitUntil(() => handler.Payloads.Count >= 1);

    // Eventos de plant e defuse NAO disparam HTTP extra — apenas o fim do round envia o snapshot completo.
    rank.RecordBombPlanted(new EventBombPlanted { Userid = players[5] }); // Team2 (TR) planta
    rank.RecordBombPlanted(new EventBombPlanted { Userid = players[5] });
    rank.RecordBombDefused(new EventBombDefused { Userid = players[0] }); // Team1 (CT) defusa
    await Task.Delay(50);
    Check(handler.Payloads.Count == 1, $"Plant/defuse nao deve gerar HTTP extra; count={handler.Payloads.Count}");

    rank.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live.QueueRoundEndUpdate();
    await WaitUntil(() => handler.Payloads.Count >= 2);
    Check(handler.Payloads.Count == 2);

    var p1 = handler.Payloads[1].PlayerStats!.Single(p => p.SteamId == "76561198000000101");
    var p2 = handler.Payloads[1].PlayerStats!.Single(p => p.SteamId == "76561198000000201");
    Check(p1.Plants == 0 && p1.Defuses == 1 && p1.RoundsWon == 1 && p1.RoundsLost == 0);
    Check(p2.Plants == 2 && p2.Defuses == 0 && p2.RoundsWon == 0 && p2.RoundsLost == 1);

    // Valida serializacao exata em camelCase no JSON bruto enviado ao backend.
    var rawJson = rawJsonBodies.Last();
    Check(rawJson.Contains("\"plants\":0") && rawJson.Contains("\"defuses\":1"));
    Check(rawJson.Contains("\"plants\":2") && rawJson.Contains("\"defuses\":0"));
    Check(rawJson.Contains("\"roundsWon\":1") && rawJson.Contains("\"roundsLost\":0"));
    Check(rawJson.Contains("\"roundsWon\":0") && rawJson.Contains("\"roundsLost\":1"));
    Check(!rawJson.Contains("\"rounds_won\"") && !rawJson.Contains("\"rounds_lost\""));
    Check(!rawJson.Contains("\"Plants\"") && !rawJson.Contains("\"Defuses\""));
    Check(!rawJson.Contains("\"RoundsWon\"") && !rawJson.Contains("\"RoundsLost\""));
});

Console.WriteLine($"PASS: {passed} cenarios de LiveMatch.");
return 0;

async Task RunIsolatedE2E(string baseUrl, string token)
{
    Console.WriteLine($"[E2E] Conectando ao harness isolado: {baseUrl}");
    using var temp1 = new TempDir();
    using var temp2 = new TempDir();
    var url = $"{baseUrl.TrimEnd('/')}/sala/live-state";

    var cfg1 = MakeConfig(367, "de_mirage");
    var players1 = MakePlayers(cfg1, team1IsCt: true);
    var gameState1 = new FakeGameState(players1);
    var rankApi1 = new FakeRankApiClient();
    var rank1 = new RankStatsManager(rankApi1, enabled: true);

    var opts1 = new LiveMatchConfigOptions(true, url, token, SyncIntervalSeconds: 30, TimeoutSeconds: 5, MaxRetries: 2, Debug: true);
    var client1 = new LiveMatchApiClient(opts1, Path.Combine(temp1.Path, "failed"));
    await using var live1 = new LiveMatchStateManager(opts1, client1, rank1, gameState1, Path.Combine(temp1.Path, "seq"),
        startPeriodicTimerAutomatically: false);

    // Warmup
    var mix1 = new MixState { MatchId = 367, ServerId = 5, Configuration = cfg1 };
    live1.OnWarmupStarted(mix1, "de_mirage");
    await WaitUntil(() => live1.GetDiagnosticStatus().Contains("200:APPLIED"));

    // Live 0x0
    rank1.StartMatch(cfg1, team1IsCT: true);
    live1.OnMatchLiveStarted(cfg1, 5, team1IsCT: true);
    await Task.Delay(120);

    // 1st half -> 8x4 (inclui plants e defuses para validar no backend dotrak)
    rank1.RecordBombPlanted(new EventBombPlanted { Userid = players1[5] }); // Beta1 planta
    rank1.RecordBombPlanted(new EventBombPlanted { Userid = players1[5] });
    rank1.RecordBombDefused(new EventBombDefused { Userid = players1[0] }); // Alpha1 defusa
    for (var i = 0; i < 8; i++) rank1.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    for (var i = 0; i < 4; i++) rank1.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist });
    live1.QueueRoundEndUpdate();
    await Task.Delay(120);

    // Halftime side swap (Team1 -> TR, Team2 -> CT) preserving 8x4
    SwapSides(players1);
    live1.OnRoundStart();
    await Task.Delay(120);

    // Team2 wins round 13 -> 8x5
    rank1.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist });
    live1.QueueRoundEndUpdate();
    await Task.Delay(120);

    // Second simultaneous match on Server 6 / Room 368
    var cfg2 = MakeConfig(368, "de_inferno");
    var players2 = MakePlayers(cfg2, team1IsCt: false);
    var rank2 = new RankStatsManager(new FakeRankApiClient(), enabled: true);
    var opts2 = new LiveMatchConfigOptions(true, url, token, SyncIntervalSeconds: 30, TimeoutSeconds: 5, MaxRetries: 2, Debug: false);
    var client2 = new LiveMatchApiClient(opts2, Path.Combine(temp2.Path, "failed"));
    await using var live2 = new LiveMatchStateManager(opts2, client2, rank2, new FakeGameState(players2), Path.Combine(temp2.Path, "seq"),
        startPeriodicTimerAutomatically: false);
    rank2.StartMatch(cfg2, team1IsCT: false);
    live2.OnMatchLiveStarted(cfg2, 6, team1IsCT: false);
    rank2.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist }); // Team1 (TR) = 1
    live2.QueueRoundEndUpdate();
    await Task.Delay(150);

    // Finish Room 367 -> 13x9 (Team1 wins 5 more, Team2 wins 4 more)
    rank1.RecordBombPlanted(new EventBombPlanted { Userid = players1[0] }); // Alpha1 planta (agora TR)
    rank1.RecordBombDefused(new EventBombDefused { Userid = players1[5] }); // Beta1 defusa (agora CT)
    rank1.RecordPlayerDeath(new EventPlayerDeath { Attacker = players1[0], Userid = players1[5], Headshot = true });
    rank1.RecordRoundMvp(new EventRoundMvp { Userid = players1[0] });
    for (var i = 0; i < 5; i++) rank1.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.Terrorist }); // Team1 (TR) = 13
    for (var i = 0; i < 4; i++) rank1.RecordRoundEnd(new EventRoundEnd { Winner = (int)CsTeam.CounterTerrorist }); // Team2 (CT) = 9
    live1.QueueMatchFinished();
    await rank1.FinishAndSendAsync();
    await Task.Delay(250);

    Check(rankApi1.Sent.Count == 1 && rankApi1.Sent[0].Team1Rounds == 13 && rankApi1.Sent[0].Team2Rounds == 9);
    Console.WriteLine($"[E2E] OK live1: {live1.GetDiagnosticStatus()}");
    Console.WriteLine($"[E2E] OK live2: {live2.GetDiagnosticStatus()}");
}

async Task Run(string name, Func<Task> body)
{
    Server.Frames.Clear();
    Server.Commands.Clear();
    Server.ChatMessages.Clear();
    Utilities.Players = new();
    await body();
    passed++;
    Console.WriteLine($"PASS {name}");
}

static LiveMatchStateManager CreateManager(
    string dir,
    HttpMessageHandler handler,
    IRankStatsManager rank,
    ILiveMatchGameStateProvider gameState,
    string token = "test-token",
    int maxRetries = 3,
    int queueCapacity = 16)
{
    var opts = new LiveMatchConfigOptions(
        Enabled: true,
        ApiUrl: "https://api.test/sala/live-state",
        ApiToken: token,
        SyncIntervalSeconds: 30,
        TimeoutSeconds: 5,
        MaxRetries: maxRetries,
        Debug: false);
    var client = new LiveMatchApiClient(opts, Path.Combine(dir, "failed"), handler);
    return new LiveMatchStateManager(
        opts, client, rank, gameState, Path.Combine(dir, "seq"),
        queueCapacity: queueCapacity,
        retryDelayProvider: _ => TimeSpan.FromMilliseconds(10),
        startPeriodicTimerAutomatically: false);
}

static MatchApiResponse MakeConfig(long matchId, string map) => new()
{
    MatchId = matchId,
    NumMaps = 1,
    MapList = new List<string> { map },
    Team1 = new TeamData
    {
        Name = "Team Alpha",
        Players = new Dictionary<string, string>
        {
            ["76561198000000101"] = "Alpha1",
            ["76561198000000102"] = "Alpha2",
            ["76561198000000103"] = "Alpha3",
            ["76561198000000104"] = "Alpha4",
            ["76561198000000105"] = "Alpha5"
        }
    },
    Team2 = new TeamData
    {
        Name = "Team Beta",
        Players = new Dictionary<string, string>
        {
            ["76561198000000201"] = "Beta1",
            ["76561198000000202"] = "Beta2",
            ["76561198000000203"] = "Beta3",
            ["76561198000000204"] = "Beta4",
            ["76561198000000205"] = "Beta5"
        }
    }
};

static List<CCSPlayerController> MakePlayers(MatchApiResponse cfg, bool team1IsCt)
{
    var list = new List<CCSPlayerController>();
    foreach (var p in cfg.Team1.Players)
        list.Add(new CCSPlayerController { SteamID = ulong.Parse(p.Key), PlayerName = p.Value, Team = team1IsCt ? CsTeam.CounterTerrorist : CsTeam.Terrorist });
    foreach (var p in cfg.Team2.Players)
        list.Add(new CCSPlayerController { SteamID = ulong.Parse(p.Key), PlayerName = p.Value, Team = team1IsCt ? CsTeam.Terrorist : CsTeam.CounterTerrorist });
    return list;
}

static void SwapSides(List<CCSPlayerController> players)
{
    foreach (var p in players)
        p.Team = p.Team == CsTeam.CounterTerrorist ? CsTeam.Terrorist : CsTeam.CounterTerrorist;
}

static async Task WaitUntil(Func<bool> predicate, int timeoutMs = 4000)
{
    var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (DateTime.UtcNow < deadline)
    {
        if (predicate()) return;
        await Task.Delay(15);
    }
    throw new TimeoutException("Condicao nao foi satisfeita dentro do tempo limite.");
}

static void Check(bool condition, string? message = null)
{
    if (!condition)
        throw new InvalidOperationException(message ?? "Assertion failed.");
}

sealed class FakeGameState(List<CCSPlayerController> players) : ILiveMatchGameStateProvider
{
    public LiveGameRulesInfo Rules { get; set; } = new(24, 6, null, null, false, false);
    public IReadOnlyList<LivePlayerRuntimeInfo> CapturePlayers() =>
        players.Select(p => new LivePlayerRuntimeInfo(p.SteamID.ToString(), p.PlayerName, p.Team, p.PawnIsAlive, p.Connected == PlayerConnectedState.Connected)).ToList();
    public LiveGameRulesInfo CaptureGameRules(MatchApiResponse? config) => Rules;
    public void RunOnMainThread(Action action) => action();
    public IDisposable? ScheduleRepeating(float intervalSeconds, Action callback) => null;
}

sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage>? responder = null) : HttpMessageHandler
{
    private readonly ConcurrentQueue<LiveMatchStatePayload> _payloads = new();
    public List<LiveMatchStatePayload> Payloads => _payloads.ToList();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content != null)
        {
            var json = await request.Content.ReadAsStringAsync(cancellationToken);
            var parsed = JsonSerializer.Deserialize<LiveMatchStatePayload>(json);
            if (parsed != null) _payloads.Enqueue(parsed);
        }

        if (responder != null)
            return responder(request);

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true,\"data\":{\"applied\":true,\"ignored\":false}}", Encoding.UTF8, "application/json")
        };
    }
}

sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "brics-livematch-tests", Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch { }
    }
}
