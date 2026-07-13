# Prompt para criar a API de jogadores que deram fila e nao entraram

Copie e cole todo o prompt abaixo no agente que tem acesso ao codigo do site/API.

## Prompt

Voce e um agente de desenvolvimento backend trabalhando no site que ja possui a API de ranks do plugin Brics para CS2.

Implemente uma API para registrar os jogadores que estavam escalados para uma partida, mas nao entraram porque nao usaram o comando `!mix` no servidor.

Analise primeiro a arquitetura, framework, autenticacao, banco de dados, migrations, models, controllers/routes, services e padroes ja existentes no projeto. Reutilize o mesmo estilo e a mesma autenticacao Bearer usada pelo endpoint existente:

```http
POST /api/ranks/matches/end
```

Nao altere nem quebre o endpoint de estatisticas existente.

### Nova rota

Crie o endpoint:

```http
POST /api/ranks/matches/no-shows
Authorization: Bearer TOKEN_SECRETO
Content-Type: application/json
```

Use o mesmo token e o mesmo mecanismo de autenticacao do endpoint `/api/ranks/matches/end`.

Se o token estiver ausente ou incorreto, retorne HTTP `401`:

```json
{
  "success": false,
  "message": "Unauthorized"
}
```

### Payload enviado pelo plugin

A rota deve aceitar este formato:

```json
{
  "match_id": 2323,
  "reason": "new_match_detected",
  "detected_at": "2026-07-13T18:30:00Z",
  "players": [
    {
      "steam_id": "76561198000000001",
      "name": "Jogador 1"
    },
    {
      "steam_id": "76561198000000002",
      "name": "Jogador 2"
    }
  ]
}
```

O campo `reason` pode ter estes valores:

- `new_match_detected`: a API de partidas passou a devolver outro `matchid` antes da partida anterior comecar;
- `forced_start`: um administrador usou `!start` antes de todos os jogadores usarem `!mix`.

### Validacoes

Valide obrigatoriamente:

- `match_id` deve ser um inteiro positivo;
- `reason` deve ser `new_match_detected` ou `forced_start`;
- `detected_at` deve ser uma data ISO 8601 valida;
- `players` deve ser um array nao vazio;
- cada jogador deve possuir `steam_id` e `name`;
- `steam_id` deve ser uma string numerica valida, com no maximo 32 caracteres;
- `name` deve ser uma string nao vazia, com no maximo 255 caracteres;
- remova jogadores duplicados no mesmo payload usando `steam_id` como chave;
- nao confie em nomes de campos adicionais enviados pelo cliente.

Se houver erro de validacao, retorne HTTP `422` seguindo o padrao de erros ja usado pelo site. Exemplo:

```json
{
  "success": false,
  "message": "Validation error",
  "errors": {}
}
```

### Banco de dados

Crie uma migration para a tabela `deram_fila_e_nao_entraram`. A migration deve criar a tabela apenas se ela ainda nao existir.

Use uma estrutura equivalente a esta, adaptando os tipos e a sintaxe ao banco/framework do projeto:

```sql
CREATE TABLE IF NOT EXISTS deram_fila_e_nao_entraram (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  match_id BIGINT NOT NULL,
  steam_id VARCHAR(32) NOT NULL,
  name VARCHAR(255) NOT NULL,
  reason VARCHAR(32) NOT NULL,
  detected_at DATETIME NOT NULL,
  created_at TIMESTAMP NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at TIMESTAMP NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  UNIQUE KEY unique_match_player (match_id, steam_id),
  INDEX idx_steam_id (steam_id),
  INDEX idx_match_id (match_id),
  INDEX idx_detected_at (detected_at)
);
```

Requisitos da tabela:

- um registro representa um jogador ausente em uma partida;
- a combinacao `match_id + steam_id` deve ser unica;
- deve ser possivel pesquisar por `match_id`, `steam_id` e `detected_at`;
- nao crie foreign key para a tabela de partidas, pois a partida pode ainda nao ter sido salva pela API de estatisticas quando o faltoso for enviado.

### Persistencia e idempotencia

Processe o payload inteiro dentro de uma transacao.

Para cada jogador, realize um `upsert` usando `match_id + steam_id` como chave unica:

- se ainda nao existir, criar o registro;
- se ja existir, atualizar `name`, `reason`, `detected_at` e `updated_at`;
- nunca criar duplicados quando o plugin repetir uma requisicao;
- se qualquer registro falhar, desfazer toda a transacao.

### Respostas

Quando salvar corretamente, retorne HTTP `200`:

```json
{
  "success": true,
  "message": "No-shows saved",
  "match_id": 2323,
  "players_processed": 2
}
```

Para JSON invalido ou validacao incorreta, use HTTP `422`.

Para falha inesperada no banco ou servidor, registre o erro internamente e retorne HTTP `500` sem expor stack trace:

```json
{
  "success": false,
  "message": "Internal server error"
}
```

### Seguranca e logs

- mantenha o token em variavel de ambiente, usando a mesma configuracao segura da API de ranks;
- nunca grave o Bearer token nos logs;
- nao exponha stack trace, SQL ou dados internos em producao;
- registre `match_id`, quantidade de jogadores processados e resultado da operacao;
- sanitize os dados antes de registrar nomes de jogadores em logs;
- use queries parametrizadas ou o ORM do projeto.

### Testes obrigatorios

Crie testes automatizados cobrindo pelo menos:

1. requisicao valida com um jogador;
2. requisicao valida com varios jogadores;
3. token ausente;
4. token incorreto;
5. `match_id` invalido;
6. `reason` invalido;
7. `players` vazio;
8. jogador sem `steam_id`;
9. jogador sem `name`;
10. dois jogadores repetidos no mesmo payload;
11. reenvio do mesmo `match_id + steam_id` sem duplicar registro;
12. atualizacao do nome no reenvio;
13. rollback da transacao em caso de falha.

### Entrega

Implemente, sem entregar apenas exemplos ou pseudocodigo:

- migration completa;
- model/entity correspondente;
- validacao/request schema;
- controller/handler da rota;
- service ou repository, se esse for o padrao do projeto;
- registro da rota;
- testes automatizados;
- atualizacao curta da documentacao da API.

Ao finalizar:

1. execute a migration em ambiente de desenvolvimento/teste;
2. execute os testes relevantes;
3. informe todos os arquivos criados ou alterados;
4. informe o comando necessario para aplicar a migration em producao;
5. mostre um exemplo `curl` funcional para testar a rota;
6. nao altere o formato esperado pelo plugin Brics descrito neste prompt.
