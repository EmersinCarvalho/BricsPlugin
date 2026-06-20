import fs from "node:fs/promises";
import path from "node:path";
import { spawn, type ChildProcessByStdio } from "node:child_process";
import type { Readable } from "node:stream";
import { shell, type BrowserWindow } from "electron";
import { appPaths, getInstancePath } from "../utils/appPaths";
import { runCommand } from "../utils/processUtils";
import {
  ipcChannels,
  type ConnectInfo,
  type ExternalConnectivity,
  type FirewallPortRule,
  type GameMode,
  type LogEvent,
  type ServerConfig,
  type ServerInstance,
  type ServerMetrics,
  type ServerStatus,
  type UpdateHistoryEntry
} from "../../shared/ipc";
import type { AppLogger } from "../utils/logger";
import type { SteamCmdService } from "../steamcmd/steamCmdService";
import { writeServerCfg } from "./serverConfig";
import { InstanceStore, type StoredServerInstance } from "./instanceStore";
import { UpdateHistoryStore } from "./updateHistoryStore";

const minFreeSpaceBytes = 75 * 1024 * 1024 * 1024;
const maxInstallAttempts = 3;
const maxRecentLogs = 80;
const automaticBaseUpdateIntervalMs = 60 * 60 * 1000;
const ignoredServerLogFragments = [
  "CTextConsoleWin::GetLine: !GetNumberOfConsoleInputEvents",
  "UNEXPECTED LONG FRAME DETECTED"
];

interface RuntimeInstance {
  process: ChildProcessByStdio<null, Readable, Readable>;
  status: ServerStatus;
  startedAt: string | null;
  playersConnected: number;
  metrics: ServerMetrics;
  metricsTimer: NodeJS.Timeout | null;
  hideWindowTimer: NodeJS.Timeout | null;
}

const emptyMetrics: ServerMetrics = {
  cpuPercent: 0,
  memoryMb: 0
};

const gameModeLaunchArgs: Record<GameMode, { gameType: string; gameMode: string }> = {
  casual: { gameType: "0", gameMode: "0" },
  competitive: { gameType: "0", gameMode: "1" },
  wingman: { gameType: "0", gameMode: "2" },
  deathmatch: { gameType: "1", gameMode: "2" }
};

export class Cs2ServerService {
  private runtimes = new Map<string, RuntimeInstance>();
  private recentLogs = new Map<string, LogEvent[]>();
  private window: BrowserWindow | null = null;
  private automaticBaseUpdateTimer: NodeJS.Timeout | null = null;
  private baseUpdateRunning = false;

  public constructor(
    private readonly steamCmd: SteamCmdService,
    private readonly logger: AppLogger,
    private readonly instances: InstanceStore,
    private readonly updateHistory: UpdateHistoryStore
  ) {}

  public setWindow(window: BrowserWindow): void {
    this.window = window;
  }

  public hasActiveServers(): boolean {
    return this.runtimes.size > 0;
  }

  public async isInstalled(): Promise<boolean> {
    try {
      await fs.access(appPaths.serverExe);
      return true;
    } catch {
      return false;
    }
  }

