using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Brics.Managers;
using Brics.Commands;
using Brics.Models;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

var passed = 0;
foreach (var winner in new[] { CsTeam.CounterTerrorist, CsTeam.Terrorist })
foreach (var choice in new[] { "!ct", "!tr" })
await Run($"Faca {winner} escolhe {choice} uma vez", () =>
{
    var plugin = new BasePlugin();
    var knife = new KnifeRoundManager(plugin);
    var live = new FakeLive();
    var music = new FakeMusic();
    knife.SetLiveManager(live);
    var events = new GameEventManager(plugin, null, knife, live, null, mvpMusicModule: music);
    var config = State(50).Configuration!;
    var ct = new CCSPlayerController();
    var tr = new CCSPlayerController { SteamID = ct.SteamID + 1 };
    config.Team1.Players.Add(ct.SteamID.ToString(), "CT");
    config.Team2.Players.Add(tr.SteamID.ToString(), "TR");
    knife.StartKnifeRound(config);
    Server.Commands.Clear();
    events.OnRoundMvp(new EventRoundMvp());
    events.OnRoundEnd(new EventRoundEnd { Winner = (int)winner });
    events.OnRoundEnd(new EventRoundEnd { Winner = (int)winner });
    Check(Server.Commands.Count == 0 && music.Calls == 0);
    Server.DrainFrames();
    Check(Server.Commands.SequenceEqual(new[] { "mp_pause_match" }));
    var side = new SideChoiceCommands(knife);
    var ctWon = winner == CsTeam.CounterTerrorist;
    side.ProcessSideChoiceCommand(ctWon ? tr : ct, choice);
    Check(knife.IsWaitingForSideChoice && Server.Commands.Count == 1);
    side.ProcessSideChoiceCommand(ctWon ? ct : tr, choice);
    side.ProcessSideChoiceCommand(ctWon ? ct : tr, choice);
    foreach (var timer in plugin.Timers.ToArray()) timer();
    Check(Server.Commands.SequenceEqual(new[] { "mp_pause_match", "mp_unpause_match" }));
    Check(live.Starts.Single() == (ctWon == (choice == "!ct")));
    events.OnRoundMvp(new EventRoundMvp());
    Check(music.Calls == 1);
    return Task.CompletedTask;
});

await Run("Cancelamento da faca invalida pausa e timers antigos", () =>
{
    var plugin = new BasePlugin();
    var knife = new KnifeRoundManager(plugin);
    knife.StartKnifeRound(State(51).Configuration!);
    knife.OnRoundEnd(CsTeam.Terrorist);
    knife.CancelKnifeRound();
    Server.Commands.Clear();
    Server.DrainFrames();
    foreach (var timer in plugin.Timers.ToArray()) timer();
    Check(Server.Commands.Count == 0 && !knife.IsWaitingForSideChoice);
    return Task.CompletedTask;
});

await Run("Selecao do servidor persiste na pasta de dados apos reinicio", async () =>
{
    using var folder = new Folder();
    var gameDirectory = folder.Path;
    var store = new ServerSelectionStore(gameDirectory, 27016);
    var expectedPath = System.IO.Path.Combine(gameDirectory, "csgo", "addons", "counterstrikesharp", "data", "Brics", "server-selection-27016.json");
    Check(store.Save(2, out var error), error ?? "Falha ao salvar selecao");
    Check(store.FilePath == expectedPath && File.Exists(expectedPath));
    Check(new ServerSelectionStore(gameDirectory, 27016).Load() == 2);
    Check(new ServerSelectionStore(System.IO.Path.Combine(gameDirectory, "csgo"), 27016).Load() == 2);
    Check(new ServerSelectionStore(gameDirectory, 27017).Load() == null);
    await Task.CompletedTask;
});

await Run("Selecao antiga e migrada de game/addons", async () =>
{
    using var folder = new Folder();
    var gameDirectory = folder.Path;
    var oldPath = System.IO.Path.Combine(gameDirectory, "addons", "counterstrikesharp", "data", "Brics", "server-selection-27016.json");
    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(oldPath)!);
    File.WriteAllText(oldPath, "{\"server_id\":3}");
    var store = new ServerSelectionStore(gameDirectory, 27016);
    Check(store.Load() == 3);
    Check(File.Exists(store.FilePath) && new ServerSelectionStore(gameDirectory, 27016).Load() == 3);
    await Task.CompletedTask;
});

