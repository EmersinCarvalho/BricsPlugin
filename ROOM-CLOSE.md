# Encerramento da sala pelo plugin

O `RoomCloseManager` envia `POST /sala/encerrar` quando termina uma partida
de um mapa. A identidade vem do `matchid` carregado pelo GET e do ID cadastrado
do servidor. Os dois campos sao numeros JSON `long`, limitados a
`1..9007199254740991`; nunca sao substituidos pela partida atual num reenvio.

## Configuracao no servidor CS2

Configure o token diretamente em `Cvars/BricsCvars.cs`:

```csharp
public const string RoomCloseApiToken = "SEU_TOKEN_DE_ENCERRAMENTO";
```

Use o mesmo valor configurado em `BRICS_ROOM_CLOSE_API_TOKEN` no backend.
Defina o valor usado no backend, execute `dotnet build Brics.csproj -c Release`,
substitua a DLL no servidor CS2 e recarregue o plugin. Cada mudanca do token
exige recompilar e substituir a DLL. O plugin nao le mais o token do ambiente.

URL base pode ser definida no ambiente. O ID pode ser fornecido no ambiente
para compatibilidade, mas o fluxo recomendado e selecionar uma vez no jogo:

```env
BRICS_BACKEND_BASE_URL=https://api.mixcs2.pt
BRICS_SERVER_ID=2
```

```text
!addserver 2
```

Sem arquivo persistido ou variavel de ambiente, nenhum servidor vem
selecionado. `!addserver` salva a escolha por porta da instancia em
`csgo/addons/counterstrikesharp/data/Brics`. A URL base tem como padrao
`https://api.mixcs2.pt`. O token de
encerramento e separado dos tokens de consulta, cargos, ranks, demos e do JWT
dos jogadores. O plugin nao carrega arquivos `.env` por conta propria.

Use a origem HTTPS do backend, sem `/api`. O GET passa a usar a mesma URL base
e ID: `/sala/partida-id-2`. O POST sempre usa `/sala/encerrar`, na raiz da origem.
Nao segue redirecionamentos e nao faz fallback para HTTP. Configure o mesmo
valor de `RoomCloseApiToken` em `BRICS_ROOM_CLOSE_API_TOKEN` no backend e
reinicie o backend ao alterar essa variavel. Um token ausente/invalido ou URL
sem HTTPS preserva a fila sem transmitir.

## Ponto de integracao e limite de mapas

