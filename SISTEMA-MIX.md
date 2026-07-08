# 🎮 Sistema MIX - Partidas Automáticas

Sistema de partidas automáticas onde os jogadores digitam `!mix` e quando todos os 10 estiverem prontos, a partida começa automaticamente.

## 📋 Como Funciona

### 1. Configuração no Site BRICS
Configure a partida no site com os 10 jogadores (5 vs 5):
- **Time 1**: 5 jogadores com seus SteamIDs
- **Time 2**: 5 jogadores com seus SteamIDs
- **Mapa**: Ex: de_dust2
- **CVARs**: Configurações do servidor
- **Status**: Marque como "partida atual" ou "ativa"

### 2. Configuração no Servidor
Edite o arquivo `Brics.json`:
```json
{
  "match_api_url": "https://brics.pt",
  "match_api_token": ""
}
```

**Importante**: O sistema busca automaticamente a partida atual da API via endpoint `/sala/partida-atual`. Não é necessário configurar ID manualmente!

### 3. Jogadores no Servidor
1. Os 10 jogadores entram no servidor (pode estar em qualquer mapa)
2. Cada jogador digita `!mix` no chat quando estiver pronto
3. Sistema mostra quantos já estão prontos
4. Sistema mostra quem ainda falta
5. Quando todos os 10 digitarem `!mix`, a partida começa automaticamente!

## 🎯 Comandos

### `!mix`
**Quem pode usar**: Jogadores da partida configurada

Marca o jogador como pronto para a partida.

**Exemplo:**
```
Jogador: !mix
[Mix] nD está pronto! (1/10)
[Mix] Aguardando: mat, rMn, Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM
```

**Se já está pronto:**
```
Jogador: !mix
[Mix] Você já está pronto!
[Mix] Aguardando: mat, rMn, Kas...
```

**Se não está na partida:**
```
Jogador: !mix
[Mix] Você não está nesta partida!
```

---

### `!falta` ou `!missing`
**Quem pode usar**: Qualquer jogador no servidor

Mostra quem ainda não deu ready.

**Exemplo:**
```
Jogador: !falta
[Mix] Prontos: 7/10
[Mix] Aguardando: Kas, GN10, DaN
```

**Quando todos estão prontos:**
```
Jogador: !falta
[Mix] Todos os jogadores estão prontos!
```

## 🚀 Fluxo Completo

### Exemplo Prático

**Servidor está em de_mirage (mapa qualquer)**

```
[01:23:45] nD: !mix
[Mix] nD está pronto! (1/10)
[Mix] Aguardando: mat, rMn, Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM

[01:24:10] mat: !mix
[Mix] mat está pronto! (2/10)
[Mix] Aguardando: rMn, Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM

[01:24:20] rMn: !mix
[Mix] rMn está pronto! (3/10)
[Mix] Aguardando: Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM

... (continua) ...

[01:26:45] BLACK SPERM: !mix
[Mix] BLACK SPERM está pronto! (10/10)
[Mix] Todos prontos! Iniciando partida...
[Mix] Partida: ☛Lapiz da Silva☚ vs BLACK SPERM

(3 segundos depois)

(Servidor muda para de_dust2 automaticamente)
(CVARs são aplicadas)
(Jogadores são colocados nos times corretos)
```

## 📊 Informações Exibidas

### Mensagens para o Jogador

| Situação | Mensagem |
|----------|----------|
| Deu ready com sucesso | `✓ Você está pronto! (X/10)` |
| Já estava pronto | `Você já está pronto!` |
| Não está na partida | `Você não está nesta partida!` |
| Ver quem falta | `Prontos: X/10` + `Aguardando: nome1, nome2...` |
| Todos prontos | `Todos prontos! Iniciando partida...` |

### Logs no Console