await Run("Alternar 2.4.5 e 2.4.6 preserva a selecao mais recente na mesma porta", () =>
{
    using var folder = new Folder();
    var store = new ServerSelectionStore(folder.Path, 27016);
    Check(store.Save(2, out _));
    var canonical = store.FilePath;
    var old = Path.Combine(folder.Path, "addons", "counterstrikesharp", "data", "Brics", "server-selection-27016.json");
    Directory.CreateDirectory(Path.GetDirectoryName(old)!);
    File.SetLastWriteTimeUtc(canonical, DateTime.UtcNow.AddHours(-2));
    File.WriteAllText(old, "{\"server_id\":3}");
    File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-1));
    Check(store.Load() == 3 && store.FilePath == old);
    Check(store.Save(4, out _) && store.FilePath == canonical);
    Check(new ServerSelectionStore(folder.Path, 27016).Load() == 4);
    Check(new ServerSelectionStore(folder.Path, 27017).Load() == null);
    return Task.CompletedTask;
});

await Run("Selecao antiga e migrada do caminho csgo duplicado", async () =>
{
    using var folder = new Folder();
    var gameDirectory = System.IO.Path.Combine(folder.Path, "csgo");
    var oldPath = System.IO.Path.Combine(gameDirectory, "csgo", "addons", "counterstrikesharp", "data", "Brics", "server-selection-27016.json");
    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(oldPath)!);
    File.WriteAllText(oldPath, "{\"server_id\":3}");
    var store = new ServerSelectionStore(gameDirectory, 27016);
    Check(store.Load() == 3);
    Check(File.Exists(store.FilePath) && new ServerSelectionStore(gameDirectory, 27016).Load() == 3);
    Check(store.Save(4, out _));
    Check(new ServerSelectionStore(gameDirectory, 27016).Load() == 4);
    Check(new ServerSelectionStore(gameDirectory, 27017).Load() == null);
    await Task.CompletedTask;
});

await Run("Autorizacao de !addserver permite apenas cargos 3 e 6", () =>
{
    using var folder = new Folder();
    var store = new ServerSelectionStore(folder.Path, 27016);
    var match = new FakeMatch();

    var cargo3Player = new CCSPlayerController();
    var cmd3 = new ServerSelectionCommands(match, new FakeCargo(3), store);
    Check(cmd3.Process(cargo3Player, "!addserver 2") == HookResult.Handled);
    Check(match.SelectedServerId == 2 && store.Load() == 2);

    var cargo6Player = new CCSPlayerController();
    var cmd6 = new ServerSelectionCommands(match, new FakeCargo(6), store);
    Check(cmd6.Process(cargo6Player, "!addserver 4") == HookResult.Handled);
    Check(match.SelectedServerId == 4 && store.Load() == 4);

    foreach (var deniedRank in new int?[] { null, 1, 2, 4, 5 })
    {
        var deniedPlayer = new CCSPlayerController();
        var cmdDenied = new ServerSelectionCommands(match, new FakeCargo(deniedRank), store);
        Check(cmdDenied.Process(deniedPlayer, "!addserver 9") == HookResult.Handled);
        Check(match.SelectedServerId == 4 && store.Load() == 4);
        Check(deniedPlayer.Messages.Any(m => m.Contains("cargo 3 ou 6", StringComparison.OrdinalIgnoreCase)),
            $"Cargo {deniedRank} deveria receber mensagem de bloqueio");
    }

    return Task.CompletedTask;
});

