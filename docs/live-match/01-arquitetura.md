# 01 — Arquitetura da Integração Live Match

## Funcionamento anterior

Antes desta implementação, o `BricsPlugin` atualizava o placar e estatísticas apenas no encerramento da partida:

- `Managers/RankStatsManager.cs` acumulava kills, mortes, assistências, headshots, dano, plants, defuses, `Team1Rounds` e `Team2Rounds` durante o jogo.
- O envio oficial ocorria somente em `FinishAndSendAsync()` para `POST /api/ranks/matches/end`.
- O encerramento da sala era enviado separadamente pelo `RoomCloseManager` para `POST /sala/encerrar`.
- O `LiveMatchCard` do site não recebia atualizações round a round.

## Funcionamento implementado

A nova integração reutiliza os dados já recolhidos pelo `RankStatsManager`, sem criar uma segunda contabilização independente nem alterar o envio oficial do ranking:

```text
Eventos CS2 (OnMapStart / OnRoundStart / OnRoundEnd / OnRoundMvp / OnMatchEnd / !pause / !unpause / !cancelar)
        │
        ▼  (thread principal do CS2 — apenas DTOs imutáveis)
Managers/LiveMatchStateManager.cs
        ├── lê snapshot via RankStatsManager.GetCurrentSnapshot() (somente leitura)
        ├── resolve lados CT/TR mantendo identidade fixa team1 / team2
        ├── atribui sequence monotónica e updatedAt UTC estritamente crescente
        ├── persiste checkpoint em live_state_seq/seq_<serverId>_<matchId>.json
        └── fila assíncrona limitada (16 itens, consolida intermediários, preserva finais)
                │
                ▼  (worker assíncrono único por instância — nunca bloqueia tick/frame)
Services/LiveMatchApiClient.cs
        └── POST {BackendBaseUrl}/sala/live-state (HttpClient reutilizado, Bearer token, timeout + retries)
                │
                ▼  (backend MixCS2.pt / dotrak)
sala_live_match_state → Socket.IO (canal "salas") → match:score_updated → LiveMatchCard
```

## Módulos criados e responsabilidades

| Ficheiro | Responsabilidade |
| --- | --- |
| `Models/LiveMatchStatePayload.cs` | Contrato principal, opções de configuração (`LiveMatchConfigOptions`) e resultado de entrega (`LiveMatchDeliveryResult`). |
| `Models/LiveMatchTeamPayload.cs` | DTO de equipa (`id`, `name`, `score`, `side`). |
| `Models/LiveMatchPlayerPayload.cs` | DTO de estatísticas individuais alinhado ao backend. |
| `Services/LiveMatchApiClient.cs` | Comunicação HTTP assíncrona, validação HTTPS/token, allowlist de códigos de erro, backoff/429 e fallback local para estado final. |
| `Managers/LiveMatchStateManager.cs` | Captura via `ILiveMatchGameStateProvider`, controlo de fases, troca de lados, sequência monotónica, fila limitada com coalescência e sincronização periódica de recuperação. |

## Separação da thread principal do CS2

- Entidades nativas (`CCSPlayerController`, `CCSTeam`, `CCSGameRulesProxy`, `ConVar`) são lidas exclusivamente através de `Cs2LiveMatchGameStateProvider` na thread principal (`Server.NextFrame`).
- Nenhuma referência a entidades do CounterStrikeSharp entra na fila assíncrona ou no `HttpClient`.
- O worker não usa `Thread.Sleep`, `.Wait()` nem `.Result`.
- Em `Unload()`, o plugin cancela o timer periódico, concede uma janela curta (até 2s) para drenar um eventual estado terminal `finished` e grava fallback em disco se não for possível enviá-lo.

## Preservação do ranking e das regras competitivas

- `RankMatchPayload` e `RankPlayerStatsPayload` permanecem **inalterados**.
- `GetCurrentSnapshot()` devolve sempre uma cópia independente e nunca chama `FinishAndSendAsync()` ou `Reset()`.
- No fim da partida (`GameEventManager.OnMatchEnd`), `QueueMatchFinished()` captura o snapshot final **sincronamente antes** de `FinishAndSendAsync()` limpar o estado do `RankStatsManager`.
- O envio oficial do ranking é totalmente independente do sucesso ou falha da sincronização ao vivo.