  public async installOrUpdate(): Promise<void> {
    if (this.baseUpdateRunning) {
      throw new Error("Atualizacao da base CS2 ja esta em andamento.");
    }

    const startedAt = new Date().toISOString();
    this.baseUpdateRunning = true;
    try {
      await this.steamCmd.ensureInstalled();
      await fs.mkdir(appPaths.cs2Base, { recursive: true });
      await this.ensureEnoughDiskSpace();
      this.logger.info("steamcmd", "Instalando/atualizando base compartilhada CS2 (app 730).");

      for (let attempt = 1; attempt <= maxInstallAttempts; attempt += 1) {
        this.logger.info("steamcmd", `Tentativa ${attempt}/${maxInstallAttempts}.`);
        const result = await this.runBaseUpdate(true);

        if (result.exitCode === 0) {
          this.logger.info("steamcmd", "Base compartilhada CS2 instalada/atualizada.");
          await this.recordUpdateHistory(startedAt, "manual", this.getUpdateStatus(`${result.stdout}\n${result.stderr}`), "Atualizacao manual concluida.");
          return;
        }

        const output = `${result.stdout}\n${result.stderr}\n${await this.readSteamCmdStderr()}`;
        if (await this.isInstalled()) {
          this.logger.info("steamcmd", "SteamCMD retornou erro, mas o executavel do servidor foi encontrado.");
          await this.recordUpdateHistory(startedAt, "manual", "failed", "SteamCMD retornou erro, mas o executavel do servidor foi encontrado.");
          return;
        }

        this.logger.error("steamcmd", `SteamCMD retornou codigo ${result.exitCode}.`);
        if (output.includes("0x202")) {
          this.logger.error(
            "steamcmd",
            "Estado 0x202 detectado: download/validacao incompleta. Verifique espaco livre em C: e estabilidade da conexao."
          );
          await this.cleanPartialDownload();
        }

        if (attempt === maxInstallAttempts) {
          await this.recordUpdateHistory(startedAt, "manual", "failed", this.buildInstallError(result.exitCode, output));
          throw new Error(this.buildInstallError(result.exitCode, output));
        }

        await new Promise((resolve) => setTimeout(resolve, 3000));
      }
    } catch (error) {
      const message = error instanceof Error ? error.message : String(error);
      await this.recordUpdateHistory(startedAt, "manual", "failed", message);
      throw error;
    } finally {
      this.baseUpdateRunning = false;
    }
  }

  public startAutomaticBaseUpdates(): void {
    if (this.automaticBaseUpdateTimer) {
      return;
    }

    this.logger.info("steamcmd", "Atualizacao automatica da base CS2 habilitada. Intervalo: 1 hora.");
    this.automaticBaseUpdateTimer = setInterval(() => {
      void this.checkBaseUpdate().catch((error: Error) => {
        this.logger.error("steamcmd", `Falha na verificacao automatica da base CS2: ${error.message}`);
      });
    }, automaticBaseUpdateIntervalMs);
  }

  public stopAutomaticBaseUpdates(): void {
    if (!this.automaticBaseUpdateTimer) {
      return;
    }

    clearInterval(this.automaticBaseUpdateTimer);
    this.automaticBaseUpdateTimer = null;
  }

  private async checkBaseUpdate(): Promise<void> {
    if (this.baseUpdateRunning) {
      this.logger.info("steamcmd", "Verificacao automatica ignorada: atualizacao da base ja esta em andamento.");
      return;
    }

    const startedAt = new Date().toISOString();
    this.baseUpdateRunning = true;
    try {
      await this.steamCmd.ensureInstalled();
      await fs.mkdir(appPaths.cs2Base, { recursive: true });
      this.logger.info("steamcmd", "Verificando atualizacoes da base CS2.");
      const result = await this.runBaseUpdate(false);
      const output = `${result.stdout}\n${result.stderr}`;

      if (result.exitCode !== 0) {
        await this.recordUpdateHistory(startedAt, "automatic", "failed", `SteamCMD retornou codigo ${result.exitCode}.`);
        throw new Error(`SteamCMD retornou codigo ${result.exitCode}: ${output.replace(/\s+/g, " ").trim()}`);
      }

      if (/already up to date/i.test(output)) {
        await this.recordUpdateHistory(startedAt, "automatic", "already-current", "Base CS2 ja estava atualizada.");
        return;
      }

      this.logger.info("steamcmd", "Base CS2 atualizada automaticamente.");
      await this.recordUpdateHistory(startedAt, "automatic", "updated", "Base CS2 atualizada automaticamente.");
    } finally {
      this.baseUpdateRunning = false;
    }
  }