await Run("IDs seguros, numeros JSON e snapshot imutavel", async () =>
{
    Check(!RoomClosePayload.IsValidId(0) && !RoomClosePayload.IsValidId(-1));
    Check(RoomClosePayload.IsValidId(9007199254740991) && !RoomClosePayload.IsValidId(9007199254740992));
    var mix = State(9007199254740991);
    var captured = RoomClosePayload.Capture(mix)!;
    mix.Configuration!.MatchId = 88;
    Check(captured.MatchId == 9007199254740991 && captured.ServerId == 2);
    var json = JsonSerializer.Serialize(captured);
    Check(json == "{\"matchid\":9007199254740991,\"servidor_id\":2}");
    Check(RoomClosePayload.Capture(mix) == null);
    var series = State(1); series.Configuration!.NumMaps = 3;
    Check(RoomClosePayload.Capture(series) == null);
    var multipleMaps = State(1); multipleMaps.Configuration!.MapList.Add("de_nuke");
    Check(RoomClosePayload.Capture(multipleMaps) == null);
    await Task.CompletedTask;
});

await Run("Confirmacao estrita e alreadyClosed", async () =>
{
    var expected = new RoomClosePayload(2323, 2);
    Check(RoomCloseManager.IsConfirmed(Success(expected, true), expected));
    foreach (var body in new[] { "{}", "null", "[]", "not json", Success(new(2324, 2)),
        Success(new(2323, 3)), Success(expected).Replace("true", "false"),
        Success(expected).Replace("2323", "\"2323\""),
        "{\"success\":true,\"data\":[]}" })
        Check(!RoomCloseManager.IsConfirmed(body, expected), body);
    await Task.CompletedTask;
});

await Run("POST correto e deduplicacao apos reinicio", async () =>
{
    using var folder = new Folder();
    var payload = new RoomClosePayload(2323, 2);
    var handler = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using (var manager = New(folder, handler))
    {
        await Task.WhenAll(Enumerable.Range(0, 15).Select(_ => manager.EnqueueAsync(payload)));
        await Wait(() => Read(folder, payload)?.Status == "delivered");
        Check(handler.Calls.Count == 1);
        var request = handler.Calls.Single();
        Check(request.Uri == "https://backend.test/sala/encerrar");
        Check(request.Method == "POST" && request.Auth == "Bearer test-only-secret");
        Check(request.ContentType == "application/json; charset=utf-8" && request.Accept == "application/json");
        Check(!File.ReadAllText(folder.Entry(payload)).Contains("test-only-secret"));
    }
    var restarted = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var again = New(folder, restarted);
    await again.EnqueueAsync(payload);
    await Task.Delay(1200);
    Check(restarted.Calls.Count == 0);
});

await Run("Timeout depois do commit reenvia A mesmo com B carregada", async () =>
{
    using var folder = new Folder();
    var a = new RoomClosePayload(10, 2);
    var b = new RoomClosePayload(11, 2);
    var callsA = 0;
    var handler = new FakeHttp((_, p, _) =>
    {
        if (p == a && Interlocked.Increment(ref callsA) == 1)
            throw new TaskCanceledException("simulated timeout after commit");
        return Task.FromResult(Response(200, Success(p, true)));
    });
    await using var manager = New(folder, handler);
    await manager.EnqueueAsync(a);
    await Wait(() => Read(folder, a)?.LastCode == "TIMEOUT");
    await manager.EnqueueAsync(b);
    await Wait(() => Read(folder, a)?.Status == "delivered" && Read(folder, b)?.Status == "delivered");
    Check(handler.Calls.Count(c => c.Payload == a) == 2 && handler.Calls.Count(c => c.Payload == b) == 1);
});

foreach (var status in new[] { 401, 404, 409, 422, 403 })
await Run($"HTTP {status} suspende e exige retomada explicita apos reinicio", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(100 + status, 2);
    var handler = new FakeHttp((_, _, _) => Task.FromResult(Response(status, "{\"success\":false,\"code\":\"ROOM_NOT_READY\"}")));
    await using (var manager = New(folder, handler))
    {
        await manager.EnqueueAsync(p);
        await Wait(() => Read(folder, p)?.Status == "suspended");
        await manager.EnqueueAsync(p);
        Check(handler.Calls.Count == 1);
    }
    var retryHandler = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var restarted = New(folder, retryHandler);
    await restarted.EnqueueAsync(p);
    await Task.Delay(1100);
    Check(retryHandler.Calls.Count == 0);
    Check(await restarted.ResumeAsync(p));
    await Wait(() => Read(folder, p)?.Status == "delivered");
});

