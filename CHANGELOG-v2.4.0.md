# Changelog - Versão 2.4.0

## 🔒 Sistema de Bloqueio de Conexão

### 📋 Descrição
Sistema que **bloqueia jogadores sem cargo** de se conectarem ao servidor. Se o jogador nunca visitou e fez login no site BRICS, ele não terá um cargo registrado e será automaticamente desconectado com uma mensagem explicativa.

### ⚙️ Como Funciona
1. Jogador tenta se conectar ao servidor
2. Plugin verifica se o SteamID do jogador existe no banco de dados BRICS
3. Se **NÃO EXISTE** → Jogador é desconectado com mensagem
4. Se **EXISTE** → Jogador pode entrar normalmente

### 📝 Mensagem Exibida ao Jogador
```
Você precisa registrar-se no site BRICS antes de jogar!
Visite nosso site e faça login com sua conta Steam.
```

### 🎯 Objetivo
- **Forçar registro:** Todos os jogadores devem se registrar no site antes de jogar
- **Controle:** Apenas jogadores cadastrados podem acessar o servidor
- **Segurança:** Impede acesso de jogadores não identificados
- **Banco de dados limpo:** Todos os jogadores no servidor estão no sistema BRICS

### 🔧 Detalhes Técnicos

#### Implementação
- **Localização:** `Managers/CargoManager.cs` → método `ApplyRankToPlayer()`
- **Verificação:** Após carregar dados da API, verifica se `GetPlayerRank()` retorna `null`
- **Ação:** `Server.ExecuteCommand($"kickid {player.UserId} \"mensagem\"")`

#### Timing
```
1. OnClientConnected
   ↓
2. Timer 2s → ProcessPlayerRank
   ↓
3. UpdateRanksFromApi (se necessário)
   ↓
4. ApplyRankToPlayer
   ↓
5. Verificação: cargo.HasValue?
   ├─ SIM → Aplica codinome/tag
   └─ NÃO → KICK com mensagem
```

#### Log no Console
```
[Brics] [RankManager] ⚠ CARGO NÃO ENCONTRADO para Player123 (SteamID: 76561...)
[Brics] [RankManager] Total de cargos no cache: 42
[Brics] [RankManager] 🚫 Desconectando jogador sem cargo registrado...
```

### 📊 Casos de Uso

| Cenário | Ação |
|---------|------|
| Jogador novo (nunca visitou site) | ❌ Bloqueado |
| Jogador registrado (cargo 1-6) | ✅ Liberado |
| Jogador que perdeu cargo no site | ❌ Bloqueado (até resolver) |
| Bot | ✅ Ignorado (verificação não aplicada) |

### 💡 Benefícios
1. **100% de jogadores cadastrados:** Ninguém joga sem estar no sistema
2. **Dados completos:** Todos os players têm SteamID vinculado ao site
3. **Facilita gestão:** Admins podem gerenciar todos via painel web
4. **Promove engajamento:** Jogadores devem visitar o site para jogar
5. **Previne anonimato:** Todos são rastreáveis no banco de dados

### ⚠️ Considerações

#### Para Jogadores
- **Primeira vez:** Deve acessar o site BRICS e fazer login com Steam
- **Após registro:** Já pode se conectar normalmente ao servidor
- **Perda de cargo:** Se cargo for removido no site, não conseguirá mais entrar

#### Para Administradores
- **API deve estar funcionando:** Se a API não responder, o comportamento é indefinido
- **Cache de 5 minutos:** Alterações no site podem demorar até 5min para refletir
- **Comando manual:** Use `!vips` ou `css_cargo_update` para forçar atualização

### 🔄 Integração com Outros Sistemas

#### Funciona em conjunto com:
- ✅ **Sistema de Cargos:** Verifica dados da API BRICS
- ✅ **Sistema de Cooldown de Skins:** Jogadores sem cargo nem chegam a conectar
- ✅ **Sistema de Codinomes:** Apenas jogadores registrados recebem tags
- ✅ **Chat Manager:** Cores de chat aplicadas apenas para jogadores válidos

### 📈 Fluxo de Experiência

```
JOGADOR NOVO:
1. Tenta conectar ao servidor
2. ❌ "Você precisa registrar-se no site BRICS..."
3. Acessa site e faz login com Steam
4. Sistema BRICS cria cargo padrão (Cargo 1 - MEMBRO)
5. Retorna ao servidor
6. ✅ Conectado com sucesso!

JOGADOR REGISTRADO:
1. Conecta ao servidor
2. Sistema verifica cargo na API
3. ✅ Cargo encontrado → Aplica codinome (se tiver)
4. Joga normalmente
```

### 🎮 Exemplo Real

**Console do Servidor:**
```
[Brics] Jogador conectado: NovoPlayer
[Brics] Processando cargo para: NovoPlayer
[Brics] [RankManager] ProcessPlayerRank para: NovoPlayer (SteamID: 76561198...)
[Brics] [RankManager] Cache válido, aplicando cargo...
[Brics] [RankManager] ⚠ CARGO NÃO ENCONTRADO para NovoPlayer
[Brics] [RankManager] 🚫 Desconectando jogador sem cargo registrado...
```

**Jogador vê:**
```
Disconnected from server
Reason: Você precisa registrar-se no site BRICS antes de jogar!
        Visite nosso site e faça login com sua conta Steam.
```

---

## 🎯 Resumo da Versão 2.4.0

### Novidades
- ✅ **Bloqueio automático** de jogadores sem cargo no banco de dados
- ✅ **Mensagem clara** explicando o que fazer
- ✅ **Logs detalhados** para monitoramento de admins
- ✅ **Segurança aumentada** - 100% dos jogadores identificados

### Arquivos Modificados
- `Managers/CargoManager.cs` - Adicionado kick no método `ApplyRankToPlayer()`
- `Brics.cs` - Versão atualizada para 2.4.0

### Compatibilidade
- ✅ CounterStrikeSharp 2.0+
- ✅ CS2
- ✅ .NET 8.0
- ✅ Compatível com v2.3.0 e anteriores

---

**Data:** 05/05/2026  
**Versão:** 2.4.0  
**Tipo:** Feature (Segurança e Controle de Acesso)