  public async getUpdateHistory(): Promise<UpdateHistoryEntry[]> {
    return this.updateHistory.load();
  }

  private runBaseUpdate(validate: boolean) {
    const args = ["+force_install_dir", appPaths.cs2Base, "+login", "anonymous", "+app_update", "730"];
    if (validate) {
      args.push("validate");
    }
    args.push("+quit");

    return runCommand(
      appPaths.steamcmdExe,
      args,
      (line) => this.logger.info("steamcmd", line),
      (line) => this.logger.error("steamcmd", line)
    );
  }

  private getUpdateStatus(output: string): UpdateHistoryEntry["status"] {
    return /already up to date/i.test(output) ? "already-current" : "updated";
  }

  private async recordUpdateHistory(
    startedAt: string,
    trigger: UpdateHistoryEntry["trigger"],
    status: UpdateHistoryEntry["status"],
    message: string
  ): Promise<void> {
    await this.updateHistory.add({
      startedAt,
      finishedAt: new Date().toISOString(),
      trigger,
      status,
      message
    });
  }

  public async createInstance(): Promise<void> {
    const instance = await this.instances.create();
    await this.writeInstanceConfig(instance);
    this.logInstance(instance.id, "info", "Instancia criada.");
  }

  public async deleteInstance(instanceId: string): Promise<void> {
    const runtime = this.runtimes.get(instanceId);
    if (runtime) {
      this.setStatus(instanceId, "stopping");
      runtime.process.kill("SIGTERM");
      await new Promise((resolve) => setTimeout(resolve, 1200));
      this.clearRuntime(instanceId);
    }

    const deleted = await this.instances.delete(instanceId);
    this.recentLogs.delete(instanceId);
    this.logger.info("app", `Instancia removida: ${deleted.name} (${deleted.id}).`);
  }

  public async saveConfig(instanceId: string, config: ServerConfig): Promise<void> {
    const instance = await this.instances.updateConfig(instanceId, config);
    await this.writeInstanceConfig(instance);
    this.logInstance(instanceId, "info", "Configuracao salva.");
    if (this.runtimes.has(instanceId)) {
      this.logInstance(instanceId, "info", "Reiniciando servidor para aplicar configuracao.");
      await this.restart(instanceId);
    }
  }

  public async getSnapshots(
    localHost: string,
    publicHost: string | null = null,
    accessibilityByPort = new Map<number, ExternalConnectivity>()
  ): Promise<ServerInstance[]> {
    const instances = await this.instances.loadAll();

    return Promise.all(
      instances.map(async (instance) => {
        await this.writeInstanceConfig(instance);
        const runtime = this.runtimes.get(instance.id);
        return {
          id: instance.id,
          name: instance.name,
          status: runtime?.status ?? "offline",
          config: instance.config,
          connect: this.getConnectInfo(
            localHost,
            publicHost,
            instance.config.port,
            runtime?.status === "online" || runtime?.status === "starting",
            accessibilityByPort.get(instance.config.port)
          ),
          startedAt: runtime?.startedAt ?? null,
          playersConnected: runtime?.playersConnected ?? 0,
          metrics: runtime?.metrics ?? emptyMetrics,
          recentLogs: this.recentLogs.get(instance.id) ?? [],
          paths: {
            root: getInstancePath(instance.id),
            configFile: getInstancePath(instance.id, "server.cfg"),
            logs: getInstancePath(instance.id, "logs"),
            plugins: getInstancePath(instance.id, "plugins")
          }
        };
      })
    );
  }

