# Gravação local de demos no Brics

## Objetivo

O Brics é o único responsável pela gravação das demos das partidas MIX. A gravação:

- não começa no mata-mata;
- não começa pela quantidade de jogadores;
- não inclui a espera ou o round de faca;
- começa após a escolha de lado, durante a preparação do live;
- termina no fim, cancelamento, reset ou unload;
- é salva diretamente no servidor;
- não é enviada para API;
- não é copiada, compactada ou apagada automaticamente.

O plugin externo `DemoRecorder` deve permanecer desativado para não disputar os comandos
`tv_record` e `tv_stoprecord` com o Brics.

## Configuração

A configuração está embutida em `Cvars/BricsCvars.cs`:

```csharp
public const bool DemoEnabled = true;
public const string DemoPrefix = "brics";
public const bool DemoAutoRecord = true;
public const string DemoFolder = "brics/demos";
```

- `DemoEnabled`: ativa o gravador local.
- `DemoPrefix`: prefixo sanitizado usado no nome.
- `DemoAutoRecord`: integra o gravador ao ciclo live do MIX.
- `DemoFolder`: caminho relativo dentro de
  `addons/counterstrikesharp/data/`. Caminhos absolutos e `..` são rejeitados.

Com a configuração padrão, as demos ficam em:

```text
game/csgo/addons/counterstrikesharp/data/brics/demos/
```

## Nome dos arquivos

```text
brics_yyyy-MM-dd_HH-mm-ss_mapa_match_ID.dem
```

Exemplo:

```text
brics_2026-07-20_00-17-12_de_ancient_match_2362.dem
```

Prefixo, mapa e ID são sanitizados para aceitar somente letras ASCII, números, `_` e
`-`.

## Fluxo automático

1. `KnifeRoundManager` conclui a escolha do lado.
2. Ele delega para `MatchRoundLiveManager.StartLive`.
3. `StartLive` marca o live e chama `DemoManager.StartDemo` antes do restart final.
4. `DemoManager` cria a pasta e aguarda o controlador SourceTV.
5. Com o SourceTV conectado, envia um único `tv_record` com o caminho local.
6. `BeforeMatchRoundLiveManager` configura o competitivo.
7. `MatchRoundLiveManager` executa o restart final e anuncia o live.
8. `StopLive` envia `tv_stoprecord` uma única vez.

`MatchRoundLiveManager` não usa `Match_Start`, `Round_Start` ou número de jogadores para
descobrir o início. Ele recebe diretamente o estado confirmado após a escolha de lado.

## Preservação do SourceTV

O log de produção mostrou que `bot_quota 0` expulsava o controlador SourceTV e criava
demos com `Recording time -0.0` e `0 per tick`.

`SourceTvManager` agora:

- identifica o HLTV por `CCSPlayerController.IsHLTV`;
- remove seletivamente somente bots comuns;
- mantém `bot_quota 0`, impedindo que bots de jogo ocupem uma das equipes;
- habilita `tv_enable_dynamic`;
- reinicializa o SourceTV depois da limpeza quando `bot_quota 0` o desconectar;
- informa por log se o SourceTV conectou ou se a recuperação falhou.

O início da demo aguarda até cinco segundos pelo SourceTV. Se ele não conectar, a
gravação é cancelada com log explícito em vez de criar conscientemente uma demo sem
ticks.

## Parada

A parada ocorre em:

- `MatchRoundLiveManager.StopLive`, usado por fim e reset;
- `Listeners.OnMapEnd`, como proteção para troca inesperada de mapa;
- comando administrativo `css_demostop`;
- `Brics.Unload`.

O estado torna início e parada idempotentes. Um pedido repetido não envia outro comando.

## Comandos administrativos

```text
css_demostart [matchId] [map]
css_demostop
css_demostatus
```

São destinados a diagnóstico e recuperação. O fluxo normal usa `DemoAutoRecord`.

`css_demostatus` distingue:

- gravação ativa;
- preparação aguardando SourceTV;
- nenhuma gravação.

## Logs esperados

```text
[Brics] [SourceTV] SourceTV detectado e preservado em Warmup
[Brics] [Live] Preparando partida live
[Brics] [Demo] Comando de gravacao enviado: ... | caminho=...
[Brics] [Live] Partida iniciada com sucesso
[Brics] [Demo] Comando de parada enviado: ... | motivo=live finalizado
```

O log “comando enviado” não é tratado como confirmação do conteúdo do arquivo. A
validação final deve verificar no console do CS2:

- `Recording time` maior que zero;
- quantidade por tick maior que zero;
- arquivo reproduzível.

## Arquivos responsáveis

- `Managers/DemoManager.cs`: estado, nome, caminho e comandos de gravação.
- `Managers/IDemoManager.cs`: contrato do gravador.
- `Managers/SourceTvManager.cs`: preservação, detecção e recuperação do SourceTV.
- `Managers/MatchRoundLiveManager.cs`: início após escolha de lado e parada do live.
- `Managers/WarmupManager.cs`: modo mata-mata sem expulsar HLTV.
- `Managers/BeforeKnifeRoundManager.cs`: espera/faca sem expulsar HLTV.
- `Brics.cs`: construção, comandos administrativos e parada no unload.

## Teste obrigatório no servidor

1. Desativar/remover o plugin externo DemoRecorder.
2. Reiniciar o servidor em `de_mirage`.
3. Confirmar que o warmup não mostra `SourceTV kicked by Console`.
4. Confirmar ausência de `tv_record` no warmup e na faca.
5. Confirmar um único início depois da escolha de lado.
6. Jogar ao menos um round live.
7. Encerrar/cancelar antes do `changelevel`.
8. Confirmar tempo positivo, dados por tick e reprodução do arquivo.
