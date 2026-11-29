# Módulo MVP Music

## Objetivo

O módulo reproduz um `soundevent` do Source 2 quando o CS2 confirma o MVP de uma rodada. A escolha da música é do site; o plugin apenas sincroniza e mantém as preferências em memória, indexadas por SteamID64.

## Arquitetura

Os componentes estão em `Managers/` e os contratos em `Models/MvpMusicModels.cs`:

- `MvpMusicModule`: integra conexão de jogador, `round_start`, `round_mvp` e `!mvp`.
- `MvpMusicService` e `MvpMusicApiClient`: sincronização HTTP assíncrona, autenticada pelo mesmo Bearer token do backend MIX.
- `MvpMusicCache`: `ConcurrentDictionary` thread-safe. Erros de rede preservam a última preferência válida.
- `MvpMusicPlayer`: emissão de áudio, sem HTTP ou cache.

No login o SteamID64 do `CCSPlayerController.SteamID` é sincronizado. Há também uma atualização periódica dos jogadores conectados (60 segundos por padrão), portanto uma alteração no site passa a valer sem reconexão. Nenhuma consulta HTTP é feita no evento da rodada.

## Fluxo de uma rodada

1. O CS2 dispara o evento oficial `round_mvp`; o plugin não infere MVP por eliminações.
2. A preferência é procurada no cache pelo SteamID64.
3. Se ela estiver habilitada e tiver `soundEvent`, a música padrão pode ser suprimida com `Nomusic` e, no timer seguinte, o evento é emitido uma única vez.
4. O mesmo MVP na mesma rodada é deduplicado. Os destinatários são todos os jogadores humanos válidos, incluindo espectadores conectados.

## Configuração

Edite `Cvars/BricsCvars.cs` e recompile:

- `MvpMusicEnabled`: ativa o módulo.
- `MvpMusicChatMessages`: anuncia no chat a música tocada.
- `MvpMusicSuppressDefaultMusic`: solicita ao evento do CS2 que não toque a música padrão para uma preferência customizada.
- `MvpMusicKeepDefaultWhenNoSelection`: se `true`, mantém a música padrão quando não houver escolha; se `false`, silencia-a.
- `MvpMusicPageUrl`: URL mostrada no comando `!mvp`.
- `MvpMusicRefreshIntervalSeconds`: intervalo de sincronização dos jogadores conectados.
- `MvpMusicDiagnosticLogs`: logs adicionais de diagnóstico.

`BackendBaseUrl` e `MatchApiToken` são reutilizados; não há URL base nem token duplicado para este módulo. No servidor, `BRICS_MATCH_API_TOKEN` tem prioridade sobre o token provisório compilado.

## Instalação e áudio

1. Publique a DLL compilada como os demais builds do Brics.
2. Disponibilize o endpoint descrito em `MVP_SITE_INTEGRATION.md`.
3. Registre no CS2 um `soundevent` para cada `soundEvent` que o site puder devolver.
4. Garanta que os arquivos/recursos referenciados pelos soundevents sejam distribuídos aos clientes pelo método compatível com o servidor (por exemplo, conteúdo de Workshop ou o gerenciador de addons em uso).
5. Teste cada soundevent no servidor antes de liberá-lo no site.

Um MP3 isolado não é reproduzido diretamente pelo cliente CS2. O plugin usa `CBaseEntity.EmitSound`, disponível na API CounterStrikeSharp instalada, e depende da resolução do soundevent e dos assets pelo jogo/cliente. A supressão da música nativa também depende de o servidor aceitar o campo `Nomusic` no evento atual do jogo.

## Verificação recomendada

- jogador com música, sem música e com música desativada;
- alteração de preferência durante a conexão (aguardar uma sincronização);
- mapa e servidor reiniciados;
- API temporariamente indisponível (o cache anterior deve continuar utilizável);
- rodada de uma partida MIX 5v5 e espectadores;
- descarregamento/recarregamento do plugin.
