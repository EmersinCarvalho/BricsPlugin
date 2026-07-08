# 📦 Instalação do Plugin Brics

## Arquivos Prontos

O arquivo compilado está em: `dist\Brics\`

```
dist\Brics\
└── Brics.dll       (Plugin principal)
```

**Nota:** O arquivo de configuração será criado automaticamente pelo plugin!

## 🚀 Como Instalar no Servidor CS2

1. **Copie apenas a DLL** para o servidor:
   ```
   csgo/addons/counterstrikesharp/plugins/Brics/Brics.dll
   ```

2. **Estrutura final no servidor:**
   ```
   csgo/
   └── addons/
       └── counterstrikesharp/
           └── plugins/
               └── Brics/
                   └── Brics.dll
   ```

3. **Recarregue os plugins:**
   - Reinicie o servidor, OU
   - Use o comando no console: `css_plugins load Brics`
   - Ou: `css_plugins reload`

## 📝 Arquivo de Configuração

Na primeira execução, o plugin criará automaticamente:
```
csgo/addons/counterstrikesharp/configs/plugins/Brics/Brics.json
```

### Configuração Padrão:

```json
{
  "enabled": false,
  "mensagem_boas_vindas": "Welcome to server, {NOME}!",
  "mostrar_no_chat": true,
  "mostrar_no_centro": true,
  "cor_mensagem": "Green"
}
```

**Por padrão, o plugin usa mensagem em inglês:** `"Welcome to server, Nome!"`

### Personalizar:

Para ativar sua mensagem customizada, edite o arquivo `Brics.json` e defina `enabled` como `true`:

```json
{
  "enabled": true,
  "mensagem_boas_vindas": "Welcome to server, {NOME}!\nUse !ws to choose your skins\nVisit brics.pt",
  "mostrar_no_chat": true,
  "mostrar_no_centro": true,
  "cor_mensagem": "Gold"
}
```

**Dica:** Use `\n` para quebrar linhas. Exemplo: `"Linha 1\nLinha 2\nLinha 3"`

## ✅ Verificar Instalação

No console do servidor, digite:
```
css_plugins list
```

Você deve ver algo como:
```
[#X:LOADED]: "Brics" (1.0.0) by Lapiz da Silva
  Plugin Brics - Sistema de boas-vindas e muito mais
```

O console também exibirá:
```
[Brics] Plugin carregado com sucesso!
[Brics] Arquivo de configuração: csgo/addons/counterstrikesharp/configs/plugins/Brics/Brics.json
[Brics] Edite o arquivo de configuração e use 'css_brics_reload' para aplicar mudanças
```

## 🎮 Comandos Disponíveis

- `css_welcome` - Mostra a mensagem de boas-vindas
- `css_brics_reload` - Recarrega a configuração

## 📝 Editar Configurações

1. Edite o arquivo:
   ```
   csgo/addons/counterstrikesharp/configs/plugins/Brics/Brics.json
   ```

2. Use no console para aplicar:
   ```
   css_brics_reload
   ```

Não é necessário reiniciar o servidor!

---

**BRICS Team** - Mais funcionalidades em breve! 🚀
