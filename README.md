# Brics - CS2 Plugin v2.4.10

Encerramento automatico de salas: veja [ROOM-CLOSE.md](ROOM-CLOSE.md) para
configurar o POST, token privado, fila persistente e retomada de entregas.

Plugin Brics para Counter-Strike 2 usando CounterStrikeSharp.
Sistema modular de boas-vindas, cargos VIP, gerenciamento de permissões e **Sistema MIX automático**!

## 🎯 Funcionalidades

### Sistema MIX Automático 🎮
- ✅ **Partidas automáticas** - A partida começa quando os 10 jogadores da API terminam de conectar
- ✅ **Integração com API** - Configuração de times, mapas e CVARs automática
- ✅ **Monitoramento contínuo** - Consulta a API a cada 10 segundos durante a espera e troca automaticamente se surgir outro `matchid`
- ✅ **Contador de conectados** - Mostra quantos jogadores da partida estão presentes (X/10)
- ✅ **Lista de faltantes** - Comando !falta mostra quem ainda não conectou
- ✅ **Mudança automática de mapa** - Quando todos conectam, muda para o mapa configurado
- ✅ **Aplicação de CVARs** - Hostname, regras e configurações aplicadas automaticamente

### Sistema de Boas-Vindas
- ✅ Mensagem de boas-vindas quando jogadores se conectam
- ✅ Mensagens no chat e/ou no centro da tela
- ✅ Cores personalizáveis
- ✅ Suporte a múltiplas linhas com `\n`
- ✅ Placeholder `{NOME}` para nome do jogador

### Sistema de Cargos (VIP/Admins)
- ✅ Integração com API para gerenciamento de cargos
- ✅ Tags customizadas no jogo (★VIP, ★CEO)
- ✅ Chat customizado com cores para VIPs e CEOs
- ✅ Controle de permissões para troca de mapas
- ✅ Atualização manual de cargos (!vips, !atualizar, !refresh)
- ✅ Sistema sempre ativo aguardando configurações

### Sistema de Controle de Skins 🔒
- ✅ Sistema de cooldown de 1 hora para comandos de skins
- ✅ Aplicado para cargos: MEMBRO (1), ADM (3) e MASTER (5)
- ✅ Jogadores VIP (2), ADM E VIP (4) e CEO (6) têm uso ilimitado
- ✅ Mensagens personalizadas de agradecimento para VIPs
- ✅ Mensagens informativas com tempo restante e incentivo VIP
- ✅ Sistema leve e sem impacto no servidor

### Sistema de Bloqueio de Conexão 🚫
- ✅ **Bloqueia jogadores sem cargo** de se conectarem ao servidor
- ✅ Apenas jogadores registrados no site BRICS podem jogar
- ✅ Mensagem clara explicando como se registrar
- ✅ Força todos os jogadores a terem conta no sistema
- ✅ 100% dos players do servidor identificados no banco de dados

### Comandos de Mapa
- ✅ Troca de mapas via chat (!de_dust2, !de_mirage, etc.)
- ✅ Restrição por cargo (ADM, ADM_E_VIP, CEO)

## 📦 Instalação

1. Certifique-se de que o CounterStrikeSharp está instalado no seu servidor CS2

2. Copie a DLL para:
   ```
   csgo/addons/counterstrikesharp/plugins/Brics/Brics.dll
   ```

3. Reinicie o servidor ou use:
   ```
   css_plugins load Brics
   ```

4. A configuração fica embutida na DLL e é lida de `Cvars/BricsCvars.cs`.
   O plugin não cria nem lê `Brics.json`.

## ⚙️ Configuração

### Configuração interna

Edite `Cvars/BricsCvars.cs` antes de compilar:

```csharp
public const bool Enabled = true;
public const string ApiUrl = "https://api.mixcs2.pt/api/cargos";
public const int MinPlayersReady = 10;
```

Depois execute `dotnet build -c Release`, substitua a DLL instalada e
recarregue o plugin. Alterações em `BricsCvars.cs` exigem recompilação.

### Parâmetros:

#### Boas-Vindas
- **Enabled**: Habilitar mensagem customizada (`true`/`false`)
- **MensagemBoasVindas**: Mensagem exibida (use `{NOME}` para nome do jogador)
- **MostrarNoChat**: Mostrar no chat (`true`/`false`)
- **MostrarNoCentro**: Mostrar no centro da tela (`true`/`false`)
- **CorMensagem**: Cor da mensagem (Green, Red, Blue, Gold, etc.)

#### Sistema de Cargos
- **ApiUrl**: URL da API de cargos (deixe vazio para desativar)
- **ApiToken**: Token de autenticação da API de cargos