  public async start(instanceId: string): Promise<void> {
    const instance = await this.getStoredInstance(instanceId);
    if (this.runtimes.has(instanceId)) {
      this.logInstance(instanceId, "info", "Servidor ja esta em execucao.");
      return;
    }

    if (!(await this.isInstalled())) {
      throw new Error("Base compartilhada CS2 ainda nao esta instalada.");
    }

    await this.writeInstanceConfig(instance);
    this.setStatus(instanceId, "starting");

    const configFile = getInstancePath(instanceId, "server.cfg");
    const gameMode = gameModeLaunchArgs[instance.config.gameMode];
    const args = [
      "-dedicated",
      "-console",
      "-usercon",
      "-port",
      String(instance.config.port),
      "+map",
      instance.config.map,
      "+game_type",
      gameMode.gameType,
      "+game_mode",
      gameMode.gameMode,
      "+maxplayers",
      String(instance.config.maxPlayers),
      "+servercfgfile",
      configFile
    ];

    this.logInstance(instanceId, "info", `Iniciando servidor: ${appPaths.serverExe} ${args.join(" ")}`);
    const process = spawn(appPaths.serverExe, args, {
      cwd: appPaths.cs2Base,
      windowsHide: true,
      stdio: ["ignore", "pipe", "pipe"]
    });

    const runtime: RuntimeInstance = {
      process,
      status: "starting",
      startedAt: null,
      playersConnected: 0,
      metrics: { ...emptyMetrics },
      metricsTimer: null,
      hideWindowTimer: null
    };
    this.runtimes.set(instanceId, runtime);

    process.stdout.on("data", (chunk: Buffer) => {
      this.logServerOutput(instanceId, chunk, "info");
    });

    process.stderr.on("data", (chunk: Buffer) => {
      this.logServerOutput(instanceId, chunk, "error");
    });

    process.on("error", (error) => {
      this.logInstance(instanceId, "error", `Erro no processo: ${error.message}`);
      this.clearRuntime(instanceId);
      this.setStatus(instanceId, "offline");
    });

    process.on("spawn", () => {
      runtime.startedAt = new Date().toISOString();
      this.setStatus(instanceId, "online");
      this.startWindowHiding(instanceId);
      this.startMetricsPolling(instanceId);
      this.logInstance(instanceId, "info", "Servidor online.");
    });

    process.on("close", (exitCode) => {
      this.logInstance(instanceId, "error", `Servidor encerrado${exitCode === null ? "." : ` com codigo ${exitCode}.`}`);
      this.clearRuntime(instanceId);
      this.setStatus(instanceId, "offline");
    });
  }

  public async stop(instanceId: string): Promise<void> {
    const runtime = this.runtimes.get(instanceId);
    if (!runtime) {
      this.setStatus(instanceId, "offline");
      return;
    }

    this.setStatus(instanceId, "stopping");
    this.logInstance(instanceId, "info", "Parando servidor...");
    runtime.process.kill("SIGTERM");
  }

  public async restart(instanceId: string): Promise<void> {
    await this.stop(instanceId);
    await this.waitUntilStopped(instanceId);
    await this.start(instanceId);
  }

  public async stopAll(): Promise<void> {
    await Promise.all([...this.runtimes.keys()].map((instanceId) => this.stop(instanceId)));
  }

  public async openInstanceFolder(instanceId: string): Promise<void> {
    await this.getStoredInstance(instanceId);
    await fs.mkdir(getInstancePath(instanceId), { recursive: true });
    await shell.openPath(getInstancePath(instanceId));
  }

