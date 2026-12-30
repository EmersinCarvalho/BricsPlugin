# Instalação do Plugin Brics

## Configuração interna

Todas as configurações são lidas exclusivamente de `Cvars/BricsCvars.cs` e
compiladas dentro da DLL. O plugin não cria nem lê `Brics.json`.

Antes de compilar, ajuste as URLs, tokens e opções necessárias:

```csharp
public const string ApiUrl = "https://api.mixcs2.pt/api/cargos";
public const int MinPlayersReady = 10;
```

Compile o projeto:

```powershell
dotnet build Brics.csproj -c Release
```

Qualquer alteração exige uma nova compilação e a substituição da DLL instalada.

O servidor MIX não exige recompilação. Após instalar, entre com cargo 3 ou 6 e use
`!addserver <id>` uma vez. A escolha fica persistida separadamente por porta.
O arquivo fica em `csgo/addons/counterstrikesharp/data/Brics/server-selection-<porta>.json`.
Arquivos gravados pelas versões anteriores em `game/addons/...` ou
`csgo/csgo/addons/...` são migrados automaticamente para a pasta correta na
primeira inicialização se ainda não houver arquivo no destino.

Se o diretório do jogo informado pelo servidor for `game/` e existirem IDs
diferentes em `game/addons/...` e `game/csgo/addons/...` para a mesma porta,
o plugin usa o arquivo válido com a data de modificação mais recente. Em
caso de empate, prefere `game/csgo/addons/...`. Confira o ID e o caminho
no console em `[Brics] [Server] Selecao restaurada`, especialmente após
restaurar um backup. Para corrigir a escolha, use `!addserver <id>` antes
da partida.

## Instalação no servidor CS2

Copie a DLL compilada para:

```text
csgo/addons/counterstrikesharp/plugins/Brics/Brics.dll
```

A estrutura final deve ser:

```text
csgo/
└── addons/
    └── counterstrikesharp/
        └── plugins/
            └── Brics/
                └── Brics.dll
```

Reinicie o servidor ou recarregue diretamente o plugin:

```text
css_plugins reload Brics
```

## Verificação

Use `css_plugins list`. O console também deve informar:

```text
[Brics] Iniciando plugin Brics v2.4.10 (Sistema MIX)
[Brics] DLL carregada: .../plugins/Brics/Brics.dll
[Brics] Configuração interna carregada de Cvars/BricsCvars.cs
[Brics] Plugin carregado com sucesso!
```