#### Sistema MIX
- **Servidor MIX**: selecionado dentro do jogo com `!addserver <id>` pelos cargos 3 ou 6
- **MatchApiToken**: Token de autenticação da API de partidas (opcional)

**Nota**: O sistema busca automaticamente a partida atual via endpoint `/sala/partida-atual`

## 🎮 Comandos

### Comandos do Sistema MIX (Chat)
- `!falta` / `!missing` - Mostra quem ainda não conectou
- `!start` - Força administrativamente o início de uma partida já carregada
- `!addserver <id>` - Cargos 3 e 6 selecionam e salvam o servidor MIX desta instância
- `!ti` - Cargo 6 mostra todos os seus comandos administrativos

### Comandos de Chat (Jogadores)
- `!vips` - Atualiza seu cargo após compra VIP no site
- `!atualizar` / `!refresh` - Atualiza seu cargo manualmente
- `!de_mapname` - Troca o mapa (requer permissão ADM/CEO)

### Comandos de Console (Jogadores)
- `css_welcome` - Mostra novamente a mensagem de boas-vindas
- `css_cargo` - Verifica seu cargo atual
- `css_atualizar` / `css_refresh` - Atualiza seu cargo

### Comandos de Console (Admins/Server)
- `css_cargo [jogador]` - Verifica cargo de um jogador
- `css_cargos` - Lista todos os jogadores online e seus cargos
- `css_cargo_update` - Força atualização de todos os cargos da API
- `css_brics_reload` - Mostra como alterar a configuração interna

### Comandos de Teste (Dev)
- `css_testvip` - Aplica tag ★VIP para teste
- `css_testceo` - Aplica tag ★CEO para teste
- `css_removetag` - Remove a tag de teste

## 🏆 Sistema de Cargos

### Cargos Disponíveis:
1. **MEMBRO** (1) - Jogador comum
2. **VIP** (2) - Tag ★VIP, chat customizado azul
3. **ADM** (3) - Permissão para trocar mapas
4. **ADM_E_VIP** (4) - Tag ★VIP, chat customizado, permissão para trocar mapas
5. **MASTER** (5) - Cargo administrativo
6. **CEO** (6) - Tag ★CEO, chat customizado vermelho, todas as permissões

### Funcionalidades por Cargo:
- **Codinomes (Tags)**: VIP (2), ADM_E_VIP (4), CEO (6)
- **Chat Customizado**: VIP (2), ADM_E_VIP (4), CEO (6)
- **Trocar Mapas**: ADM (3), ADM_E_VIP (4), CEO (6)
- **Skins com Cooldown (1h)**: MEMBRO (1), ADM (3), MASTER (5)
- **Skins Ilimitadas**: VIP (2), ADM_E_VIP (4), CEO (6)

## 🔄 Sistema de Atualização

O sistema de cargos agora funciona apenas com atualização manual:

1. **Jogadores**: Use `!vips`, `!atualizar` ou `!refresh` no chat
2. **Admins**: Use `css_cargo_update` no console

**Importante**: Quando um jogador compra VIP no site, ele deve usar `!vips` para atualizar seu cargo no jogo!

## 🚫 Sistema de Bloqueio de Conexão

### Como Funciona:
1. Jogador tenta conectar ao servidor
2. Plugin verifica se o jogador está registrado no site BRICS
3. **Se NÃO estiver registrado** → Desconectado automaticamente
4. **Se estiver registrado** → Conecta normalmente

### Mensagem Exibida:
```
Você precisa registrar-se no site BRICS antes de jogar!
Visite nosso site e faça login com sua conta Steam.
```

### Para Jogadores Novos:
1. Acesse o site BRICS
2. Faça login com sua conta Steam
3. Sistema criará automaticamente seu cargo (MEMBRO)
4. Retorne ao servidor e conecte normalmente

### Benefícios:
- ✅ Todos os jogadores identificados no sistema
- ✅ Facilita gestão via painel web
- ✅ Promove engajamento com o site
- ✅ Segurança aumentada

## � Sistema MIX Automático

O Sistema MIX inicia automaticamente quando todos os jogadores definidos pela API estão conectados.

### Como Funciona:

1. **Configure no site BRICS:**
   - Crie uma partida com os 10 jogadores (5 vs 5) com seus SteamIDs
   - Configure o mapa e CVARs
   - Marque como "partida atual/ativa"

2. **Configure no servidor:**
   ```json
   {
     "match_api_url": "https://brics.pt"
   }
   ```

