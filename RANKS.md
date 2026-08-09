# Sistema de Cargos - Brics Plugin

## 📋 Descrição

O módulo de cargos permite gerenciar hierarquias de jogadores através de uma API externa. O sistema busca automaticamente os dados da API e aplica codinomes especiais para cargos VIP.

## 🎯 Funcionalidades

- ✅ Busca automática de cargos via API
- ✅ Cache inteligente (configurável em minutos)
- ✅ Aplicação automática de codinome "VIP" para cargos específicos
- ✅ Comandos de gerenciamento e debug
- ✅ Logs detalhados no console

## 🔧 Configuração

### Cvars/BricsCvars.cs

Defina as configurações diretamente no código do plugin:

```csharp
public const string ApiUrl = "https://seuservidor.com/api/ranks";
public const string ApiToken = "";
public const bool RankEnabled = true;
```

**Parâmetros:**
- `ApiUrl`: URL completa da API que retorna os cargos
- `ApiToken`: Token de autenticação (opcional, deixe vazio se não usar)
- `RankEnabled`: Ativa/desativa o sistema de cargos (`true`/`false`)

### Formato da API

A API deve retornar um JSON no seguinte formato:

```json
{
  "success": true,
  "count": 123,
  "data": [
    {
      "steamid": "76561198123456789",
      "cargo_id": 5
    },
    {
      "steamid": "76561198987654321",
      "cargo_id": 3
    }
  ]
}
```

**Campos obrigatórios:**
- `success`: Boolean indicando sucesso da requisição
- `count`: Número total de registros
- `data`: Array com os dados dos jogadores
  - `steamid`: SteamID64 do jogador
  - `cargo_id`: ID do cargo (1-6)

## 🏆 Cargos Disponíveis

| ID | Nome        | Codinome VIP |
|----|-------------|--------------|
| 1  | MEMBRO      | ❌ Não       |
| 2  | VIP         | ✅ Sim       |
| 3  | ADM         | ❌ Não       |
| 4  | ADM E VIP   | ✅ Sim       |
| 5  | MASTER      | ❌ Não       |
| 6  | CEO         | ✅ Sim       |

### Sistema de Codinomes

Jogadores com cargos **2 (VIP)**, **4 (ADM E VIP)** ou **6 (CEO)** recebem automaticamente o codinome **[VIP]** ao se conectar ao servidor.

O codinome aparece ao lado do nome do jogador no scoreboard e no chat.

## 🎮 Comandos

### Para Jogadores

#### `!cargo` ou `css_cargo`
Verifica seu próprio cargo.

**Exemplo:**
```
!cargo
// Retorna: João Silva | Cargo: VIP (ID: 2) | Codinome VIP: SIM
```

#### `!cargo <nome>`
Verifica o cargo de outro jogador.

**Exemplo:**
```
!cargo Maria
// Retorna: Maria Santos | Cargo: ADM (ID: 3) | Codinome VIP: NÃO
```

#### `!cargos` ou `css_cargos`
Lista todos os jogadores online e seus cargos.

**Exemplo:**
```
!cargos
// Retorna:
// === Lista de Cargos Online ===
// [1] João Silva | Cargo: VIP (ID: 2) | Codinome VIP: SIM
// [2] Maria Santos | Cargo: ADM (ID: 3) | Codinome VIP: NÃO
// [3] Pedro Costa | Cargo: MEMBRO (ID: 1) | Codinome VIP: NÃO
```

### Para Administradores

> **Nota:** Comandos administrativos requerem permissão `@css/root`

#### `css_rank_update`
Força atualização imediata dos cargos da API.

**Uso:**
```
css_rank_update
// Retorna: Atualizando cargos da API...
```

#### `css_rank_stats`
Mostra estatísticas do sistema de cargos.

**Exemplo:**
```
css_rank_stats
// Retorna:
// === Estatísticas do Sistema de Cargos ===
// Total de cargos carregados: 123
// Última atualização: 2 minuto(s) atrás
// Cache expira em: 3 minuto(s)
```

#### `css_testvip`
Testa a aplicação do codinome VIP (apenas para debug).

**Uso:**
```
css_testvip
// Aplica temporariamente o codinome [VIP] ao seu personagem
```

#### `css_removevip`
Remove o codinome VIP (apenas para debug).

**Uso:**
```
css_removevip
// Remove o codinome do seu personagem
```

## 🔄 Funcionamento

### Ao Iniciar o Servidor
1. O plugin carrega e lê as configurações
2. Se `rank_enabled` estiver como `true`, busca os dados da API
3. Armazena os cargos em cache na memória

### Quando um Jogador Conecta
1. Sistema aguarda 3 segundos após a conexão
2. Busca o SteamID do jogador
3. Verifica se há um cargo cadastrado
4. Se o cargo for 2, 4 ou 6, aplica o codinome [VIP]
5. Registra logs no console

### Sistema de Cache
- O cache é atualizado automaticamente após o tempo configurado
- Você pode forçar atualização manual com `css_rank_update`
- Cache evita sobrecarga na API

## 🐛 Debug e Logs

O sistema registra logs detalhados no console do servidor:

```
[Brics] [RankManager] Buscando dados da API: https://...
[Brics] [RankManager] Dados atualizados com sucesso! 123 cargos carregados.
[Brics] [RankManager] Jogador João Silva (SteamID: 76561...) tem cargo: VIP
[Brics] [RankManager] Codinome VIP aplicado para João Silva
```

### Mensagens de Erro Comuns

**"URL da API não configurada!"**
- Solução: Configure `ApiUrl` em `Cvars/BricsCvars.cs` e recompile o plugin

**"Erro HTTP: 404"**
- Solução: Verifique se a URL da API está correta

**"Resposta inválida da API!"**
- Solução: Verifique se o formato JSON está correto

**"Cargo não encontrado para [Jogador]"**
- Normal: O jogador não está cadastrado na API

## 📝 Exemplo Completo de Configuração

```json
{
  "enabled": true,
  "mensagem_boas_vindas": "Bem-vindo ao servidor, {NOME}!",
  "mostrar_no_chat": true,
  "mostrar_no_centro": false,
  "cor_mensagem": "Gold",
  "api_url": "https://meuservidor.com.br/api/ranks",
  "api_token": "seu_token_aqui_se_necessario",
  "rank_cache_minutes": 5,
  "rank_enabled": true
}
```

## 🔒 Segurança

- Use HTTPS na URL da API para proteger os dados
- Configure o `api_token` se sua API requer autenticação
- Limite as permissões dos comandos administrativos
- Monitore os logs para detectar problemas

## 🆘 Suporte

Se encontrar problemas:

1. Verifique os logs no console do servidor
2. Teste a URL da API manualmente (navegador/Postman)
3. Confirme que o formato JSON está correto
4. Use `css_rank_stats` para ver o status do sistema
5. Force atualização com `css_rank_update`

## 📦 Arquivos do Sistema

- `RankManager.cs` - Gerenciador principal de cargos
- `RankCommands.cs` - Comandos do sistema
- `Brics.cs` - Integração com o plugin principal
- `Cvars/BricsCvars.cs` - Configurações internas do plugin

---

**Versão do Plugin:** 1.0.3  
**Autor:** Lapiz da Silva  
**Última Atualização:** 2025
