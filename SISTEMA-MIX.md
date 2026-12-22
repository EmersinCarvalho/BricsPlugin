# Sistema MIX automático

O MIX não usa mais o comando `!mix`. A presença do jogador é confirmada pelo
evento de conexão completa do CounterStrikeSharp e validada pelo SteamID da
partida retornada pela API.

## Fluxo

1. Ao iniciar o mapa de aquecimento, o plugin consulta imediatamente a partida atual na API.
2. Durante a espera dos jogadores, a consulta é repetida a cada 10 segundos.
   A cada resposta sem partida, o chat informa o ID escolhido, por exemplo: "Nenhuma partida iniciada. Crie uma sala no servidor #2."
3. Quando uma partida é encontrada, seu `matchid` passa a ser monitorado. Se a
   API retornar o mesmo ID, nenhuma ação é executada.
4. Se a API retornar outro `matchid`, o monitor para, a partida anterior é
   cancelada internamente e o servidor volta ao aquecimento para carregar a nova sala.
5. Cada jogador dos times da API é contabilizado quando termina de conectar.
6. `!falta` ou `!missing` mostra os jogadores da partida que ainda não estão no servidor.
7. Ao atingir `MinPlayersReady` (normalmente 10), o início é agendado para o
   próximo frame e a presença é revalidada.
8. O monitor para e o estado da partida é salvo antes da mudança para `maplist[0]`.
9. No mapa competitivo, a pré-faca espera todos os jogadores da configuração.
10. Quando todos permanecem conectados por 3 segundos, os times são aplicados e
   o round de faca começa.
11. Na versão de teste `2.4.7-rc.2`, a vitória na faca solicita uma pausa no
    próximo tempo de congelamento. O CS2 trata o MVP da faca sem música
    personalizada do Brics. Um jogador do time vencedor escolhe `!ct` ou
    `!tr` para liberar a pausa e iniciar a preparação da partida.

Jogadores que não pertencem aos times configurados não contam para o limite e
são removidos antes da troca para o mapa competitivo. Bots jogáveis também não
contam; SourceTV/GOTV é preservado.

## Proteções do início

- Apenas clientes em `PlayerConnectedState.Connected` são contabilizados.
- Requisições simultâneas para carregar a partida são serializadas.
- O polling não acumula requisições se a chamada anterior ainda estiver em andamento.
- A substituição por um novo `matchid` é agendada apenas uma vez.
- O monitor é desligado antes da faca/live para não cancelar uma partida em andamento.
- Uma desconexão atualiza a lista antes do início automático.
- O início automático nunca roda dentro do callback que detectou o 10º jogador;
  ele é executado no próximo frame.
- A lista nativa de jogadores é copiada antes de executar `kickid`.
- Depois da troca de mapa, a pré-faca exige 3 segundos contínuos com todos
  conectados. Isso evita iniciar faca e mudar times durante a estabilização dos
  últimos clientes.
- `!start` continua disponível para o administrador e usa o mesmo agendamento
  seguro. Ele força a troca de mapa mesmo com menos de 10 jogadores, mas a
  pré-faca continua aguardando todos, salvo uso explícito de `!frr`.

## Configuração

Na primeira instalação, nenhum servidor MIX vem selecionado. Um jogador de
cargo 6 deve executar uma única vez:

```text
!addserver 2
```

A seleção é salva em `csgo/addons/counterstrikesharp/data/Brics` usando a porta da instância
no nome do arquivo, por exemplo `server-selection-27015.json`. Assim, servidores
que compartilham a instalação não sobrescrevem a seleção uns dos outros. A porta
é obtida de `-port`/`+hostport`; o fallback é 27015.

A resposta deve identificar uma partida válida de um único mapa, com os
SteamIDs em `team1.players` e `team2.players`:

```json
{
  "matchid": 2168,
  "team1": {
    "name": "Time A",
    "players": { "76561198000000001": "Jogador A" }
  },
  "team2": {
    "name": "Time B",
    "players": { "76561198000000002": "Jogador B" }
  },
  "num_maps": 1,
  "maplist": ["de_dust2"],
  "map_sides": ["knife"],
  "players_per_team": 5,
  "cvars": {}
}
```

## Comandos relacionados

- `!falta` / `!missing`: mostra quem ainda não conectou.
- `!addserver <id>`: cargo 6 seleciona e persiste o servidor MIX desta instância.
- `!start`: força administrativamente a preparação da partida já carregada.
- `!frr`: força a faca durante a espera pós-troca de mapa.
- `!cancelar`: cancela a partida e retorna ao aquecimento.

## Logs esperados

```text
[Brics] [Mix] Partida #2168 carregada; aguardando jogadores conectados
[Brics] [Mix] Jogadores da partida conectados: 9/10
[Brics] [Mix] Jogadores da partida conectados: 10/10
[Brics] [Mix] Minimo conectado atingido; inicio agendado para o proximo frame
[Brics] [Mix] Mudando para competitivo no mapa da partida: de_dust2
[Brics] [BeforeKnife] Todos conectados; aguardando 3s de estabilidade antes da faca.
[Brics] [BeforeKnife] Iniciando faca (10/10, forcado=False).
```

Se a API ainda não tiver uma partida ativa, o plugin registra a falha e tenta
novamente em uma conexão posterior ou no próximo início de mapa.
