# DemoDocument

Documentacao do modulo de gravacao de demos CSTV/GOTV do plugin Brics.

## Objetivo

O `DemoManager` e responsavel por iniciar e parar gravacoes de demos das partidas CS2 usando comandos do servidor via CounterStrikeSharp.

O modulo nao faz renderizacao de highlights. Nesta etapa ele apenas:

- inicia a gravacao da demo;
- para a gravacao no fim da partida;
- gera um nome seguro para o arquivo;
- envia os dados da demo para uma API, quando configurada.

## Configuracao

Adicione ou ajuste os valores em `Cvars/BricsCvars.cs` e recompile o plugin:

```csharp
public const bool DemoEnabled = true;
public const string DemoPrefix = "brics";
public const string DemoApiUrl = "https://seudominio.com/api/demos";
public const string DemoApiToken = "TOKEN_SECRETO";
public const bool DemoAutoRecord = true;
```

### Campos

- `DemoEnabled`: ativa ou desativa o sistema de demos.
- `DemoPrefix`: prefixo usado no nome do arquivo da demo.
- `DemoApiUrl`: endpoint que recebera os dados da demo quando a gravacao parar.
- `DemoApiToken`: token enviado no header `Authorization: Bearer TOKEN`.
- `DemoAutoRecord`: inicia e para gravacao automaticamente junto com a partida live.

## Nome da Demo

O nome e gerado com:

- prefixo configurado;
- data e hora;
- mapa;
- ID da partida, quando existir.

Exemplo:

```txt
brics_2026-07-08_14-30_de_mirage_match_123.dem
```

Por seguranca, o nome e sanitizado:

- remove espacos;
- remove caracteres invalidos;
- permite apenas letras, numeros, `_` e `-`;
- remove `/`, `\` e `..`.

## Comandos

Os comandos abaixo podem ser usados pelo console do servidor ou por administradores no jogo.

```txt
css_demostart [matchId] [map]
css_demostop
css_demostatus
```

### css_demostart

Inicia uma gravacao manual.

Se `matchId` e `map` nao forem informados, o plugin tenta usar a partida MIX atual e o mapa atual.

Exemplo:

```txt
css_demostart 123 de_mirage
```

### css_demostop

Para a gravacao atual.

Depois de parar, se `demo_api_url` estiver configurada, o plugin envia os dados para a API.

### css_demostatus

Mostra se existe uma demo sendo gravada e qual e o nome atual.

## Permissao

Jogadores precisam ter cargo admin reconhecido pelo sistema de cargos do Brics.

Atualmente sao aceitos os cargos:

- `3`
- `4`
- `6`

O console do servidor tambem pode executar os comandos.

## Fluxo Automatico

Quando `demo_auto_record` estiver `true`, a gravacao e integrada ao fluxo live da partida.

### Inicio da Partida

O ponto automatico de inicio fica em:

```txt
Managers/MatchRoundLiveManager.cs
```

Metodo:

```csharp
StartLive(MatchApiResponse config, bool team1IsCT)
```

Chamada:

```csharp
_demoManager?.StartDemo(config.MatchId.ToString(), mapName);
```

### Fim da Partida

O ponto automatico de parada fica em:

```txt
Managers/MatchRoundLiveManager.cs
```

Metodo:

```csharp
StopLive()
```

Chamada:

```csharp
_demoManager?.StopDemo();
```

O evento de fim da partida chama `StopLive()` em:

```txt
Managers/GameEventManager.cs
```

Metodo:

```csharp
OnMatchEnd()
```

## API

Quando uma demo e parada e `demo_api_url` esta configurada, o plugin envia um POST JSON.

Payload:

```json
{
  "demo_name": "brics_2026-07-08_14-30_de_mirage_match_123.dem",
  "match_id": "123",
  "map": "de_mirage",
  "status": "disponivel"
}
```

Header de autenticacao, quando `demo_api_token` estiver configurado:

```txt
Authorization: Bearer TOKEN
```

## Prompt para Criar a Rota Backend

Use o prompt abaixo para orientar um agente a implementar a rota que recebe os dados da demo:

```txt
Voce e um agente de desenvolvimento backend. Crie uma rota HTTP para receber o registro de demos gravadas pelo plugin Brics de CS2.

Contexto:
O plugin Brics envia um POST JSON quando uma demo CSTV/GOTV termina de gravar. A rota deve receber os dados, validar o token Bearer, validar o payload e salvar o registro no backend.

Endpoint sugerido:
POST /api/demos

Autenticacao:
O plugin envia o token no header:

Authorization: Bearer TOKEN

Requisitos:

1. Criar uma rota POST para receber o JSON:

{
  "demo_name": "brics_2026-07-08_14-30_de_mirage_match_123.dem",
  "match_id": "123",
  "map": "de_mirage",
  "status": "disponivel"
}

2. Validar o header Authorization.
   - Se nao existir, retornar HTTP 401.
   - Se o token for invalido, retornar HTTP 403.

3. Validar o payload.
   - demo_name e obrigatorio.
   - match_id e obrigatorio quando a demo pertence a uma partida.
   - map e obrigatorio.
   - status deve aceitar inicialmente "disponivel".
   - demo_name nao pode conter /, \ ou ...
   - demo_name deve terminar com .dem.

4. Salvar no banco uma entidade/tabela de demos com campos equivalentes a:
   - id
   - demo_name
   - match_id
   - map
   - status
   - created_at
   - updated_at

5. Se ja existir uma demo com o mesmo demo_name, atualizar o registro existente em vez de duplicar.

6. Retornar sucesso em JSON:

{
  "success": true,
  "demo_name": "brics_2026-07-08_14-30_de_mirage_match_123.dem"
}

7. Em erro de validacao, retornar HTTP 422 com mensagens claras.

8. Registrar logs para:
   - demo recebida;
   - token invalido;
   - erro de validacao;
   - erro ao salvar no banco.

Importante:
Nao implementar upload do arquivo .dem nesta etapa. Esta rota recebe apenas os metadados da demo gerados pelo plugin. O arquivo fisico da demo continua no servidor CS2/CSTV.

Entregue:
- codigo completo da rota;
- validacao do token;
- modelo/DTO de entrada;
- migracao ou schema da tabela, se o projeto usar banco;
- exemplo de request curl;
- exemplo de resposta de sucesso e de erro.
```

## Arquivos

- `Managers/IDemoManager.cs`: contrato do modulo de demos.
- `Managers/DemoManager.cs`: implementacao da gravacao, sanitizacao e envio para API.
- `Brics.cs`: configuracao, inicializacao do manager e comandos admin.
- `Managers/MatchRoundLiveManager.cs`: inicio e parada automatica no fluxo live.
- `Managers/GameEventManager.cs`: parada da demo quando o fim da partida e detectado.
- `Cvars/BricsCvars.cs`: configuracao interna do plugin.
