import path from "node:path";
import os from "node:os";
import { app, BrowserWindow, clipboard, ipcMain, shell } from "electron";
import { pathToFileURL } from "node:url";
import { appPaths } from "./utils/appPaths";
import { AppLogger } from "./utils/logger";
import { runCommand } from "./utils/processUtils";
import { SteamCmdService } from "./steamcmd/steamCmdService";
import { Cs2ServerService } from "./server/cs2ServerService";
import { InstanceStore } from "./server/instanceStore";
import { UpdateHistoryStore } from "./server/updateHistoryStore";
import { SettingsStore } from "./server/settingsStore";
import { PublicConnectionService } from "./network/publicConnectionService";
import {
  ipcChannels,
  type AppSettings,
  type AppState,
  type OperationResult,
  type ServerCapacity,
  type ServerConfig,
  type SystemResources
} from "../shared/ipc";

const logger = new AppLogger();
const steamCmdService = new SteamCmdService(logger);
const instanceStore = new InstanceStore();
const updateHistoryStore = new UpdateHistoryStore();
const settingsStore = new SettingsStore();
const serverService = new Cs2ServerService(steamCmdService, logger, instanceStore, updateHistoryStore);
const publicConnectionService = new PublicConnectionService();
let mainWindow: BrowserWindow | null = null;

process.on("uncaughtException", (error) => {
  logger.error("app", `Excecao nao tratada: ${error.stack ?? error.message}`);
});

process.on("unhandledRejection", (reason) => {
  const message = reason instanceof Error ? reason.stack ?? reason.message : String(reason);
  logger.error("app", `Promise rejeitada sem tratamento: ${message}`);
});

function isDevelopment(): boolean {
  return process.env.VITE_DEV_SERVER_URL !== undefined || !app.isPackaged;
}

async function createWindow(): Promise<void> {
  mainWindow = new BrowserWindow({
    width: 1440,
    height: 900,
    minWidth: 1100,
    minHeight: 700,
    backgroundColor: "#101317",
    webPreferences: {
      preload: path.join(__dirname, "preload.js"),
      contextIsolation: true,
      sandbox: false,
      nodeIntegration: false
    }
  });

  const window = mainWindow;
  logger.setWindow(window);
  serverService.setWindow(window);
  logger.info("app", `App iniciado. isPackaged=${app.isPackaged}`);

  window.on("close", (event) => {
    if (!serverService.hasActiveServers()) {
      return;
    }

    event.preventDefault();
    window.minimize();
    logger.info("app", "Janela minimizada porque existem servidores ativos. Pare os servidores antes de fechar o app.");
  });

  window.on("closed", () => {
    mainWindow = null;
  });

  window.webContents.on("did-fail-load", (_event, errorCode, errorDescription, validatedUrl) => {
    logger.error("app", `Falha ao carregar UI (${errorCode}): ${errorDescription} - ${validatedUrl}`);
  });

  window.webContents.on("render-process-gone", (_event, details) => {
    logger.error("app", `Renderer encerrado: ${details.reason}`);
  });

  window.webContents.on("console-message", (_event, level, message) => {
    const log = level >= 2 ? logger.error.bind(logger) : logger.info.bind(logger);
    log("app", `Renderer: ${message}`);
  });

  if (isDevelopment()) {
    logger.info("app", "Carregando renderer via Vite.");
    await window.loadURL("http://127.0.0.1:5173");
  } else {
    const rendererIndex = path.resolve(__dirname, "..", "renderer", "index.html");
    const rendererUrl = pathToFileURL(rendererIndex).toString();
    logger.info("app", `Carregando renderer: ${rendererUrl}`);
    await window.loadURL(rendererUrl);
  }

  logger.info("app", "Renderer carregado.");
  void steamCmdService.ensureInstalled().catch((error: Error) => {
    logger.error("steamcmd", error.message);
  });
}