  public async getFirewallPorts(): Promise<FirewallPortRule[]> {
    const command = `
$rules = Get-NetFirewallRule -DisplayName 'CS2 Server *' -ErrorAction SilentlyContinue |
  Where-Object { $_.DisplayName -match '^CS2 Server (UDP|TCP) ([0-9]{1,5})$' }
$items = foreach ($rule in $rules) {
  if ($rule.DisplayName -match '^CS2 Server (UDP|TCP) ([0-9]{1,5})$') {
    [pscustomobject]@{
      name = $rule.DisplayName
      protocol = $matches[1]
      port = [int]$matches[2]
      enabled = $rule.Enabled.ToString()
    }
  }
}
$items | ConvertTo-Json -Compress
`;

    const result = await runCommand("powershell.exe", ["-NoProfile", "-Command", command]);
    if (result.exitCode !== 0 || !result.stdout.trim()) {
      return [];
    }

    const parsed = JSON.parse(result.stdout.trim()) as unknown;
    const items = Array.isArray(parsed) ? parsed : [parsed];
    const byPort = new Map<number, FirewallPortRule>();

    for (const item of items) {
      if (!this.isFirewallRuleItem(item)) {
        continue;
      }

      if (!Number.isInteger(item.port) || item.port < 1 || item.port > 65535) {
        continue;
      }

      const port = item.port;
      const current = byPort.get(port) ?? { port, udp: false, tcp: false, ruleNames: [] };
      if (item.protocol === "UDP" && item.enabled !== "False") {
        current.udp = true;
      }
      if (item.protocol === "TCP" && item.enabled !== "False") {
        current.tcp = true;
      }
      current.ruleNames.push(item.name);
      byPort.set(port, current);
    }

    return [...byPort.values()].sort((left, right) => left.port - right.port);
  }

  public async openFirewallPort(instanceId: string): Promise<void> {
    const instance = await this.getStoredInstance(instanceId);
    const port = this.validateFirewallPort(instance.config.port);
    const scriptPath = path.join(appPaths.root, `open-firewall-${instance.id}-${port}.ps1`);

    await fs.mkdir(appPaths.root, { recursive: true });
    await fs.writeFile(scriptPath, this.getFirewallScript(port), "utf8");

    try {
      const result = await runCommand("powershell.exe", [
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-Command",
        `Start-Process -FilePath powershell.exe -Verb RunAs -Wait -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File','${scriptPath.replace(/'/g, "''")}')`
      ]);

      if (result.exitCode !== 0) {
        throw new Error(`Falha ao solicitar permissao de administrador para liberar a porta ${port}.`);
      }

      this.logger.info("app", `Regras do Firewall aplicadas para ${instance.name}: UDP/TCP ${port}.`);
    } finally {
      await fs.rm(scriptPath, { force: true });
    }
  }

  public async closeFirewallPort(port: number): Promise<void> {
    const validPort = this.validateFirewallPort(port);
    const scriptPath = path.join(appPaths.root, `close-firewall-${validPort}.ps1`);

    await fs.mkdir(appPaths.root, { recursive: true });
    await fs.writeFile(scriptPath, this.getRemoveFirewallScript(validPort), "utf8");

    try {
      const result = await runCommand("powershell.exe", [
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-Command",
        `Start-Process -FilePath powershell.exe -Verb RunAs -Wait -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File','${scriptPath.replace(/'/g, "''")}')`
      ]);

      if (result.exitCode !== 0) {
        throw new Error(`Falha ao solicitar permissao de administrador para remover regras da porta ${validPort}.`);
      }

      this.logger.info("app", `Regras do Firewall removidas para UDP/TCP ${validPort}.`);
    } finally {
      await fs.rm(scriptPath, { force: true });
    }
  }

  private async getStoredInstance(instanceId: string): Promise<StoredServerInstance> {
    const instances = await this.instances.loadAll();
    const instance = instances.find((item) => item.id === instanceId);
    if (!instance) {
      throw new Error("Instancia nao encontrada.");
    }

    return instance;
  }

  private async waitUntilStopped(instanceId: string): Promise<void> {
    const startedAt = Date.now();
    while (this.runtimes.has(instanceId) && Date.now() - startedAt < 10000) {
      await new Promise((resolve) => setTimeout(resolve, 250));
    }

    if (this.runtimes.has(instanceId)) {
      throw new Error("Servidor nao parou dentro do tempo limite para reiniciar.");
    }
  }

  private validateFirewallPort(port: number): number {
    if (!Number.isInteger(port) || port < 1 || port > 65535) {
      throw new Error(`Porta invalida para regra de firewall: ${port}.`);
    }

    return port;
  }

