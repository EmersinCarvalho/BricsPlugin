# Prompt Para Criar API de Ranks no Site

Use este prompt para criar a API que recebera as estatisticas enviadas pelo plugin Brics do servidor CS2.

## Prompt

Crie uma API de ranks para meu site receber estatisticas de partidas CS2 enviadas por um plugin CounterStrikeSharp chamado Brics.

A API deve receber um `POST` autenticado com Bearer Token, salvar a partida, salvar as estatisticas individuais dos jogadores e permitir consultar ranking geral depois.

### Requisitos gerais

- Criar endpoint:

```http
POST /api/ranks/matches/end
```

- Usar header:

```http
Authorization: Bearer TOKEN_SECRETO
Content-Type: application/json
```

- Se o token estiver ausente ou errado, retornar:

```json
{
  "success": false,
  "message": "Unauthorized"
}
```

com status HTTP `401`.

- Se salvar corretamente, retornar:

```json
{
  "success": true,
  "message": "Match stats saved"
}
```

### Payload enviado pelo plugin

A API deve aceitar este formato:

```json
{
  "match_id": 123,
  "map": "de_inferno",
  "team1_name": "Time A",
  "team2_name": "Time B",
  "team1_is_ct_start": true,
  "started_at": "2026-06-13T15:00:00Z",
  "ended_at": "2026-06-13T15:45:00Z",
  "rounds_played": 22,
  "team1_rounds": 13,
  "team2_rounds": 9,
  "players": [
    {
      "steam_id": "76561198000000001",
      "name": "Jogador 1",
      "api_team": "team1",
      "kills": 20,
      "deaths": 12,
      "assists": 4,
      "headshots": 8,
      "damage": 2100,
      "plants": 1,
      "defuses": 0,
      "rounds_won": 13,
      "rounds_lost": 9
    }
  ]
}
```

### Validações

Validar:

- `match_id` obrigatorio;
- `map` obrigatorio;
- `team1_name` obrigatorio;
- `team2_name` obrigatorio;
- `started_at` obrigatorio;
- `ended_at` obrigatorio;
- `players` obrigatorio e deve ser array;
- cada player precisa ter `steam_id` e `name`;
- estatisticas numericas devem ser tratadas como inteiros e nunca negativas.

Se houver erro de validacao, retornar status `422`:

```json
{
  "success": false,
  "message": "Validation error",
  "errors": {}
}
```

### Banco de dados

Criar tabela `rank_mix`:

```sql
CREATE TABLE rank_mix (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  match_id BIGINT NOT NULL,
  map VARCHAR(64) NOT NULL,
  team1_name VARCHAR(255) NOT NULL,
  team2_name VARCHAR(255) NOT NULL,
  team1_is_ct_start BOOLEAN NOT NULL DEFAULT FALSE,
  started_at DATETIME NULL,
  ended_at DATETIME NULL,
  rounds_played INT NOT NULL DEFAULT 0,
  team1_rounds INT NOT NULL DEFAULT 0,
  team2_rounds INT NOT NULL DEFAULT 0,
  created_at TIMESTAMP NULL,
  updated_at TIMESTAMP NULL,
  UNIQUE KEY unique_match_id (match_id)
);
```

Criar tabela `cs_match_player_stats`:

```sql
CREATE TABLE cs_match_player_stats (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  cs_match_id BIGINT UNSIGNED NOT NULL,
  steam_id VARCHAR(32) NOT NULL,
  name VARCHAR(255) NOT NULL,
  api_team VARCHAR(32) NOT NULL,
  kills INT NOT NULL DEFAULT 0,
  deaths INT NOT NULL DEFAULT 0,
  assists INT NOT NULL DEFAULT 0,
  headshots INT NOT NULL DEFAULT 0,
  damage INT NOT NULL DEFAULT 0,
  plants INT NOT NULL DEFAULT 0,
  defuses INT NOT NULL DEFAULT 0,
  rounds_won INT NOT NULL DEFAULT 0,
  rounds_lost INT NOT NULL DEFAULT 0,
  created_at TIMESTAMP NULL,
  updated_at TIMESTAMP NULL,
  UNIQUE KEY unique_match_player (cs_match_id, steam_id),
  INDEX idx_steam_id (steam_id),
  FOREIGN KEY (cs_match_id) REFERENCES cs_matches(id) ON DELETE CASCADE
);
```

### Comportamento ao receber partida repetida

Se `match_id` ja existir:

- atualizar os dados da partida;
- apagar ou atualizar as estatisticas antigas dos jogadores;
- salvar os jogadores recebidos no payload atual.

Isso evita duplicar estatisticas caso o plugin envie novamente.

### Ranking geral

Criar endpoint:

```http
GET /api/ranks/leaderboard
```

Retornar ranking agregado por SteamID:

```json
{
  "success": true,
  "data": [
    {
      "steam_id": "76561198000000001",
      "name": "Jogador 1",
      "matches": 10,
      "kills": 180,
      "deaths": 120,
      "assists": 40,
      "headshots": 80,
      "damage": 19000,
      "plants": 5,
      "defuses": 2,
      "rounds_won": 130,
      "rounds_lost": 90,
      "kd": 1.5,
      "hs_percent": 44.44,
      "adr": 86.36
    }
  ]
}
```

Calculos:

- `matches`: total de partidas do jogador;
- `kd`: `kills / deaths`, se deaths for 0 usar kills;
- `hs_percent`: `headshots / kills * 100`, se kills for 0 usar 0;
- `adr`: `damage / (rounds_won + rounds_lost)`, se rounds for 0 usar 0.

Ordenar por:

1. kills desc;
2. kd desc;
3. damage desc.

### Ranking individual

Criar endpoint:

```http
GET /api/ranks/player/{steamId}
```

Retornar:

- totais agregados;
- ultimas 10 partidas;
- media de kills;
- media de dano;
- KD;
- HS%;
- ADR.

### Segurança

- O token deve ficar em variavel de ambiente, exemplo:

```env
BRICS_RANK_API_TOKEN=TOKEN_SECRETO
```

- Nunca aceitar requests sem token.
- Registrar logs de erro quando payload estiver invalido.
- Nao expor stack trace em producao.

### Observacao importante

O plugin nao usa banco de dados local. Ele apenas envia o JSON para esta API. Toda persistencia, ranking, historico e exibicao no site devem ser feitos pelo backend do site.