async function getState(): Promise<AppState> {
  const instances = await getServerSnapshots();
  const settings = await settingsStore.load();
  const firewallPorts = await serverService.getFirewallPorts();
  const system = await getSystemResources(instances.reduce((total, instance) => total + instance.metrics.cpuPercent, 0));
  return {
    steamCmdInstalled: await steamCmdService.isInstalled(),
    serverInstalled: await serverService.isInstalled(),
    instances,
    firewallPorts,
    networkDiagnostic: await publicConnectionService.getNetworkDiagnostic(
      getLocalIPv4Address(),
      instances[0]?.connect.publicHost ?? null,
      firewallPorts,
      instances
    ),
    system,
    updateHistory: await serverService.getUpdateHistory(),
    settings,
    capacity: getServerCapacity(system, settings, instances.length),
    paths: {
      root: appPaths.root,
      steamcmd: appPaths.steamcmd,
      cs2Base: appPaths.cs2Base,
      instances: appPaths.instances
    }
  };
}

async function getServerSnapshots() {
  const localIp = getLocalIPv4Address();
  const storedInstances = await instanceStore.loadAll();
  const publicIp = await publicConnectionService.getPublicIp();
  const accessibilityByPort = await publicConnectionService.checkPorts(
    publicIp,
    storedInstances.map((instance) => instance.config.port)
  );
  return serverService.getSnapshots(localIp, publicIp, accessibilityByPort);
}

async function getSystemResources(serverCpuPercent: number): Promise<SystemResources> {
  const memoryTotalMb = Math.round(os.totalmem() / 1024 / 1024);
  const memoryUsedMb = Math.round((os.totalmem() - os.freemem()) / 1024 / 1024);
  const disk = await getDiskSpace();

  return {
    cpuPercent: Math.max(0, serverCpuPercent),
    cpuCores: os.cpus().length,
    memoryUsedMb,
    memoryTotalMb,
    diskFreeGb: disk.freeGb,
    diskTotalGb: disk.totalGb
  };
}

function getSuggestedServerLimit(system: SystemResources): number {
  const memoryGb = Math.max(1, system.memoryTotalMb / 1024);
  const byMemory = Math.floor(memoryGb / 4);
  const byCpu = Math.floor(system.cpuCores / 2);
  return Math.max(1, Math.min(16, byMemory, byCpu));
}

function getServerCapacity(system: SystemResources, settings: AppSettings, currentServers: number): ServerCapacity {
  const suggestedMaxServers = getSuggestedServerLimit(system);
  const effectiveMaxServers = settings.maxServers ?? suggestedMaxServers;
  const usageRatio = currentServers / effectiveMaxServers;

  if (currentServers > effectiveMaxServers) {
    return {
      suggestedMaxServers,
      effectiveMaxServers,
      currentServers,
      status: "over-limit",
      message: "A quantidade atual esta acima do limite definido. O sistema pode ficar lento ou instavel."
    };
  }

  if (usageRatio >= 0.9) {
    return {
      suggestedMaxServers,
      effectiveMaxServers,
      currentServers,
      status: "poor",
      message: "Ruim para este sistema. Evite criar mais servidores antes de reduzir carga ou melhorar hardware."
    };
  }

  if (usageRatio >= 0.65) {
    return {
      suggestedMaxServers,
      effectiveMaxServers,
      currentServers,
      status: "regular",
      message: "Regular. Ainda funciona, mas ha pouca margem para picos de CPU, memoria e jogadores."
    };
  }

  return {
    suggestedMaxServers,
    effectiveMaxServers,
    currentServers,
    status: "reasonable",
    message: "Razoavel para este sistema. Ainda ha margem para operar os servidores configurados."
  };
}

async function getDiskSpace(): Promise<{ freeGb: number; totalGb: number }> {
  const drive = path.parse(appPaths.root).root.replace("\\", "");
  const result = await runCommand("powershell.exe", [
    "-NoProfile",
    "-Command",
    `(Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='${drive}'" | Select-Object FreeSpace,Size | ConvertTo-Json -Compress)`
  ]);

  if (result.exitCode !== 0 || !result.stdout.trim()) {
    return { freeGb: 0, totalGb: 0 };
  }

  const parsed = JSON.parse(result.stdout.trim()) as { FreeSpace?: number; Size?: number };
  return {
    freeGb: Math.round(Number(parsed.FreeSpace ?? 0) / 1024 / 1024 / 1024),
    totalGb: Math.round(Number(parsed.Size ?? 0) / 1024 / 1024 / 1024)
  };
}