3. **Jogadores no servidor:**
   - Servidor pode estar em qualquer mapa
   - Basta cada jogador entrar normalmente; não existe etapa de ready
   - Sistema mostra progresso: "3/10 conectados"
   - Sistema mostra quem falta: "Aguardando: nD, mat, rMn..."
   - Quando os 10 jogadores estiverem conectados, o mapa da API é carregado automaticamente
   - Após a troca, a pré-faca exige que todos permaneçam conectados por alguns segundos antes de iniciar

### Exemplo Prático:

```
[Mix] Jogadores conectados: 1/10
[Mix] Aguardando: mat, rMn, Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM

[Mix] Jogadores conectados: 2/10
[Mix] Aguardando: rMn, Kas, ☛Lapiz da Silva☚, Xurupita, GN10, DaN, ๋Noveli, BLACK SPERM

... (continua até o 10º jogador conectar) ...

[Mix] Jogadores conectados: 10/10
[Mix] Todos conectados! Preparando a partida...
[Mix] Partida: ☛Lapiz da Silva☚ vs BLACK SPERM

(3 segundos depois o servidor muda para o mapa configurado)
```

### Comandos:

- **!falta** ou **!missing** - Ver quem ainda não conectou
- **!start** - Forçar o início (administrador)

### O que Acontece Automaticamente:

✅ Aplica todas as CVARs configuradas (hostname, mp_friendlyfire, etc.)  
✅ Muda para o mapa da partida (de_dust2, de_mirage, etc.)  
✅ Coloca jogadores nos times corretos (CT/TR)  
✅ Notifica todos os jogadores

### Benefícios:

- ⚡ **Início rápido** - Sem comandos de admin necessários
- 👥 **Direto** - Entrar no servidor já contabiliza o jogador
- 📊 **Transparente** - Mostra quem está conectado e quem falta
- 🔄 **Automático** - Nenhuma intervenção manual necessária

Veja [SISTEMA-MIX.md](SISTEMA-MIX.md) para documentação completa.

## 🏗️ Arquitetura Modular

O plugin segue uma arquitetura modular v2.4.0:

```
Brics/
├── Models/          # Modelos de dados
│   ├── CargoModels.cs
│   └── MatchModels.cs
├── Managers/        # Lógica de negócio
│   ├── CargoManager.cs
│   ├── WelcomeManager.cs
│   ├── ChatManager.cs
│   ├── SkinManager.cs
│   └── MatchManager.cs
├── Commands/        # Comandos do jogo
│   ├── CargoCommands.cs
│   ├── MapCommands.cs
│   ├── SystemCommands.cs
│   └── MatchCommands.cs
└── Brics.cs         # Coordenador principal
```

Veja [ESTRUTURA.md](ESTRUTURA.md) para detalhes sobre a arquitetura.

## 🎨 Cores Disponíveis

- Green (padrão)
- Red
- Blue
- Gold
- Yellow
- Purple
- LightBlue
- Olive
- Lime
- LightRed

## 🔧 Desenvolvimento

Requisitos:
- .NET 8.0 SDK
- CounterStrikeSharp API

### Build:
```bash
dotnet build
```

## 📝 Changelog

### v2.4.10 (Atual)
- Envio dos 4 novos campos de estatísticas individuais em `POST /sala/live-state` (`playerStats`): `plants`, `defuses`, `roundsWon` e `roundsLost` (camelCase), reutilizando diretamente o `RankMatchSnapshot` sem pedidos HTTP adicionais.
- Compatibilidade total confirmada com o validador atualizado do `dotrak`.

### v2.4.9
- Sincronização em tempo real do placar e estado da partida com o site MixCS2.pt (`POST /sala/live-state`) para o `LiveMatchCard`.
- Reutilização do `RankStatsManager` via `GetCurrentSnapshot()` sem alterar o envio oficial de ranking.
- Fila assíncrona limitada com coalescência, sequência monotónica persistente, recuperação periódica e novos comandos de consola (`brics_live_status` e `brics_live_sync`).
- Correção na ordem de incremento de `RoundsPlayed` em `RankStatsManager.RecordRoundEnd`.

### v2.4.8
- Jogadores com cargo 3 agora também podem usar o comando `!addserver <id>` (além do cargo 6).

### v2.4.7
- Conflitos entre seleções de servidor na mesma porta usam a escolha válida mais recente.
- A transição após o round de faca usa pausa da partida e evita áudio MVP personalizado nessa rodada.

### v2.4.6
- Corrigida a persistência de `!addserver` na pasta de dados do CS2.
- Seleções gravadas nos caminhos antigos são migradas automaticamente.

### v2.4.5
- 📤 Upload de demos agora registra início, destino, tamanho, duração e resposta da API
- ⏱️ Timeout controlado por tentativa, ajustado ao tamanho da demo, com até 3 tentativas
- 🎬 Ao cancelar, a troca de mapa aguarda a confirmação do arquivo do SourceTV (máximo de 10 segundos)
- 🔒 `!noclipoff` desativa o noclip e permanece oculto do `!help`