foreach (var failure in new[] { "500", "network", "wrong_ids" })
await Run($"{failure}: pendencia conserva tentativa e espera apos reinicio", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(400, 2);
    var handler = new FakeHttp((_, _, _) => failure switch
    {
        "network" => throw new HttpRequestException("simulated network failure"),
        "500" => Task.FromResult(Response(500, "{\"code\":\"ROOM_CLOSE_FAILED\"}")),
        _ => Task.FromResult(Response(200, Success(new(401, 2))))
    });
    DateTimeOffset next;
    await using (var manager = New(folder, handler))
    {
        await manager.EnqueueAsync(p);
        await Wait(() => Read(folder, p)?.LastCode != null);
        var entry = Read(folder, p)!;
        Check(entry.Status == "pending" && entry.Attempts == 1);
        next = entry.NextAttemptAt;
    }
    var retryHandler = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var restarted = New(folder, retryHandler);
    await Wait(() => Read(folder, p)?.Status == "delivered");
    Check(retryHandler.Calls.Single().At >= next && Read(folder, p)!.Attempts == 2);
});

foreach (var asDate in new[] { false, true })
await Run($"429 respeita Retry-After {(asDate ? "data" : "segundos")}", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(500, 2);
    var handler = new FakeHttp((attempt, p, _) =>
    {
        var response = Response(attempt == 1 ? 429 : 200, Success(p));
        if (attempt == 1)
            response.Headers.RetryAfter = asDate
                ? new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddSeconds(3))
                : new RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
        return Task.FromResult(response);
    });
    await using var manager = New(folder, handler);
    await manager.EnqueueAsync(p);
    await Wait(() => Read(folder, p)?.LastHttpStatus == 429);
    var next = Read(folder, p)!.NextAttemptAt;
    await Wait(() => Read(folder, p)?.Status == "delivered");
    Check(handler.Calls.Last().At >= next);
});

await Run("429 preserva pausa do emissor inteiro apos reinicio", async () =>
{
    using var folder = new Folder();
    var a = new RoomClosePayload(550, 2);
    var b = new RoomClosePayload(551, 2);
    var limited = new FakeHttp((_, _, _) =>
    {
        var response = Response(429, "{}");
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
        return Task.FromResult(response);
    });
    DateTimeOffset next;
    await using (var manager = New(folder, limited))
    {
        await manager.EnqueueAsync(a);
        await Wait(() => Read(folder, a)?.LastHttpStatus == 429);
        next = Read(folder, a)!.NextAttemptAt;
        await manager.EnqueueAsync(b);
    }
    var success = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var restarted = New(folder, success);
    await Wait(() => Read(folder, a)?.Status == "delivered" && Read(folder, b)?.Status == "delivered");
    Check(success.Calls.All(c => c.At >= next));
});

await Run("Sem token/HTTPS preserva fila sem transmitir", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(600, 2);
    var handler = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using (var manager = new RoomCloseManager("https://backend.test", "", folder.Path, handler))
    {
        await manager.EnqueueAsync(p);
        await Task.Delay(1100);
        Check(handler.Calls.Count == 0 && Read(folder, p)?.Status == "pending");
        Check(Read(folder, p)?.LastCode == "ROOM_CLOSE_TOKEN_MISSING_OR_INVALID");
        Check(manager.ConfigurationError == "ROOM_CLOSE_TOKEN_MISSING_OR_INVALID");
    }
    var insecure = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using (var manager = new RoomCloseManager("http://backend.test", "test-only-secret", folder.Path, insecure))
    {
        await manager.EnqueueAsync(p);
        await Task.Delay(1100);
        Check(insecure.Calls.Count == 0);
        Check(Read(folder, p)?.LastCode == "HTTPS_BACKEND_REQUIRED");
    }
    var correct = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var configured = New(folder, correct);
    await Wait(() => Read(folder, p)?.Status == "delivered");
});

await Run("Unload cancela HTTP em andamento e preserva entrega", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(700, 2);
    var handler = new FakeHttp(async (_, _, ct) =>
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    });
    var manager = New(folder, handler);
    await manager.EnqueueAsync(p);
    await Wait(() => handler.Calls.Count == 1);
    await manager.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
    Check(Read(folder, p)?.Status == "pending");
    var success = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var restarted = New(folder, success);
    await Wait(() => Read(folder, p)?.Status == "delivered");
});

