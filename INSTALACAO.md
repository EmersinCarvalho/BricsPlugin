# Instalação do Plugin Brics

## Configuração interna

Todas as configurações ficam em `Cvars/BricsCvars.cs` e são compiladas junto
com o plugin. O Brics não cria nem lê um `Brics.json` fora da pasta do plugin.

Antes de compilar, ajuste as URLs, tokens e opções necessárias:

```csharp
public const bool Enabled = true;
public const string ApiUrl = "https://mixcs2.pt/api/cargos";
public const string ApiToken = "";
public const string MatchApiUrl = "https://mixcs2.pt/sala/partida-id-1";
public const string MatchApiToken = "";
public const int MinPlayersReady = 10;
```

Compile o projeto:

```powershell
dotnet build Brics.csproj -c Release
```

Como a configuração faz parte da DLL, qualquer alteração exige uma nova
compilação e a substituição da DLL instalada.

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

Reinicie o servidor ou recarregue o plugin pelo console:

```text
css_plugins reload Brics
```

## Verificação

Use `css_plugins list`. O console do servidor também deve informar:

```text
[Brics] Configuração interna: Cvars/BricsCvars.cs
[Brics] Plugin carregado com sucesso!
```

O comando `css_brics_reload` apenas explica o processo de alteração; ele não
recarrega valores em tempo de execução, pois eles estão embutidos na DLL.