### v2.4.3
- 📤 `!cancelar` envia as estatísticas parciais antes do reset
- 🔒 Novos comandos restritos ao cargo máximo: `!noclipon`, `!botaddtr` e `!botaddct`
- 🙈 Os novos comandos restritos não aparecem no `!help`

### v2.4.2
- ⚙️ Configuração lida exclusivamente de `Cvars/BricsCvars.cs`
- 🌐 URLs atualizadas para `https://api.mixcs2.pt`

### v2.4.1
- ⚙️ Configuração externa em `configs/plugins/Brics/Brics.json`
- 🔄 `css_brics_reload` agora relê o JSON e reinicia o plugin
- 🔎 Log informa os caminhos exatos da DLL e da configuração carregadas

### v2.4.0
- 🔒 **NOVO**: Sistema de Bloqueio de Conexão
- ✅ Jogadores sem cargo são automaticamente desconectados
- ✅ Mensagem explicativa sobre necessidade de registro no site BRICS
- ✅ Força todos os jogadores a terem conta no sistema
- ✅ 100% dos players no servidor são identificados no banco de dados

### v2.3.0
- 💬 **Mensagens personalizadas** para VIPs e não-VIPs no sistema de skins
- ✅ VIPs recebem agradecimento ao usar comandos de skin
- ✅ Não-VIPs recebem mensagens promocionais sobre benefícios VIP
- ✅ Incentivo claro para upgrade de cargo

### v2.2.3
- 🐛 **Correção crítica**: ChatManager não bloqueia mais comandos de outros plugins (!ws, etc.)
- ✅ Jogadores VIP/CEO agora podem usar comandos de outros plugins normalmente
- ✅ Chat customizado só processa mensagens normais, ignora comandos que começam com ! ou /

### v2.2.2
- 🐛 **Correção crítica**: Tags VIP/CEO agora são removidas automaticamente quando jogador perde o cargo
- ✅ Quando cargo não tem mais codinome, tag é removida do scoreboard
- ✅ Quando cargo não é encontrado (jogador removido do sistema), tag é removida

### v2.2.1
- ✅ Lógica de comandos !vips/!atualizar/!refresh movida para CargoCommands
- ✅ Brics.cs agora é apenas coordenador (sem lógica de negócio)
- ✅ Modularização completa - cada módulo tem responsabilidade única

### v2.2.0
- ✅ Removido sistema de atualização automática
- ✅ Sistema de cargos sempre ativo (aguarda configurações)
- ✅ Adicionado comando `!vips` para atualização manual
- ✅ Simplificada lógica de inicialização

### v2.1.0
- ✅ Sistema de atualização automática de cargos
- ✅ Comandos de atualização para jogadores

### v2.0.0
- ✅ Refatoração completa para arquitetura modular
- ✅ Sistema de cargos integrado com API
- ✅ Tags customizadas (★VIP, ★CEO)
- ✅ Chat customizado para VIPs
- ✅ Comandos de troca de mapa

### v1.0.0
- ✅ Sistema de boas-vindas básico

## 📚 Índice de Documentação

### Sincronização de placar ao vivo (`LiveMatchCard`)
- [01 — Arquitetura](docs/live-match/01-arquitetura.md)
- [02 — Integração com a API (`POST /sala/live-state`)](docs/live-match/02-integracao-api.md)
- [03 — Configuração](docs/live-match/03-configuracao.md)
- [04 — Testes e Validação](docs/live-match/04-testes.md)
- [05 — Instalação, Atualização e Rollback](docs/live-match/05-instalacao.md)

### Outros documentos
- [INSTALACAO.md](INSTALACAO.md) — Instalação base no servidor CS2
- [SISTEMA-MIX.md](SISTEMA-MIX.md) — Fluxo automático do sistema MIX
- [ROOM-CLOSE.md](ROOM-CLOSE.md) — Encerramento automático de salas (`POST /sala/encerrar`)
- [RANKS.md](RANKS.md) — Estatísticas e ranking
- [MVP_MUSIC.md](MVP_MUSIC.md) — Músicas MVP

### Comandos de consola do Live Match
- `brics_live_status` — Mostra estado, sala, servidor, placar, última sincronização, último HTTP e pendentes (sem expor tokens)
- `brics_live_sync` — Solicita manualmente uma sincronização do estado atual da partida ativa

## 📄 Licença

Este plugin é de código aberto e pode ser modificado conforme necessário.

## 👤 Autor

Lapiz da Silva - Brics Plugin
