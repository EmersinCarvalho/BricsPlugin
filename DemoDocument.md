# DemoDocument

Documentacao do modulo de gravacao de demos CSTV/GOTV do plugin Brics.

## Objetivo

O `DemoManager` e responsavel por iniciar e parar gravacoes de demos das partidas CS2 usando comandos do servidor via CounterStrikeSharp.

O modulo nao faz renderizacao de highlights. Nesta etapa ele apenas:

- inicia a gravacao da demo;
- para a gravacao no fim da partida;
- gera um nome seguro para o arquivo;
- copia a demo para uma pasta local do servidor;
- mantem no maximo 7 demos locais, removendo a mais antiga;
- envia os dados da demo para uma API, quando configurada.

## Configuracao

Adicione ou ajuste as chaves abaixo no arquivo de configuracao do plugin:

```json
{
  "demo_enabled": true,
  "demo_prefix": "brics",
  "demo_api_url": "https://seudominio.com/api/demos",
  "demo_api_token": "TOKEN_SECRETO",
  "demo_auto_record": true,
  "demo_server_storage_enabled": true,
  "demo_server_storage_folder": "demos",
  "demo_server_storage_max_files": 7
}
```

### Campos

- `demo_enabled`: ativa ou desativa o sistema de demos.
- `demo_prefix`: prefixo usado no nome do arquivo da demo.
- `demo_api_url`: endpoint que recebera os dados da demo quando a gravacao parar.
- `demo_api_token`: token enviado no header `Authorization: Bearer TOKEN`.
- `demo_auto_record`: inicia e para gravacao automaticamente junto com a partida live.
- `demo_server_storage_enabled`: ativa ou desativa a copia local da demo no servidor.
- `demo_server_storage_folder`: pasta local onde as demos serao guardadas. Se for caminho relativo, sera criada dentro da pasta do plugin.
- `demo_server_storage_max_files`: quantidade maxima de demos mantidas localmente. O padrao e `7`.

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

Depois de parar:

- se `demo_server_storage_enabled` estiver ativo, o plugin tenta copiar a demo para a pasta local configurada;
- se `demo_api_url` estiver configurada, o plugin envia os dados para a API.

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

## Armazenamento Local no Servidor

O armazenamento local e feito por um modulo separado:

```txt
Managers/DemoStorageManager.cs
```

Esse modulo e responsavel apenas por:

- localizar a demo gerada pelo `tv_record`;
- copiar a demo para a pasta configurada em `demo_server_storage_folder`;
- manter no maximo `demo_server_storage_max_files` arquivos `.dem`;
- apagar a demo mais antiga quando o limite for ultrapassado.

Por padrao, a pasta e:

```txt
demos
```

Como o caminho e relativo, ela sera criada dentro da pasta do plugin. Para usar uma pasta absoluta do servidor, configure um caminho completo em `demo_server_storage_folder`.

Exemplo:

```json
{
  "demo_server_storage_enabled": true,
  "demo_server_storage_folder": "demos",
  "demo_server_storage_max_files": 7
}
```

Observacao: o CS2/CSTV ainda e quem cria o arquivo original da demo quando o comando `tv_record` e executado. O `DemoStorageManager` faz uma copia de seguranca para a pasta configurada depois do `tv_stoprecord`.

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
Nao implementar upload do arquivo .dem nesta etapa. Esta rota recebe apenas os metadados da demo gerados pelo plugin. O arquivo fisico da demo continua no servidor CS2/CSTV e uma copia local pode ser mantida pelo DemoStorageManager.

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
- `Managers/IDemoStorageManager.cs`: contrato do modulo de armazenamento local.
- `Managers/DemoStorageManager.cs`: copia local da demo e retencao de arquivos antigos.
- `Brics.cs`: configuracao, inicializacao do manager e comandos admin.
- `Managers/MatchRoundLiveManager.cs`: inicio e parada automatica no fluxo live.
- `Managers/GameEventManager.cs`: parada da demo quando o fim da partida e detectado.
- `Brics.json.example`: exemplo de configuracao.