Foi conferido o evento `EventCsWinPanelMatch` (`cs_win_panel_match`) no
[codigo da versao CounterStrikeSharp 1.0.367](https://github.com/roflmuffin/CounterStrikeSharp/blob/v1.0.367/managed/CounterStrikeSharp.API/Generated/GameEvents/EventCsWinPanelMatch.g.cs),
que e a dependencia declarada neste repositorio.

O `GameEventManager.OnMatchEnd` aceita o evento somente depois de a preparacao
do live terminar, com MIX iniciado e identidade valida. Warmup, faca, fim de
round, intervalo, troca de mapa, unload e `!cancelar` nao solicitam fechamento
por este endpoint. `!cancelar` continua sendo o fluxo administrativo local;
este POST representa uma partida finalizada.

O fluxo existente so joga `MapList[0]` e nao controla vencedor ou progresso de
series. Por isso, configuracoes com `num_maps` diferente de `1`, ou `maplist`
sem exatamente um mapa, sao recusadas no carregamento e no evento final.
MD3/MD5 precisam de um controlador de series antes de habilitar este POST
para elas. Um arquivo `match_state.json` antigo, sem `ServerId`, tambem nao
e restaurado automaticamente: recarregue a configuracao pelo GET antes de jogar.

No fim, as estatisticas capturam os dados dos jogadores antes do fechamento.
Os dados da demo ja ficam no contexto da gravacao. Uma copia imutavel dos IDs
vai para a fila, fora da thread do jogo. Somente apos a gravacao local ser
concluida o live e limpo e o reset de 8 segundos e agendado. O reset nao espera
a rede. Se a gravacao local falhar, o estado e mantido e a persistencia e
tentada novamente a cada 5 segundos. Um reset atrasado da partida A nao limpa B.

## Teste manual antes do fim da partida

Com uma sala ja carregada automaticamente pela API, o jogador de cargo **6** pode digitar:

```text
!fecharsala
```

Funciona antes de todos estarem prontos ou durante a partida. O comando envia
um fechamento **real** ao backend, com o `matchid` e `servidor_id` da sala
carregada, e mantem a partida local em andamento. O backend pode liberar os
jogadores e o servidor conforme as regras do endpoint. Use uma sala de teste.
Nao e necessario aguardar o evento final nem informar IDs no chat.

A mensagem de solicitacao registrada confirma apenas o registro local.
Confira nos logs `[RoomClose]` o resultado: `HTTP=200 codigo=CONFIRMED`
indica fechamento confirmado pelo backend. Erros e reenvios seguem as regras
da mesma fila do encerramento automatico. Repetir `!fecharsala` ou finalizar
a partida depois do teste nao duplica uma entrega ja confirmada. Uma entrega
suspensa exige `css_roomclose_retry` no console depois de corrigir a causa.
O comando nao finaliza antecipadamente ranks ou demo; esses fluxos continuam
usando seus dados locais ate o encerramento normal.

Se o JSON mostrar `pending`, `Attempts: 0` e HTTP nulo, ainda nao foi
registrada uma tentativa de POST. Token vazio/invalido ou URL sem HTTPS
bloqueiam o emissor: `!fecharsala` informa a causa no chat e `LastCode` grava
`ROOM_CLOSE_TOKEN_MISSING_OR_INVALID` ou `HTTPS_BACKEND_REQUIRED`. A causa
tambem e anotada em pendencias antigas sem tentativas ao carregar a fila.
Preencha `RoomCloseApiToken` com o mesmo token do backend, recompile,
substitua a DLL instalada e recarregue o plugin. Preserve os arquivos da fila:
os pedidos `pending` voltam a ser tentados automaticamente com os IDs originais.

## Entregas e diagnostico

Para verificar a configuracao da **DLL efetivamente carregada**, execute no
console do servidor:

```text
css_roomclose_status 195 2
```

Sem os IDs, mostra um resumo e ate dez entregas ativas. O comando e somente
de leitura e imprime: caminho e identificador do build carregado, servidor
configurado, endpoint, token `CONFIGURADO`/`NAO_CARREGADO` (nunca o valor),
erro de configuracao, estado da tarefa/emissor, erro de leitura/persistencia,
hora UTC atual e proxima tentativa. `!fecharsala` tambem imprime esse
diagnostico para a sala solicitada.

`CONFIG_BLOCKED` indica configuracao recusada; `FAULTED` indica erro que
parou o emissor; `PERSISTING_ATTEMPT` com `OUTBOX_WRITE_FAILED` indica falha
de gravacao antes do POST; `SENDING_HTTP` indica requisicao em andamento;
`WAITING_RETRY_AFTER` aguarda o limite da API. Compare `proxima_UTC` com `UTC`
se estiver em `WAITING`. O identificador do build permite distinguir DLLs
diferentes mesmo que tenham a mesma versao do plugin.

Os arquivos ficam em `plugins/Brics/room_close_outbox/<servidor_id>_<matchid>.json`,
no diretorio do modulo instalado. Preserve essa pasta ao atualizar a DLL.
Ela precisa permitir leitura e escrita pelo processo CS2. A gravacao usa
arquivo temporario, flush com write-through e substituicao atomica.

Estados do registro:

| Estado | Comportamento |
| --- | --- |
| `pending` | Entrega aguardando tentativa; reinicios preservam IDs, contador e proxima data. |
| `suspended` | Erro que exige intervencao; nao volta a enviar automaticamente, nem apos reinicio. |
| `delivered` | Recibo de sucesso, fora das entregas ativas; preservado para deduplicar eventos mesmo apos reinicio. |

O cliente HTTP e reutilizado e cada tentativa tem timeout de 10 segundos.
Timeout, falha de rede, `5xx` e `200` sem confirmacao valida geram espera de
2, 5, 15, 30, 60, 120 e depois 240 segundos, com jitter de ate 25% (maximo 5 minutos).
`429` respeita `Retry-After`, tanto segundos quanto data HTTP, pausando o emissor.
Sem esse header, usa a espera progressiva. `401`, `404`, `409`, `422`, demais
`4xx` e status HTTP inesperados suspendem a entrega.

Para confirmar `200`, o corpo precisa ter `success: true`, `data.roomClosed: true`
e os mesmos IDs numericos do pedido. `alreadyClosed: true` tambem confirma.
Cada dupla de IDs possui um unico registro. Recibos `delivered` nao sao apagados
automaticamente, pois impedem novos POSTs de eventos duplicados.

Depois de investigar e corrigir token/estado/vinculo, retome uma entrega
suspensa pelo console do servidor ou RCON autorizado:

```text
css_roomclose_retry 2323 2
```

O comando nao e permitido a jogadores, nao altera IDs e nao reenvia recibos
confirmados. Para trocar token, altere `RoomCloseApiToken` em `BricsCvars.cs`,
recompile, substitua a DLL e recarregue o plugin antes da retomada.
Nao troque os IDs de uma pendencia pelos de outra sala.
Arquivos invalidos/ilegíveis pausam o emissor para nao sobrescrever registros;
investigue e restaure o arquivo antes de reiniciar. Falha ao salvar resultado
de HTTP impede novas chamadas ate a persistencia voltar a funcionar.

Os logs incluem `matchid`, `servidor_id`, tentativa, HTTP, estado e codigo de
erro conhecido. Nao incluem token, headers, corpo remoto ou mensagens de
excecao que possam conter o segredo. A fila tambem nao armazena credenciais.

## Validacao

```powershell
dotnet build Brics.csproj -c Release
dotnet run --project tests/RoomClose.Tests/RoomClose.Tests.csproj -c Release
```

Os testes usam HTTP simulado e um host de jogo minimo para executar o codigo
real do emissor e do `GameEventManager`. Cobrem contrato e IDs seguros,
deduplicacao persistente, reinicio, timeout apos commit, separacao entre A/B,
suspensao e retomada de `4xx`, falhas de rede/`500`, confirmacao invalida,
`Retry-After`, configuracao ausente/insegura, unload durante POST e guards do evento.
Nao chamam o backend real nem fecham salas reais.

Em homologacao, finalize uma partida de teste e confira: recibo `delivered`,
sala removida da lista ativa, jogadores livres para entrar em outra sala,
servidor realocado quando cabivel e canais Discord removidos com o bot online.
Confirme tambem ranks e demo pelos fluxos existentes. Este teste ponta a ponta
requer servidor CS2 e backend configurados; nao e substituido pelos testes locais.