await Run("Evento final: guards, snapshot de ranks e reset independente do HTTP", async () =>
{
    using var folder = new Folder();
    var handler = new FakeHttp(async (_, _, ct) =>
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    });
    await using var sender = New(folder, handler);
    var match = new FakeMatch { Current = State(800) };
    var live = new FakeLive();
    var ranks = new FakeRanks();
    var plugin = new BasePlugin();
    var events = new GameEventManager(plugin, match, null, null, null, ranks, sender);
    events.OnMatchEnd(); // no live manager / warmup
    events = new GameEventManager(plugin, match, null, live, null, ranks, sender);
    events.OnMatchEnd(); // warmup / knife
    live.IsLive = true;
    events.OnMatchEnd(); // live preparation still not finished
    live.HasLiveStarted = true;
    match.Current!.Configuration!.NumMaps = 3;
    events.OnMatchEnd(); // intermediate series map must not close
    Check(!Directory.EnumerateFiles(folder.Path, "*.json").Any());
    match.Current.Configuration.NumMaps = 1;
    events.OnRoundEnd(new EventRoundEnd());
    events.OnRoundStart(); // round/halftime never close
    Check(!Directory.EnumerateFiles(folder.Path, "*.json").Any());
    events.OnMatchEnd();
    events.OnMatchEnd(); // duplicate final event
    Check(ranks.Finished == 1);
    await Wait(() => Read(folder, new(800, 2)) != null && !Server.Frames.IsEmpty);
    Server.DrainFrames();
    Check(!live.IsLive && plugin.Timers.Count == 1);
    // A delayed reset must not clear a newly loaded match B.
    match.Current = State(801);
    plugin.Timers.Single()();
    Check(match.Current.MatchId == 801 && MatchResetManager.Calls == 0);
    events.Stop();
});

await Run("Falha de persistencia preserva estado ate conseguir gravar", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(900, 2);
    // An existing directory at the temporary file path simulates an unwritable outbox.
    Directory.CreateDirectory(folder.Entry(p) + ".tmp");
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    var match = new FakeMatch { Current = State(p.MatchId) };
    var live = new FakeLive { IsLive = true, HasLiveStarted = true };
    var plugin = new BasePlugin();
    var events = new GameEventManager(plugin, match, null, live, null, null, sender);
    events.OnMatchEnd();
    await Task.Delay(250);
    Server.DrainFrames();
    Check(live.IsLive && match.Current != null && plugin.Timers.Count == 0 && http.Calls.Count == 0);
    Directory.Delete(folder.Entry(p) + ".tmp");
    await Wait(() => Read(folder, p) != null && !Server.Frames.IsEmpty);
    Server.DrainFrames();
    Check(!live.IsLive && plugin.Timers.Count == 1);
    plugin.Timers.Single()();
    Check(MatchResetManager.Calls == 1);
    events.Stop();
});

await Run("Fila corrompida nao e sobrescrita nem transmitida", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(950, 2);
    File.WriteAllText(folder.Entry(p), "invalid json");
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    try { await sender.EnqueueAsync(p); throw new Exception("Expected failure"); }
    catch (JsonException) { }
    Check(File.ReadAllText(folder.Entry(p)) == "invalid json" && http.Calls.Count == 0);
});

await Run("!fecharsala exige cargo 6 e nega sem gerenciador de cargos", async () =>
{
    using var folder = new Folder();
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    var match = new FakeMatch { Current = State(1000) };
    foreach (var rank in new int?[] { null, 1, 3, 4 })
    {
        var player = new CCSPlayerController();
        var command = new FecharSalaCommands(match, new FakeCargo(rank), sender);
        Check(command.Process(player, "!fecharsala") == HookResult.Handled);
        Check(player.Messages.Single().Contains("Somente o maior cargo"));
    }
    var withoutCargo = new CCSPlayerController();
    new FecharSalaCommands(match, null, sender).Process(withoutCargo, "!fecharsala");
    Check(withoutCargo.Messages.Single().Contains("Somente o maior cargo"));
    await Task.Delay(100);
    Check(http.Calls.IsEmpty && !Directory.EnumerateFiles(folder.Path, "*.json").Any());
});

