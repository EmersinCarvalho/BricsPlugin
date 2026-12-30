# Estrutura Modular do Plugin Brics v2.2.3

## Visão Geral

O plugin Brics foi completamente reestruturado para seguir princípios de **modularização** e **escalabilidade**. Agora o código está organizado em módulos independentes que não dependem uns dos outros, facilitando manutenção e expansão.

## Arquitetura

```
Brics/
├── Models/                  # Modelos de dados
│   └── CargoModels.cs      # Modelos de API e enums de cargos
│
├── Managers/               # Gerenciadores (lógica de negócio)
│   ├── CargoManager.cs     # Gerencia cargos dos jogadores
│   ├── WelcomeManager.cs   # Gerencia boas-vindas
│   └── ChatManager.cs      # Gerencia mensagens de chat customizadas
│
├── Commands/               # Módulos de comandos
│   ├── CargoCommands.cs    # Comandos relacionados a cargos
│   ├── MapCommands.cs      # Comandos de troca de mapa
│   └── SystemCommands.cs   # Comandos do sistema (configuração, welcome)
│
└── Brics.cs                # Classe principal (coordenador)
```

## Princípios da Arquitetura

### 1. **Separação de Responsabilidades**
Cada módulo tem uma responsabilidade específica e bem definida:

- **Models**: Apenas estruturas de dados
- **Managers**: Lógica de negócio e gerenciamento de estado
- **Commands**: Processamento de comandos do usuário
- **Brics.cs**: Coordenação e inicialização

### 2. **Interfaces para Desacoplamento**
Todos os managers implementam interfaces (`ICargoManager`, `IWelcomeManager`, `IChatManager`), permitindo:
- Fácil substituição de implementações
- Testes unitários simplificados
- Redução de dependências diretas

### 3. **Injeção de Dependências**
Os módulos recebem suas dependências via construtor:
```csharp
public MapCommands(BasePlugin plugin, ICargoManager cargoManager)
{
    _plugin = plugin;
    _cargoManager = cargoManager;
}
```

### 4. **Módulos Independentes**
Cada módulo pode ser modificado sem afetar os outros. Por exemplo:
- Alterar `CargoManager` não afeta `WelcomeManager`
- Adicionar novos comandos não requer mudanças em `Brics.cs`
- Mudanças em `ChatManager` não afetam `MapCommands`
- Lógica de comandos de chat (`!vips`, `!atualizar`) está encapsulada em `CargoCommands`

### 5. **Brics.cs como Coordenador Minimalista**
`Brics.cs` apenas:
- Inicializa módulos
- Registra listeners
- Delega processamento aos módulos especializados
- Não contém lógica de negócio

## Fluxo de Inicialização

```
Brics.Load()
    ↓
InitializeManagers()
    ├── WelcomeManager (sempre ativo)
    ├── CargoManager (sempre ativo)
    └── ChatManager (sempre ativo)
    ↓
InitializeCommands()
    ├── MapCommands
    ├── CargoCommands
    └── SystemCommands
    ↓
RegisterListeners()
    ├── OnClientConnected
    ├── OnPlayerConnectFull
    └── Chat Listeners (say, say_team)
```

## Como Adicionar Novos Módulos

### Adicionar um novo Manager:

1. Crie a interface em `Managers/`:
```csharp
public interface INovoManager
{
    void MetodoExemplo();
}
```

2. Implemente a interface:
```csharp
public class NovoManager : INovoManager
{
    public NovoManager(/* dependências */)
    {
        // Inicialização
    }
    
    public void MetodoExemplo()
    {
        // Implementação
    }
}
```

3. Adicione em `Brics.cs`:
```csharp
private INovoManager? _novoManager;

private void InitializeManagers()
{
    // ... outros managers
    _novoManager = new NovoManager(/* dependências */);
    Console.WriteLine("[Brics] [Init] ✓ NovoManager inicializado");
}
```

### Adicionar novos Comandos:

1. Crie a classe em `Commands/`:
```csharp
public class NovosComandos
{
    public NovosComandos(/* dependências */)
    {
        // Inicialização
    }
    
    [ConsoleCommand("css_comando", "Descrição")]
    public void OnComando(CCSPlayerController? player, CommandInfo commandInfo)
    {
        // Implementação
    }
}
```

2. Adicione em `Brics.cs`:
```csharp
private NovosComandos? _novosComandos;

private void InitializeCommands()
{
    // ... outros comandos
    _novosComandos = new NovosComandos(/* dependências */);
    Console.WriteLine("[Brics] [Init] ✓ NovosComandos inicializado");
}
```

## Vantagens da Nova Estrutura

### ✅ Manutenibilidade
- Código organizado e fácil de navegar
- Mudanças localizadas não afetam todo o sistema
- Fácil identificar onde fazer alterações

### ✅ Escalabilidade
- Adicionar novos recursos sem modificar código existente
- Módulos podem ser desenvolvidos independentemente
- Fácil de expandir funcionalidades

### ✅ Testabilidade
- Cada módulo pode ser testado isoladamente
- Interfaces facilitam criação de mocks
- Redução de acoplamento

### ✅ Reusabilidade
- Managers podem ser reutilizados em outros plugins
- Lógica de negócio separada da implementação
- Padrões consistentes em todo o código

## Comparação: Antes vs Depois

### Antes (v1.0.3):
- Código monolítico no `Brics.cs`
- Partial classes espalhadas
- Dependências circulares
- Difícil manutenção
- Mudanças arriscadas

### Depois (v2.0.0):
- Código modular e organizado
- Módulos independentes
- Dependências claras (injeção)
- Fácil manutenção
- Mudanças seguras e isoladas

## Módulos de Placar em Tempo Real (`LiveMatchCard`)

- `Models/LiveMatchStatePayload.cs`, `Models/LiveMatchTeamPayload.cs`, `Models/LiveMatchPlayerPayload.cs` — DTOs alinhados ao contrato `POST /sala/live-state`
- `Services/LiveMatchApiClient.cs` — Cliente HTTP reutilizável, validação HTTPS/token, backoff, `429 Retry-After` e fallback local do estado final
- `Managers/LiveMatchStateManager.cs` — Captura via `ILiveMatchGameStateProvider`, fila assíncrona limitada com coalescência, sequência monotónica persistente (`live_state_seq/`) e recuperação periódica
- `docs/live-match/` — Documentação modular (`01-arquitetura.md` a `05-instalacao.md`)

## Notas Importantes

1. **Compatibilidade**: A funcionalidade do plugin permanece a mesma, apenas a estrutura interna mudou.

2. **Configuração**: Os valores ficam em `Cvars/BricsCvars.cs` e são embutidos na DLL durante a compilação.

3. **Comandos**: Todos os comandos continuam funcionando como antes.

4. **Performance**: A modularização não afeta a performance do plugin.

## Próximos Passos

Para continuar melhorando o plugin:

1. **Opcional:** implementar configuração dinâmica caso volte a existir a necessidade de alterar valores sem recompilar.
2. **Adicionar logs mais detalhados** para debug
3. **Criar testes unitários** para cada manager
4. **Adicionar mais comandos** conforme necessário
5. **Documentar APIs** dos managers para desenvolvedores externos

---

**Versão**: 2.0.0  
**Data**: Maio 2026  
**Autor**: Lapiz da Silva
