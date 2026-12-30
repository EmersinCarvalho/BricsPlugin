# 03 — Configuração

A configuração pode ser controlada por **variáveis de ambiente** (recomendado para servidores e segredos), pelo ficheiro opcional `live-match.json` na pasta do plugin, ou pelos valores padrão em `Cvars/BricsCvars.cs`.

## Precedência

1. Variáveis de ambiente (`BRICS_LIVE_*` / `BRICS_MATCH_API_TOKEN`)
2. Ficheiro opcional `plugins/Brics/live-match.json` (se existir)
3. Padrões compilados em `Cvars/BricsCvars.cs`

Configurações antigas sem os campos de live match continuam a carregar sem erro.

## Parâmetros disponíveis

| Chave (`live-match.json`) | Variável de ambiente | Padrão | Descrição |
| --- | --- | --- | --- |
| `LiveMatchEnabled` | `BRICS_LIVE_MATCH_ENABLED` | `true` | Ativa ou desativa apenas a sincronização ao vivo. O ranking oficial continua ativo quando `false`. |
| `LiveMatchApiUrl` | `BRICS_LIVE_STATE_API_URL` | `""` | URL completa opcional. Quando vazia, usa `{BackendBaseUrl}/sala/live-state`. |
| `LiveMatchApiToken` | `BRICS_LIVE_STATE_API_TOKEN` (fallback `BRICS_MATCH_API_TOKEN`) | Token de `MatchApiToken` | Token Bearer enviado para `POST /sala/live-state`. **Não** coloque tokens reais no Git. |
| `LiveMatchSyncIntervalSeconds` | `BRICS_LIVE_STATE_SYNC_INTERVAL_SECONDS` | `30` | Intervalo (mín. 5s) da sincronização periódica de recuperação. |
| `LiveMatchTimeoutSeconds` | `BRICS_LIVE_STATE_TIMEOUT_SECONDS` | `5` | Timeout HTTP (1–30s) por tentativa. |
| `LiveMatchMaxRetries` | `BRICS_LIVE_STATE_MAX_RETRIES` | `3` | Número máximo de tentativas adicionais (0–10) para falhas transitórias. |
| `LiveMatchDebug` | `BRICS_LIVE_STATE_DEBUG` | `false` | Quando `false`, regista apenas eventos essenciais, trocas de lado, erros e estado final. |

## Exemplo de `live-match.json` (sem credenciais reais)

```json
{
  "LiveMatchEnabled": true,
  "LiveMatchApiUrl": "",
  "LiveMatchApiToken": "",
  "LiveMatchSyncIntervalSeconds": 30,
  "LiveMatchTimeoutSeconds": 5,
  "LiveMatchMaxRetries": 3,
  "LiveMatchDebug": false
}
```

## Comandos exclusivos da consola do servidor

- `brics_live_status`: apresenta estado (`ATIVO`/`DESATIVADO`), validação de configuração, sala, servidor, partida, fase, mapa, placar, round, `sequence`, última sincronização, último código HTTP, eventos pendentes e consolidados. Nunca exibe credenciais.
- `brics_live_sync`: solicita manualmente uma sincronização do estado atual da partida ativa. Não permite alterar manualmente a pontuação.
