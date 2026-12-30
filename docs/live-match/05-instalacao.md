# 05 — Instalação, Atualização e Rollback (`v2.4.10`)

## Pasta de distribuição

O build de entrega é gerado em:

```text
dist/live-match-release/
├── INSTALACAO-LIVE-MATCH.md
└── plugins/
    └── Brics/
        ├── Brics.dll
        ├── Brics.deps.json
        └── live-match.example.json
```

Nenhum servidor ativo é alterado automaticamente.

## Instalação / Atualização

1. Faça backup da pasta atual do servidor:
   `game/csgo/addons/counterstrikesharp/plugins/Brics/`
2. Copie `Brics.dll` (e `Brics.deps.json` se necessário) de `dist/live-match-release/plugins/Brics/` para:
   `game/csgo/addons/counterstrikesharp/plugins/Brics/`
3. Defina as variáveis de ambiente do servidor (recomendado) ou crie `plugins/Brics/live-match.json` baseado em `live-match.example.json`:
   - `BRICS_BACKEND_BASE_URL=https://api.mixcs2.pt`
   - `BRICS_LIVE_STATE_API_TOKEN=<token>` (ou reutilize `BRICS_MATCH_API_TOKEN`)
   - `BRICS_LIVE_MATCH_ENABLED=true`
4. Certifique-se de que o backend `dotrak` possui a tabela `sala_live_match_state` criada e o token correspondente configurado.
5. Reinicie o servidor CS2 (ou execute `css_plugins reload Brics` fora de partida).

## Verificação na consola do servidor

```text
css_plugins list
brics_live_status
```

Saída esperada:

```text
[BRICS] [LIVE STATE] estado=ATIVO config=OK ...
```

Para forçar um envio imediato de diagnóstico durante uma partida:

```text
brics_live_sync
```

## Rollback

Para desativar imediatamente sem substituir a DLL:

- Defina `BRICS_LIVE_MATCH_ENABLED=false` (ou `"LiveMatchEnabled": false` em `live-match.json`) e recarregue o plugin.

Para voltar à versão anterior da DLL:

1. Restaure o backup de `plugins/Brics/Brics.dll`.
2. Reinicie o servidor ou execute `css_plugins reload Brics`.
3. As pastas locais `live_state_seq/` e `live_state_failed/` podem ser mantidas ou removidas com segurança (não afetam o ranking oficial).
