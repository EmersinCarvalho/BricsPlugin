# 04 — Testes e Validação

## Suíte unitária (`tests/LiveMatch.Tests`)

Executada com:

```powershell
dotnet run --project tests/LiveMatch.Tests/LiveMatch.Tests.csproj
```

Cenários cobertos:

- `GetCurrentSnapshot()` imutável sem resetar ou afetar o `RankStatsManager` nem o envio final do ranking.
- Início `0 x 0` (`status = "live"`, `round = 1`, lados CT/TR).
- Vitórias de `Team1` (`1 x 0`) e `Team2` (`1 x 1`).
- Intervalo `8 x 4` (`halftime`), troca de lados (`Team1 TR`, `Team2 CT`) sem inverter o placar e vitória seguinte da `Team2` (`8 x 5`).
- Empate `12 x 12`, transição para `overtime` e troca de lados no prolongamento preservando o placar.
- Resultado final `13 x 9` (`finished`, `winnerTeam = "teamA"`, MVP e preservação do envio oficial para ranking).
- Pausa (`paused`) e retoma restaurando a fase correta via `PauseCommands`.
- Cancelamento (`cancelled`, `winnerTeam = null`) e bloqueio de regressão sobre `finished`.
- Reconexão de jogadores atualizando `alive` sem perder identidade ou placar.
- Reinício do plugin retomando `sequence` monotónica a partir de `live_state_seq/` e impedindo regressão `finished` → `live`.
- Restauro de round reconciliando placar para baixo e emitindo nova `sequence`.
- Duas instâncias simultâneas isoladas (servidores/salas distintos).
- API indisponível (retries com backoff, recuperação e gravação de fallback em disco para `finished`).
- Timeout HTTP retentado sem bloquear a thread principal.
- Token inválido (`401`) sem loop de retry e sem vazar credencial nos logs/diagnóstico.
- Eventos duplicados/ignorados (`STALE_OR_DUPLICATE`) e fila cheia consolidando estados intermediários sem descartar `finished`.
- HTTP `429` respeitando `Retry-After`.
- Encerramento controlado (`DisposeAsync`).
- Modo desativado (`LiveMatchEnabled = false`) sem tráfego HTTP e preservando ranking oficial.

## Suíte de regressão existente (`tests/RoomClose.Tests`)

Executada com:

```powershell
dotnet run --project tests/RoomClose.Tests/RoomClose.Tests.csproj
```

Valida compatibilidade completa com transição do round de faca, persistência de `!addserver`, autorização de `!addserver` (cargos 3 e 6) e fila durável de encerramento de sala.

## Teste de integração isolado com o backend e frontend do site

Um harness temporário em Node/tsx utiliza os módulos reais do `dotrak` (`requireBricsLiveStateToken`, `parseLiveMatchStateInput`, `createBricsLiveStateService`, Socket.IO `match:score_updated` e helpers reais do frontend `mergeMatchScoreUpdate` / `resolveTeamInfo` / `resolveScorePresentation`) em memória, **sem** tocar na base de dados de produção (`mixcspt_dotrak`), enquanto o `LiveMatchStateManager` + `LiveMatchApiClient` reais em C# enviam os pedidos HTTP via `--e2e-url`.

## Resultados observados nesta execução

- `tests/LiveMatch.Tests`: **PASS — 16/16 cenários** (incluiu a correção do bug em `RankStatsManager.RecordRoundEnd`, onde `RoundsPlayed` era incrementado antes de `Team1IsCurrently(winner)` e afetava o fallback MR12 no round 12).
- `tests/RoomClose.Tests`: **PASS — 37/37 cenários** (round de faca, `!addserver`, autorização cargos 3/6 e outbox durável).
- **Integração isolada (`--e2e-url` contra harness Node/tsx com módulos reais do `dotrak`):** **PASS** (`E2E_EXIT=0`, 8 eventos Socket.IO emitidos e processados pela lógica real do frontend `mergeMatchScoreUpdate` / `resolveTeamInfo` / `resolveScorePresentation`):
  - Sala `367` (`de_mirage`, servidor `5`): `warmup (0x0)` → `live r=1 (0 CT x 0 TR)` → `halftime r=12 (8 CT x 4 TR)` → `live r=13 (8 TR x 4 CT)` → `live r=13 (8 TR x 5 CT)` → `finished r=22 (13 TR x 9 CT, winnerTeam=teamA, mvp=Alpha1, 10 jogadores)`.
  - Sala `368` (`de_inferno`, servidor `6`): partida simultânea totalmente isolada (`live r=1`, `0 TR x 0 CT` → `1 TR x 0 CT`).
  - Ranking oficial (`FinishAndSendAsync`): preservado em `13 x 9` de forma independente.

> **Importante:** os resultados desta etapa correspondem a **testes unitários e de integração simulados em ambiente isolado**. A integração **não** deve ser considerada validada em produção até que uma partida controlada em servidor CS2 real confirme todo o fluxo ponta a ponta.