function getLocalIPv4Address(): string {
  const interfaces = os.networkInterfaces();
  for (const entries of Object.values(interfaces)) {
    for (const entry of entries ?? []) {
      if (entry.family === "IPv4" && !entry.internal) {
        return entry.address;
      }
    }
  }

  return "127.0.0.1";
}

function toResult(action: () => Promise<void>, successMessage: string): Promise<OperationResult> {
  return action()
    .then(() => ({ ok: true, message: successMessage }))
    .catch((error: Error) => {
      logger.error("app", error.message);
      return { ok: false, message: error.message };
    });
}

function registerIpc(): void {
  ipcMain.handle(ipcChannels.getState, async (): Promise<AppState> => getState());

  ipcMain.handle(ipcChannels.installServer, async (): Promise<OperationResult> => {
    return toResult(() => serverService.installOrUpdate(), "Base compartilhada instalada/atualizada.");
  });

  ipcMain.handle(ipcChannels.createInstance, async (): Promise<OperationResult> => {
    return toResult(async () => {
      const instances = await serverService.getSnapshots(getLocalIPv4Address());
      const settings = await settingsStore.load();
      const system = await getSystemResources(instances.reduce((total, instance) => total + instance.metrics.cpuPercent, 0));
      const capacity = getServerCapacity(system, settings, instances.length);
      if (instances.length >= capacity.effectiveMaxServers) {
        throw new Error(`Limite de servidores atingido (${capacity.effectiveMaxServers}). Ajuste o limite em Configuracoes para criar mais.`);
      }

      await serverService.createInstance();
    }, "Instancia criada.");
  });

  ipcMain.handle(ipcChannels.deleteInstance, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.deleteInstance(instanceId), "Instancia removida.");
  });

  ipcMain.handle(ipcChannels.saveConfig, async (_event, instanceId: string, config: ServerConfig): Promise<OperationResult> => {
    return toResult(() => serverService.saveConfig(instanceId, config), "Configuracao salva e aplicada.");
  });

  ipcMain.handle(ipcChannels.saveSettings, async (_event, settings: AppSettings): Promise<OperationResult> => {
    return toResult(async () => {
      await settingsStore.save(settings);
      logger.info("app", "Configuracoes salvas.");
    }, "Configuracoes salvas.");
  });

  ipcMain.handle(ipcChannels.startServer, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.start(instanceId), "Servidor iniciado.");
  });

  ipcMain.handle(ipcChannels.stopServer, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.stop(instanceId), "Servidor parado.");
  });

  ipcMain.handle(ipcChannels.restartServer, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.restart(instanceId), "Servidor reiniciado.");
  });

  ipcMain.handle(ipcChannels.openServerFolder, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.openInstanceFolder(instanceId), "Pasta aberta.");
  });

  ipcMain.handle(ipcChannels.openConnectLink, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(async () => {
      const instance = (await getServerSnapshots()).find((item) => item.id === instanceId);
      if (!instance) {
        throw new Error("Instancia nao encontrada.");
      }

      await shell.openExternal(instance.connect.steamUrl);
    }, "Link aberto no Steam.");
  });

  ipcMain.handle(ipcChannels.copyConnectCommand, async (_event, command: string): Promise<OperationResult> => {
    return toResult(async () => {
      clipboard.writeText(command);
    }, "Comando connect copiado.");
  });

  ipcMain.handle(ipcChannels.openFirewallPort, async (_event, instanceId: string): Promise<OperationResult> => {
    return toResult(() => serverService.openFirewallPort(instanceId), "Regras do Firewall do Windows aplicadas.");
  });

  ipcMain.handle(ipcChannels.closeFirewallPort, async (_event, port: number): Promise<OperationResult> => {
    return toResult(() => serverService.closeFirewallPort(port), "Regras do Firewall removidas.");
  });

}

app.whenReady().then(() => {
  registerIpc();
  serverService.startAutomaticBaseUpdates();
  void createWindow();

  app.on("activate", () => {
    if (BrowserWindow.getAllWindows().length === 0) {
      void createWindow();
    }
  });
});

app.on("window-all-closed", () => {
  if (process.platform !== "darwin") {
    app.quit();
  }
});

app.on("before-quit", () => {
  serverService.stopAutomaticBaseUpdates();
  void serverService.stopAll();
});
