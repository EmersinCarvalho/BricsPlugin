# Instalação — BricsPlugin Live Match (`POST /sala/live-state`)

Este pacote contém o build Release `v2.4.10` do `BricsPlugin` com suporte à sincronização em tempo real do placar e estatísticas individuais (`plants`, `defuses`, `roundsWon`, `roundsLost`) para o `LiveMatchCard` do MixCS2.pt.

> Nenhum servidor ativo foi alterado automaticamente. Siga os passos abaixo após backup.

## Conteúdo do pacote

```text
plugins/Brics/
├── Brics.dll                  # DLL Release compilada (.NET 8 / CounterStrikeSharp 1.0.367)
├── Brics.deps.json            # Manifesto de dependências do build Release
└── live-match.example.json    # Exemplo de configuração SEM credenciais reais
```

## Instalação / Atualização

1. Faça backup da pasta atual do servidor:
   `game/csgo/addons/counterstrikesharp/plugins/Brics/`
2. Copie `Brics.dll` e `Brics.deps.json` de `plugins/Brics/` deste pacote para:
   `game/csgo/addons/counterstrikesharp/plugins/Brics/`
3. Configure as variáveis de ambiente no servidor (recomendado):
   - `BRICS_BACKEND_BASE_URL=https://api.mixcs2.pt`
   - `BRICS_LIVE_STATE_API_TOKEN=<token_do_backend>` *(opcional; se omitido, reutiliza `BRICS_MATCH_API_TOKEN`)*
   - `BRICS_LIVE_MATCH_ENABLED=true`
   - *(Alternativa opcional)*: copie `live-match.example.json` para `plugins/Brics/live-match.json` e ajuste os campos. **Não** versione tokens reais no Git.
4. Confirme que o backend MixCS2.pt possui a tabela `sala_live_match_state` criada e o token correspondente configurado (`BRICS_LIVE_STATE_API_TOKEN` ou `BRICS_MATCH_API_TOKEN`).
5. Reinicie o servidor CS2 ou execute `css_plugins reload Brics` fora de uma partida ativa.

## Verificação na consola do servidor

```text
css_plugins list
brics_live_status
```

Saída esperada:

```text
[BRICS] [LIVE STATE] estado=ATIVO config=OK ...
```

Para forçar uma sincronização manual durante uma partida ativa:

```text
brics_live_sync
```

## Rollback

- **Desativar apenas a sincronização ao vivo:** defina `BRICS_LIVE_MATCH_ENABLED=false` (ou `"LiveMatchEnabled": false` em `live-match.json`) e recarregue o plugin. O ranking oficial (`POST /api/ranks/matches/end`) continua funcionando normalmente.
- **Reverter a DLL:** restaure o backup de `plugins/Brics/Brics.dll` e reinicie/recarregue o plugin (`css_plugins reload Brics`). As pastas locais `live_state_seq/` e `live_state_failed/` podem ser mantidas ou removidas sem afetar o ranking.