```
[Brics] Sistema MIX: ATIVO
[Brics] Endpoint: https://brics.pt/sala/partida-atual
[Brics] [Mix] Buscando partida atual em: https://brics.pt/sala/partida-atual
[Brics] [Mix] Partida carregada: ☛Lapiz da Silva☚ vs BLACK SPERM (ID: 2168)
[Brics] [Mix] MIX iniciado para partida #2168
[Brics] [Mix] nD deu ready (1/10)
[Brics] [Mix] mat deu ready (2/10)
...
[Brics] [Mix] BLACK SPERM deu ready (10/10)
[Brics] [Mix] Iniciando partida #2168
[Brics] [Mix] CVAR: hostname = "MatchZy: ☛Lapiz da Silva☚ vs BLACK SPERM"
[Brics] [Mix] CVAR: mp_friendlyfire = "0"
[Brics] [Mix] Mudando para o mapa: de_dust2
[Brics] [Mix] Partida iniciada com sucesso
```

## ⚙️ Configuração da API

### Endpoint - Partida Atual
```
GET https://brics.pt/sala/partida-atual
```

**Este endpoint deve retornar a partida atualmente ativa/configurada no servidor.**

### Resposta Esperada
```json
{
  "matchid": 2168,
  "team1": {
    "name": "☛Lapiz da Silva☚",
    "players": {
      "76561198040490138": "nD",
      "76561198064239772": "mat",
      "76561198064475335": "rMn",
      "76561198069991783": "Kas",
      "76561198878999175": "☛Lapiz da Silva☚"
    }
  },
  "team2": {
    "name": "BLACK SPERM",
    "players": {
      "76561198046230546": "Xurupita",
      "76561198063712910": "GN10",
      "76561198064141848": "DaN",
      "76561198065400014": "๋Noveli",
      "76561199492606484": "BLACK SPERM"
    }
  },
  "num_maps": 1,
  "maplist": ["de_dust2"],
  "map_sides": ["knife"],
  "spectators": {
    "players": {}
  },
  "clinch_series": true,
  "players_per_team": 5,
  "cvars": {
    "hostname": "MatchZy: ☛Lapiz da Silva☚ vs BLACK SPERM",
    "mp_friendlyfire": "0",
    "mp_autoteambalance": "0",
    "mp_limitteams": "0",
    "mp_maxrounds": "24"
  }
}
```

## 🔧 Configuração do Plugin

### Brics.json
```json
{
  "enabled": true,
  "mensagem_boas_vindas": "Welcome! Type !mix when ready",
  "mostrar_no_chat": true,
  "mostrar_no_centro": true,
  "cor_mensagem": "Green",
  "api_url": "https://brics.pt/api/ranks",
  "api_url": "https://brics.pt/api/ranks",
  "api_token": "",
  "match_api_url": "https://brics.pt",
  "match_api_token": ""
}
```

### Parâmetros

- **api_url**: URL da API de cargos (sistema separado)
- **api_token**: Token da API de cargos (opcional)
- **match_api_url**: URL base da API de partidas (obrigatório para MIX)
- **match_api_token**: Token de autenticação da API de partidas (opcional)

**Nota**: O sistema busca automaticamente a partida atual via `/sala/partida-atual`

## 🎯 Casos de Uso

### Caso 1: Partida Normal
1. Configure a partida no site como "atual"
2. Jogadores entram no servidor
3. Cada um digita !mix
4. Sistema inicia automaticamente

### Caso 2: Jogador Errado Tenta Dar Ready
```
JogadorQualquer: !mix
[Mix] Você não está nesta partida!
```
Apenas os 10 jogadores configurados podem dar !mix

### Caso 3: Ver Progresso
```
Jogador: !falta
[Mix] Prontos: 6/10
[Mix] Aguardando: Kas, GN10, DaN, ๋Noveli
```

### Caso 4: Sistema Desabilitado
Se `match_api_url` não configurado:
- Comandos !mix e !falta não funcionam
- Plugin funciona normalmente para outros sistemas (cargos, welcome, etc)

