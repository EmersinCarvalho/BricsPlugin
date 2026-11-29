# Contrato de integração: MVP Music

Este documento define o contrato a ser implementado pelo site/backend. Ele reutiliza a autenticação já aplicada aos endpoints do MIX.

## Endpoint exigido

`GET /api/mvp-music/preferences/{steamId64}`

Exemplo:

```http
GET /api/mvp-music/preferences/76561198000000000 HTTP/1.1
Authorization: Bearer <MATCH_API_TOKEN>
Accept: application/json
```

O plugin monta a URL com `BackendBaseUrl` e envia o token configurado em `MatchApiToken`. O site não deve exigir outra chave para esse endpoint. O SteamID64 deve ser tratado como string, nunca como número JavaScript, para não perder precisão.

## Resposta com preferência

```json
{
  "success": true,
  "data": {
    "steamId": "76561198000000000",
    "musicId": "mvp_001",
    "soundEvent": "mvp.music_001",
    "displayName": "Minha Música",
    "enabled": true
  }
}
```

Campos:

- `steamId`: obrigatório; deve coincidir com o SteamID solicitado.
- `musicId`: identificador estável da seleção no site.
- `soundEvent`: nome exato e previamente autorizado do evento Source 2.
- `displayName`: nome seguro para exibir no chat; não deve conter controles de chat do CS2.
- `enabled`: `true` somente quando a música pode tocar.

O backend deve validar o `musicId` e produzir o `soundEvent` a partir de uma lista controlada. O plugin não recebe URL de MP3 nem caminho de arquivo do usuário.

## Sem preferência e erros

Sem preferência, responda `404` sem corpo obrigatório. O plugin remove a entrada local nesse caso. Alternativamente, a resposta abaixo também é aceita:

```json
{ "success": true, "data": null }
```

Use `401` ou `403` para token inválido e `5xx` para indisponibilidade. Para qualquer erro de rede, timeout ou HTTP diferente de `404`, o plugin preserva a última preferência válida no cache e tenta novamente no próximo ciclo. Não há retry síncrono em eventos de jogo.

## Sincronização

O plugin consulta uma vez quando o jogador conecta e depois, por padrão, a cada 60 segundos para todos os jogadores humanos conectados. Uma alteração no site fica ativa na próxima sincronização, sem reconexão. Se no futuro for necessário menor latência, o endpoint pode receber um mecanismo de invalidação autenticado; ele não é requisito da versão atual.

O endpoint deve ser idempotente, rápido e aceitar leituras concorrentes. Recomenda-se responder com `Cache-Control: no-store` ou uma política curta, pois o cache de negócio está no plugin.