  private getFirewallScript(port: number): string {
    return `
$ErrorActionPreference = 'Stop'
$port = ${port}
$rules = @(
  @{ Name = "CS2 Server UDP ${port}"; Protocol = "UDP" },
  @{ Name = "CS2 Server TCP ${port}"; Protocol = "TCP" }
)

foreach ($rule in $rules) {
  $existing = Get-NetFirewallRule -DisplayName $rule.Name -ErrorAction SilentlyContinue
  if (-not $existing) {
    New-NetFirewallRule -DisplayName $rule.Name -Direction Inbound -Action Allow -Protocol $rule.Protocol -LocalPort $port -Profile Any | Out-Null
  }
}
`;
  }

  private getRemoveFirewallScript(port: number): string {
    return `
$ErrorActionPreference = 'Stop'
$ruleNames = @("CS2 Server UDP ${port}", "CS2 Server TCP ${port}")
foreach ($ruleName in $ruleNames) {
  $existing = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
  if ($existing) {
    $existing | Remove-NetFirewallRule
  }
}
`;
  }

  private isFirewallRuleItem(item: unknown): item is { name: string; protocol: "UDP" | "TCP"; port: number; enabled: string } {
    if (!item || typeof item !== "object") {
      return false;
    }

    const record = item as Record<string, unknown>;
    return (
      typeof record.name === "string" &&
      (record.protocol === "UDP" || record.protocol === "TCP") &&
      typeof record.port === "number" &&
      typeof record.enabled === "string"
    );
  }

  private getConnectInfo(
    localHost: string,
    publicHost: string | null,
    port: number,
    serverListening: boolean,
    accessibility?: ExternalConnectivity
  ): ConnectInfo {
    const publicAddress = publicHost ? `${publicHost}:${port}` : null;
    const localAddress = `${localHost}:${port}`;
    const preferredAddress = publicAddress ?? localAddress;

    return {
      host: localHost,
      localHost,
      publicHost,
      port,
      localAddress,
      publicAddress,
      preferredAddress,
      steamUrl: `steam://connect/${preferredAddress}`,
      consoleCommand: `connect ${preferredAddress}`,
      publicConsoleCommand: publicAddress ? `connect ${publicAddress}` : null,
      accessibility: this.getServerAwareConnectivity(publicHost, serverListening, accessibility)
    };
  }

  private getServerAwareConnectivity(
    publicHost: string | null,
    serverListening: boolean,
    accessibility?: ExternalConnectivity
  ): ExternalConnectivity {
    if (!publicHost) {
      return {
        status: "unavailable",
        checkedAt: accessibility?.checkedAt ?? null,
        message: serverListening
          ? "Servidor ativo. IP publico indisponivel."
          : "Servidor nao esta em execucao.",
        serverListening,
        externalValidated: false,
        routerForwarding: "unknown"
      };
    }

    if (accessibility?.externalValidated) {
      return {
        ...accessibility,
        serverListening,
        routerForwarding: accessibility.status === "accessible" ? "confirmed" : accessibility.routerForwarding
      };
    }

    return {
      status: "unknown",
      checkedAt: accessibility?.checkedAt ?? null,
      message: serverListening
        ? "Servidor ativo. A conexao externa ainda nao foi verificada."
        : "Servidor nao esta em execucao.",
      serverListening,
      externalValidated: false,
      routerForwarding: "unknown"
    };
  }

  private async writeInstanceConfig(instance: StoredServerInstance): Promise<void> {
    await fs.mkdir(getInstancePath(instance.id, "logs"), { recursive: true });
    await fs.mkdir(getInstancePath(instance.id, "plugins"), { recursive: true });
    await writeServerCfg(getInstancePath(instance.id, "server.cfg"), instance.config);
  }