await Run("!fecharsala requer sala carregada e identidade valida", async () =>
{
    using var folder = new Folder();
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    var match = new FakeMatch();
    var command = new FecharSalaCommands(match, new FakeCargo(6), sender);
    foreach (var state in new MixState?[] { null, State(0), new() { MatchId = 1001, ServerId = 2 } })
    {
        match.Current = state;
        var player = new CCSPlayerController();
        command.Process(player, "!fecharsala");
        Check(player.Messages.Single().Contains("Nenhuma sala valida"));
    }
    var unrelated = new CCSPlayerController();
    Check(command.Process(unrelated, "!outro") == HookResult.Continue && unrelated.Messages.Count == 0);
    await Task.Delay(100);
    Check(http.Calls.IsEmpty && !Directory.EnumerateFiles(folder.Path, "*.json").Any());
});

foreach (var started in new[] { false, true })
await Run($"!fecharsala {(started ? "durante partida" : "antes do inicio")}: IDs originais, sem reset, sem duplicar no fim", async () =>
{
    using var folder = new Folder();
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    var original = State(1100);
    original.IsStarted = started;
    var match = new FakeMatch { Current = original };
    var command = new FecharSalaCommands(match, new FakeCargo(6), sender);
    var admin = new CCSPlayerController();
    var previousResets = MatchResetManager.Calls;
    Check(command.Process(admin, "!FECHARSALA") == HookResult.Handled);
    command.Process(admin, "!fecharsala");
    Check(ReferenceEquals(match.Current, original) && original.IsStarted == started);
    var newMatch = State(1101);
    match.Current = newMatch; // before the asynchronous enqueue runs
    var p = new RoomClosePayload(1100, 2);
    await Wait(() => Read(folder, p)?.Status == "delivered");
    await Wait(() => { Server.DrainFrames(); return admin.Messages.Count == 4; });
    Check(admin.Messages.Count(m => m.Contains("Solicitacao registrada")) == 2);
    Check(http.Calls.Single().Payload == p);
    Check(ReferenceEquals(match.Current, newMatch) && MatchResetManager.Calls == previousResets);
    original.IsStarted = true;
    await sender.EnqueueAsync(RoomClosePayload.Capture(original)!); // normal final notification
    Check(Read(folder, p)?.Status == "delivered" && http.Calls.Count == 1);
});

await Run("Pendencia antiga sem token: !fecharsala explica bloqueio e retoma com token configurado", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(195, 2);
    File.WriteAllText(folder.Entry(p), JsonSerializer.Serialize(new RoomCloseDelivery
    {
        Payload = p, NextAttemptAt = DateTimeOffset.Parse("2026-09-06T01:14:10.0984125+00:00")
    }));
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using (var sender = new RoomCloseManager("https://backend.test", "", folder.Path, http))
    {
        var match = new FakeMatch { Current = State(195) };
        var command = new FecharSalaCommands(match, new FakeCargo(6), sender);
        var admin = new CCSPlayerController();
        command.Process(admin, "!fecharsala");
        Check(admin.Messages.Single().Contains("Envio bloqueado: preencha RoomCloseApiToken"));
        await Wait(() => { Server.DrainFrames(); return admin.Messages.Count == 2; });
        Check(admin.Messages.Last().Contains("preservada na fila, sem envio"));
        var entry = Read(folder, p)!;
        Check(entry.Status == "pending" && entry.Attempts == 0 && entry.LastHttpStatus == null);
        Check(entry.LastCode == "ROOM_CLOSE_TOKEN_MISSING_OR_INVALID" && entry.Payload == p);
        Check(http.Calls.IsEmpty);
    }
    var correct = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var configured = New(folder, correct);
    await Wait(() => Read(folder, p)?.Status == "delivered");
    Check(correct.Calls.Single().Payload == p);
});

