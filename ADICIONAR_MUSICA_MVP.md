# Adicionar uma música MVP

Use sempre o mesmo pacote de Workshop: `Brics MVP Music — Lapiz` (ID `3825741726`). Não crie um item novo a cada música.

## 1. Preparar o arquivo

- Use apenas música que você tem autorização para distribuir.
- Escolha um ID simples e único, por exemplo `mvp_002`.
- Escolha um nome de arquivo sem espaços nem acentos, por exemplo `funk.mp3`.

## 2. Colocar a música no addon

Copie o MP3 para:

```text
C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive\content\csgo_addons\brics_mvp_music\sounds\mvp\funk.mp3
```

Edite o arquivo abaixo e acrescente um novo bloco:

```text
...\content\csgo_addons\brics_mvp_music\soundevents\soundevents_addon.vsndevts
```

```text
"mvp.music_002" =
{
    type = "csgo_music"
    volume = 1.0
    pitch = 1.0
    vsnd_files = "sounds/mvp/funk.vsnd"
}
```

O número do evento deve combinar com o `musicId`: `mvp_002` usa `mvp.music_002`.

## 3. Compilar no CS2 Workshop Tools

1. Abra o **Counter-Strike 2 Workshop Tools**.
2. Selecione `brics_mvp_music` e clique em **Launch Tools**.
3. No Asset Browser, localize `funk.mp3` e `soundevents_addon.vsndevts`.
4. Clique com o botão direito e escolha **Full Recompile**.

Confirme que foi criado:

```text
...\game\csgo_addons\brics_mvp_music\sounds\mvp\funk.vsnd_c
```

## 4. Atualizar o Workshop

1. No Asset Browser, abra **Tools → Counter-Strike 2 Workshop Manager**.
2. Selecione `Brics MVP Music — Lapiz`.
3. Clique em **Re-Upload**.
4. Informe uma nota, por exemplo: `Adicionada a música MVP mvp_002.`
5. Envie a atualização.

Mantenha o ID `3825741726`.

## 5. Cadastrar no site

Na tela **Gerir músicas MVP**, cadastre a música com:

```text
Music ID:           mvp_002
Nome:               nome que aparecerá no jogo
Sound event Source 2: mvp.music_002
Sound path Source 2:  sounds/mvp/funk.vsnd
Workshop ID:         3825741726
Estado:              Disponível
```

A prévia MP3 do site é só para o navegador; ela não substitui o arquivo compilado no Workshop.

## 6. Atualizar e testar no servidor

1. Reinicie o servidor ou recarregue o mapa para o MultiAddonManager obter a atualização do Workshop.
2. Reconecte ao servidor.
3. Selecione a música no site.
4. No chat do CS2, use:

```text
!mvptest
```

O teste toca para todos os jogadores humanos conectados e só pode ser iniciado pelo cargo TI (cargo 6). Em um MVP real, a música também toca para todos os jogadores humanos conectados.

## Se não tocar

- Confirme que a API retorna o `soundPath` correto.
- Execute `meta list`: deve aparecer `MultiAddonManager`.
- Execute `mm_print_searchpaths`: o addon de Workshop deve estar montado.
- No console do jogo, teste `play sounds/mvp/funk.vsnd`.
