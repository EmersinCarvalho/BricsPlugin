# Sistema de demos

O `DemoManager` controla a gravação SourceTV, valida o arquivo gerado e,
quando configurado, envia o `.dem` para uma API.

## Configuração

Os valores ficam em `Cvars/BricsCvars.cs`:

```csharp
public const bool DemoEnabled = true;
public const bool DemoAutoRecord = true;
public const string DemoFolder = "Brics/demos";
public const string DemoApiUrl = "";
public const string DemoApiToken = "";
```

- `DemoEnabled`: habilita gravações automáticas e manuais.
- `DemoAutoRecord`: inicia e encerra a demo junto com a partida live.
- `DemoFolder`: subpasta segura dentro de `counterstrikesharp/data`.
- `DemoApiUrl`: endpoint que recebe o arquivo; vazio mantém apenas a cópia local.
- `DemoApiToken`: token Bearer opcional.

Após alterar esses valores, recompile e reinstale a DLL.

## Local dos arquivos

Com a configuração padrão, as demos são gravadas em:

```text
csgo/addons/counterstrikesharp/data/Brics/demos
```

Se já existir uma demo com o mesmo nome, ela é movida para a subpasta
`archive` com data e hora, evitando perda ou uma confirmação falsa baseada
em um arquivo antigo.

## Nome da demo

O nome automático usa `matchid`, o primeiro item de `maplist` e os nomes de
`team1` e `team2` recebidos da API:

```text
Id-121-de_mirage-TIME-☛Lapiz da Silva☚vsTIME-BLACK SPERM.dem
```

Espaços e Unicode são preservados. Caracteres perigosos para caminhos ou
comandos são removidos.

## Fluxo automático

1. Ao entrar em live, o plugin verifica se o HLTV/SourceTV está conectado.
2. Se necessário, reinicia o SourceTV dinamicamente e aguarda até 5 segundos.
3. Executa `tv_record` com o caminho da pasta dedicada.
4. Aguarda até 10 segundos pela criação de um arquivo com conteúdo.
5. Somente depois disso o estado muda de `preparando` para `gravando`.
6. No fim do live, troca de mapa, reset ou unload, executa `tv_stoprecord`.
7. Aguarda o tamanho do arquivo estabilizar e confirma que ele não está vazio.
8. Se `DemoApiUrl` estiver preenchida, inicia o upload em segundo plano.

O upload não bloqueia a gravação do próximo mapa de uma série.

## Upload para a API

O endpoint recebe `multipart/form-data`, não JSON puro.

| Campo | Conteúdo |
| --- | --- |
| `demo` | Arquivo `.dem` (`application/octet-stream`) |
| `demo_name` | Nome final do arquivo |
| `match_id` | ID da partida |
| `map` | Mapa gravado |
| `team1` | Nome do primeiro time |
| `team2` | Nome do segundo time |
| `status` | `disponivel` |

Quando configurado, o token é enviado como:

```text
Authorization: Bearer TOKEN
```

São feitas até três tentativas de upload. Em qualquer falha, o arquivo local
é preservado e o caminho aparece no console.

Use `DEMO-UPLOAD-API-PROMPT.md` como especificação para o agente que
implementará o endpoint no site.

## Comandos

- `css_demostart`: usa a partida atual da API e inicia uma demo manual.
- `css_demostart <matchId> <map>`: inicia sem nomes dos times.
- `css_demostop`: encerra e inicia a validação do arquivo.
- `css_demostatus`: informa preparação, gravação, finalização ou upload.

Os comandos podem ser usados pelo console ou por jogadores com cargo
administrativo reconhecido pelo plugin.