await Run("Diagnostico mostra configuracao carregada e agenda sem expor token", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(195, 2);
    File.WriteAllText(folder.Entry(p), JsonSerializer.Serialize(new RoomCloseDelivery
    {
        Payload = p, NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(5)
    }));
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    await sender.EnqueueAsync(p);
    var status = await sender.GetStatusAsync(p);
    Check(status.Contains("config=OK") && status.Contains("token=CONFIGURADO"));
    Check(status.Contains("endpoint=https://backend.test/sala/encerrar"));
    Check(status.Contains("matchid=195 servidor_id=2") && status.Contains("tentativa=0"));
    Check(status.Contains("proxima_UTC=") && status.Contains("build="));
    Check(!status.Contains("test-only-secret") && http.Calls.IsEmpty);
});

await Run("Diagnostico de fila corrompida responde sem depender do emissor", async () =>
{
    using var folder = new Folder();
    var p = new RoomClosePayload(196, 2);
    File.WriteAllText(folder.Entry(p), "invalid json");
    var http = new FakeHttp((_, p, _) => Task.FromResult(Response(200, Success(p))));
    await using var sender = New(folder, http);
    try { await sender.EnqueueAsync(p); throw new Exception("Expected failure"); }
    catch (JsonException) { }
    var status = await sender.GetStatusAsync(p).WaitAsync(TimeSpan.FromSeconds(2));
    Check(status.Contains("fila=Faulted") && status.Contains("erro_leitura=JsonException"));
    Check(!status.Contains("test-only-secret") && http.Calls.IsEmpty);
});

Console.WriteLine($"PASS: {passed} cenarios de encerramento.");
return;

async Task Run(string name, Func<Task> test)
{
    await test();
    passed++;
    Console.WriteLine($"PASS {name}");
}
static void Check(bool value, string message = "assertion failed")
{
    if (!value) throw new Exception(message);
}
static async Task Wait(Func<bool> condition)
{
    var deadline = DateTimeOffset.UtcNow.AddSeconds(12);
    while (!condition())
    {
        if (DateTimeOffset.UtcNow >= deadline) throw new TimeoutException("Test condition not met");
        await Task.Delay(25);
    }
}
static RoomCloseManager New(Folder f, FakeHttp h) => new("https://backend.test/api/ignored", "test-only-secret", f.Path, h);
static MixState State(long id) => new()
{
    MatchId = id, ServerId = 2, IsStarted = true,
    Configuration = new() { MatchId = id, NumMaps = 1, MapList = new() { "de_mirage" } }
};
static string Success(RoomClosePayload p, bool alreadyClosed = false) => JsonSerializer.Serialize(new
{
    success = true, data = new { matchid = p.MatchId, servidor_id = p.ServerId, roomClosed = true, alreadyClosed }
});
static HttpResponseMessage Response(int status, string body) => new((HttpStatusCode)status) { Content = new StringContent(body) };
static RoomCloseDelivery? Read(Folder f, RoomClosePayload p)
{
    try { return JsonSerializer.Deserialize<RoomCloseDelivery>(File.ReadAllText(f.Entry(p))); }
    catch (IOException) { return null; }
}

sealed class Folder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "brics-roomclose-tests", Guid.NewGuid().ToString("N"));
    public Folder() => Directory.CreateDirectory(Path);
    public string Entry(RoomClosePayload p) => System.IO.Path.Combine(Path, $"{p.ServerId}_{p.MatchId}.json");
    public void Dispose() => Directory.Delete(Path, recursive: true);
}
sealed record RequestSnapshot(RoomClosePayload Payload, string Uri, string Method, string? Auth,
    string? ContentType, string Accept, DateTimeOffset At);
sealed class FakeHttp(Func<int, RoomClosePayload, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public ConcurrentQueue<RequestSnapshot> Calls { get; } = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        var payload = JsonSerializer.Deserialize<RoomClosePayload>(body)!;
        Calls.Enqueue(new(payload, request.RequestUri!.ToString(), request.Method.Method,
            request.Headers.Authorization?.ToString(), request.Content.Headers.ContentType?.ToString(),
            request.Headers.Accept.ToString(), DateTimeOffset.UtcNow));
        return await respond(Calls.Count, payload, cancellationToken);
    }
}
