# 02 — Integração com a API (`POST /sala/live-state`)

## Endpoint confirmado no backend (`dotrak`)

No ficheiro `dotrak/backend/server.ts`, as rotas de `brics-match.routes.ts` são montadas fora do prefixo `/api`:

```text
POST {BackendBaseUrl}/sala/live-state
```

Exemplo em produção: `https://api.mixcs2.pt/sala/live-state`.

## Autenticação

- Header obrigatório: `Authorization: Bearer <token>`.
- Validação fail-closed no backend com `timingSafeEqual` (HTTP `401` se ausente ou inválido).
- Variáveis suportadas pelo plugin (por ordem de precedência):
  1. `BRICS_LIVE_STATE_API_TOKEN`
  2. `BRICS_MATCH_API_TOKEN`
  3. Valor em `live-match.json` (se existir e nenhuma variável de ambiente estiver definida)
  4. Fallback de compatibilidade já existente em `BricsCvars.MatchApiToken`
- O plugin **nunca** regista o token ou o header `Authorization` em logs ou comandos de diagnóstico.
- Em produção exige `HTTPS`; `HTTP` é aceite apenas para endereços loopback (`localhost`, `127.0.0.1`, `::1`) durante testes isolados.

## Contrato do payload

Baseado em `brics-live-state.types.ts` e `brics-live-state.validation.ts`:

```json
{
  "roomId": 367,
  "serverId": 5,
  "matchId": "367",
  "map": "de_mirage",
  "status": "live",
  "round": 13,
  "scoreSynced": true,
  "teamA": { "id": "team-1", "name": "Team Alpha", "score": 8, "side": "TR" },
  "teamB": { "id": "team-2", "name": "Team Beta", "score": 4, "side": "CT" },
  "winnerTeam": null,
  "mvp": null,
  "playerStats": [
    {
      "steamId": "76561198000000101",
      "name": "Alpha1",
      "apiTeam": "team1",
      "kills": 14,
      "deaths": 8,
      "assists": 3,
      "headshots": 7,
      "damage": 1490,
      "plants": 1,
      "defuses": 1,
      "roundsWon": 8,
      "roundsLost": 4,
      "mvps": 2,
      "alive": true
    }
  ],
  "sequence": 14,
  "updatedAt": "2026-12-30T22:30:00.000Z"
}
```

### Estados suportados

`waiting`, `warmup`, `live`, `paused`, `halftime`, `overtime`, `finished`, `cancelled`.

### Eventos do plugin mapeados para estados

| Evento no plugin | Estado enviado | Observações |
| --- | --- | --- |
| Partida carregada / restaurada | `waiting` | Quando já há mapa associado e a partida ainda não iniciou o live. |
| Pré-faca / espera | `warmup` | Placar inicial `0 x 0`, sem contabilizar kills/rounds de aquecimento. |
| Início do live (`HasLiveStarted = true`) | `live` | `round = 1`, `score = 0 x 0`, lados iniciais CT/TR. |
| Início de round | `live` ou `overtime` | Atualiza número do round, lados atuais e verifica restauro de round. |
| Fim de round competitivo | `live`, `halftime` ou `overtime` | Ignora rounds de faca, aquecimento e cancelados. |
| `!pause` / `!unpause` | `paused` / estado anterior | Restaura `live`, `overtime` ou `halftime`. |
| Fim da partida (`EventCsWinPanelMatch`) | `finished` | `winnerTeam` (`teamA` / `teamB` / `draw`), `mvp` e estatísticas individuais. |
| `!cancelar` ou substituição por nova partida | `cancelled` | `winnerTeam = null`; nunca sobrescreve uma partida já `finished`. |

## Identidade das equipas e troca CT/TR

- `teamA` (`id = "team-1"`) corresponde sempre a `config.Team1`.
- `teamB` (`id = "team-2"`) corresponde sempre a `config.Team2`.
- Em `RankStatsManager.ResolveTeam1IsCurrentlyCt(...)`, o lado atual é determinado pela maioria dos jogadores ativos de cada equipa em CT/TR, com fallback pela paridade de metades MR12 / OT MR3.
- Ao trocar de lados (ex.: intervalo em `8 x 4`), apenas `teamA.side` e `teamB.side` trocam entre `"CT"` e `"TR"`. As pontuações acumuladas **nunca** são invertidas.

## Tratamento de respostas e falhas

| Resultado | Ação do plugin |
| --- | --- |
| `200` (`applied: true`) | Atualiza `lastSyncUtc`, grava checkpoint e limpa flag de recuperação. |
| `200` (`ignored: true` — `STALE_OR_DUPLICATE` / `ALREADY_FINISHED`) | Considerado tratado, sem retry. |
| `429 Too Many Requests` | Respeita header `Retry-After` (delta ou data, limitado a 2 min) ou backoff progressivo. |
| `5xx` / timeout / erro de rede | Retry até `LiveMatchMaxRetries` com backoff (`1s`, `2s`, `4s`). Se esgotar, ativa recuperação periódica; se for `finished`, grava fallback local em `live_state_failed/`. |
| `401` / `403` / `400` / `404` / `409` / `422` | Erro não recuperável para aquele pedido — não entra em loop de retry. Se for `finished`, grava fallback em `live_state_failed/`. |

## Alinhamento total com o contrato atualizado (`v2.4.10`)

A partir da versão `2.4.10`, o plugin envia integralmente os quatro campos adicionais já suportados pelo validador atualizado `parsePlayerStats` (`brics-live-state.validation.ts`) e pelo tipo `LiveMatchPlayerStat` (`rooms.realtime.ts`) no `dotrak`:

- `plants` (inteiro não negativo)
- `defuses` (inteiro não negativo)
- `roundsWon` (inteiro não negativo)
- `roundsLost` (inteiro não negativo)

Todos são serializados em **camelCase** no mesmo pedido HTTP enviado no fim de cada round/evento de estado, sem pedidos HTTP adicionais. O envio oficial de ranking (`POST /api/ranks/matches/end`) permanece inalterado.