### Caso 5: Nenhuma Partida Ativa na API
```
Jogador: !mix
[Mix] Nenhuma partida ativa no momento!
```
O endpoint `/sala/partida-atual` deve retornar a partida configurada

## 🚨 Solução de Problemas

### Erro: "Nenhuma partida ativa no momento"
**Causa**: API não retornou partida ou endpoint não configurado

**Solução**:
1. Verifique se há partida marcada como "atual" no site
2. Teste o endpoint: `https://brics.pt/sala/partida-atual`
3. Confirme que a API está respondendo

### Erro: "Você não está nesta partida"
**Causa**: SteamID do jogador não está na configuração da partida

**Solução**: 
1. Verifique se o SteamID está correto no site
2. Confirme que está usando SteamID64
3. Teste o endpoint manualmente

### Sistema não inicia após 10 ready
**Verificar**:
1. Logs do console: `[Brics] [Mix]`
2. API está respondendo?
3. Todos os 10 jogadores da config deram !mix?

### Jogador deu !mix mas não conta
**Causa**: SteamID diferente do configurado

**Solução**:
1. Console: verifique o SteamID do jogador nos logs
2. Compare com o configurado na API
3. Atualize a configuração se necessário

## 💡 Dicas

### Para Administradores
- ✅ Teste a API antes de começar
- ✅ Verifique que todos os mapas estão instalados
- ✅ Configure CVARs importantes
- ✅ Monitore os logs durante o primeiro MIX

### Para Jogadores
- ✅ Digite !mix assim que estiver pronto
- ✅ Use !falta para ver quem está faltando
- ✅ Aguarde todos darem ready antes de sair

### Para Desenvolvedores
- ✅ SteamID deve ser string no formato "76561198XXXXXXXXX"
- ✅ API deve retornar JSON válido
- ✅ CVARs são aplicadas via Server.ExecuteCommand
- ✅ Mudança de mapa usa changelevel

## 📈 Estatísticas e Monitoramento

### Logs Importantes
```
[Brics] Sistema MIX: ATIVO
[Brics] Partida ID: 2168
[Brics] [Mix] MIX iniciado para partida #2168
[Brics] [Mix] {jogador} deu ready (X/10)
[Brics] [Mix] Iniciando partida #2168
[Brics] [Mix] Partida iniciada com sucesso
```

### Comandos de Debug
```bash
# Ver logs em tempo real
tail -f csgo/logs/latest.log | grep "Mix"

# Testar API manualmente
curl https://brics.pt/sala/partida-id-2168

# Ver configuração atual
cat csgo/addons/counterstrikesharp/configs/plugins/Brics/Brics.json
```

## 🔄 Workflow do Sistema

```
ANTES DA PARTIDA:
1. Admin configura partida no site (match_id: 2168)
2. Admin configura match_id no Brics.json
3. Plugin carrega (lê match_id)
4. Sistema MIX fica aguardando

DURANTE O READY:
5. Jogador 1 digita !mix → "1/10 prontos"
6. Jogador 2 digita !mix → "2/10 prontos"
...
14. Jogador 10 digita !mix → "10/10 prontos"

INICIO AUTOMÁTICO:
15. Sistema detecta 10/10
16. Aplica CVARs configuradas
17. Aguarda 3 segundos
18. Executa changelevel para o mapa
19. Jogadores entram no novo mapa
20. Times são organizados automaticamente
```

## 🎮 Integração com Outros Sistemas

### Sistema de Cargos
- ✅ Continua funcionando normalmente
- ✅ VIPs/CEOs mantém suas tags
- ✅ Permissões são preservadas

### Sistema de Chat
- ✅ Chat customizado continua ativo
- ✅ Cores por cargo mantidas

### Sistema de Skins
- ✅ Cooldowns continuam aplicados
- ✅ VIPs mantém acesso ilimitado

---

**Versão:** 2.4.0  
**Compatível com:** CounterStrikeSharp 2.0+  
**Status:** Estável ✅