  private setStatus(instanceId: string, status: ServerStatus): void {
    const runtime = this.runtimes.get(instanceId);
    if (runtime) {
      runtime.status = status;
    }

    this.window?.webContents.send(ipcChannels.status, { instanceId, status });
  }

  private clearRuntime(instanceId: string): void {
    const runtime = this.runtimes.get(instanceId);
    if (runtime?.metricsTimer) {
      clearInterval(runtime.metricsTimer);
    }
    if (runtime?.hideWindowTimer) {
      clearInterval(runtime.hideWindowTimer);
    }

    this.runtimes.delete(instanceId);
  }

  private logInstance(instanceId: string, level: LogEvent["level"], line: string): void {
    const event: LogEvent = {
      source: "server",
      level,
      line,
      timestamp: new Date().toISOString(),
      instanceId
    };
    const current = this.recentLogs.get(instanceId) ?? [];
    this.recentLogs.set(instanceId, [...current.slice(-(maxRecentLogs - 1)), event]);
    this.logger.log(event);
  }

  private logServerOutput(instanceId: string, chunk: Buffer, level: "info" | "error"): void {
    chunk
      .toString()
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter((line) => line.length > 0)
      .filter((line) => !ignoredServerLogFragments.some((fragment) => line.includes(fragment)))
      .forEach((line) => {
        this.updatePlayerCountFromLog(instanceId, line);
        this.logInstance(instanceId, level, line);
      });
  }

  private updatePlayerCountFromLog(instanceId: string, line: string): void {
    const runtime = this.runtimes.get(instanceId);
    if (!runtime) {
      return;
    }

    if (/connected/i.test(line)) {
      runtime.playersConnected += 1;
      return;
    }

    if (/disconnect|dropped|left/i.test(line)) {
      runtime.playersConnected = Math.max(0, runtime.playersConnected - 1);
    }
  }

  private startMetricsPolling(instanceId: string): void {
    const runtime = this.runtimes.get(instanceId);
    const pid = runtime?.process.pid;
    if (!runtime || !pid) {
      return;
    }

    runtime.metricsTimer = setInterval(() => {
      void this.readProcessMetrics(pid)
        .then((metrics) => {
          const current = this.runtimes.get(instanceId);
          if (current) {
            current.metrics = metrics;
          }
        })
        .catch(() => {
          const current = this.runtimes.get(instanceId);
          if (current) {
            current.metrics = { ...emptyMetrics };
          }
        });
    }, 5000);
  }

  private startWindowHiding(instanceId: string): void {
    const runtime = this.runtimes.get(instanceId);
    const pid = runtime?.process.pid;
    if (!runtime || !pid) {
      return;
    }

    let attempts = 0;
    runtime.hideWindowTimer = setInterval(() => {
      attempts += 1;
      void this.hideProcessWindows(pid);
      if (attempts >= 20) {
        const current = this.runtimes.get(instanceId);
        if (current?.hideWindowTimer) {
          clearInterval(current.hideWindowTimer);
          current.hideWindowTimer = null;
        }
      }
    }, 500);
  }

  private async hideProcessWindows(pid: number): Promise<void> {
    const command = `
$signature = @'
using System;
using System.Runtime.InteropServices;

public static class Win32WindowTools {
  public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

  [DllImport("user32.dll")]
  public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

  [DllImport("user32.dll")]
  public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

  [DllImport("user32.dll")]
  public static extern bool IsWindowVisible(IntPtr hWnd);

  [DllImport("user32.dll")]
  public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
'@
Add-Type -TypeDefinition $signature -ErrorAction SilentlyContinue
$targetPid = [uint32]${pid}
[Win32WindowTools]::EnumWindows({
  param([IntPtr]$hWnd, [IntPtr]$lParam)
  $windowPid = 0
  [void][Win32WindowTools]::GetWindowThreadProcessId($hWnd, [ref]$windowPid)
  if ($windowPid -eq $targetPid -and [Win32WindowTools]::IsWindowVisible($hWnd)) {
    [void][Win32WindowTools]::ShowWindow($hWnd, 0)
  }
  return $true
}, [IntPtr]::Zero)
`;

    await runCommand("powershell.exe", ["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", command]);
  }

