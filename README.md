# ServerMaster CS2

MVP desktop Windows para instalar e controlar um servidor dedicado de Counter-Strike 2.

## Stack

- Electron
- React
- TypeScript
- Node.js
- electron-builder

## Estrutura

```text
src/
  main/
    steamcmd/
    server/
    utils/
  renderer/
    components/
    pages/
    hooks/
  shared/
```

## Funcionalidades

- Baixa e extrai o SteamCMD em `C:/CS2Manager/steamcmd/` ao iniciar o app.
- Instala/atualiza o servidor CS2 com `steamcmd +login anonymous +app_update 730 validate +quit`.
- Instala os arquivos do servidor em `C:/CS2Manager/server/`.
- Gera `C:/CS2Manager/server/game/csgo/cfg/server.cfg`.
- Inicia, para e reinicia o servidor com `child_process.spawn`.
- Exibe logs em tempo real via `ipcMain`/`ipcRenderer`.
- Persiste configuração em `C:/CS2Manager/config.json`.
- Abre a pasta do servidor pelo app.

## Desenvolvimento

```powershell
npm install
npm run dev
```

O app Electron abre a janela desktop e usa o Vite para servir o frontend em desenvolvimento.

## Verificação

```powershell
npm run typecheck
npm run build
```

## Gerar instalador .exe

```powershell
npm run dist
```

O instalador é gerado em:

```text
release/ServerMaster CS2-0.1.0-Setup.exe
```

Este MVP desativa `signAndEditExecutable` no `electron-builder` para permitir build local sem privilégio de symlink/certificado de assinatura. Para uma release pública, configure ícone, certificado e assinatura de código.