  private async readProcessMetrics(pid: number): Promise<ServerMetrics> {
    const command = [
      "$p = Get-Process -Id",
      String(pid),
      "-ErrorAction SilentlyContinue;",
      "if ($p) {",
      "$cpu = 0;",
      "$c = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process | Where-Object { $_.IDProcess -eq",
      String(pid),
      "} | Select-Object -First 1;",
      "if ($c) { $cpu = [double]$c.PercentProcessorTime };",
      "[pscustomobject]@{ cpu=$cpu; mem=[math]::Round($p.WorkingSet64 / 1MB, 1) } | ConvertTo-Json -Compress",
      "}"
    ].join(" ");

    const result = await runCommand("powershell.exe", ["-NoProfile", "-Command", command]);
    if (result.exitCode !== 0 || !result.stdout.trim()) {
      return { ...emptyMetrics };
    }

    const parsed = JSON.parse(result.stdout.trim()) as { cpu?: number; mem?: number };
    return {
      cpuPercent: Number(parsed.cpu ?? 0),
      memoryMb: Number(parsed.mem ?? 0)
    };
  }

  private async ensureEnoughDiskSpace(): Promise<void> {
    const freeBytes = await this.getFreeDiskBytes();
    if (freeBytes === null) {
      this.logger.info("steamcmd", "Nao foi possivel detectar espaco livre em disco automaticamente.");
      return;
    }

    const freeGb = Math.floor(freeBytes / 1024 / 1024 / 1024);
    this.logger.info("steamcmd", `Espaco livre detectado em C:: ${freeGb} GB.`);
    if (freeBytes < minFreeSpaceBytes) {
      throw new Error(
        `Espaco insuficiente em C:. O CS2 dedicado baixa cerca de 60 GB; deixe pelo menos 75 GB livres. Livre agora: ${freeGb} GB.`
      );
    }
  }

  private async getFreeDiskBytes(): Promise<number | null> {
    const drive = path.parse(appPaths.root).root.replace("\\", "");
    const result = await runCommand("powershell.exe", [
      "-NoProfile",
      "-Command",
      `(Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='${drive}'").FreeSpace`
    ]);

    if (result.exitCode !== 0) {
      return null;
    }

    const parsed = Number.parseInt(result.stdout.trim(), 10);
    return Number.isFinite(parsed) ? parsed : null;
  }

  private async cleanPartialDownload(): Promise<void> {
    const partialPaths = [
      path.join(appPaths.cs2Base, "steamapps", "downloading", "730"),
      path.join(appPaths.cs2Base, "steamapps", "temp", "730")
    ];

    for (const partialPath of partialPaths) {
      await fs.rm(partialPath, { recursive: true, force: true });
    }
    this.logger.info("steamcmd", "Arquivos parciais da tentativa anterior foram limpos.");
  }

  private async readSteamCmdStderr(): Promise<string> {
    try {
      return await fs.readFile(path.join(appPaths.steamcmd, "logs", "stderr.txt"), "utf8");
    } catch {
      return "";
    }
  }

  private buildInstallError(exitCode: number, output: string): string {
    const compactOutput = output.replace(/\s+/g, " ").trim();
    if (compactOutput.includes("0x202")) {
      return `SteamCMD falhou com codigo ${exitCode} e estado 0x202. Normalmente isso indica falta de espaco em disco ou validacao/download incompleto. Libere pelo menos 75 GB em C:, feche Steam/SteamCMD abertos e tente novamente.`;
    }

    return `SteamCMD finalizou com codigo ${exitCode}: ${compactOutput}`;
  }
}
