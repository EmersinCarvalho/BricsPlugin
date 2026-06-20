export type ServerStatus = "offline" | "starting" | "online" | "stopping";
export type GameMode = "casual" | "competitive" | "wingman" | "deathmatch";

export interface ServerConfig {
  hostname: string;
  map: string;
  gameMode: GameMode;
  maxPlayers: number;
  password: string;
  tickrate: number;
  port: number;
}

export interface ConnectInfo {
  host: string;
  localHost: string;
  publicHost: string | null;
  port: number;
  localAddress: string;
  publicAddress: string | null;
  preferredAddress: string;
  steamUrl: string;
  consoleCommand: string;
  publicConsoleCommand: string | null;
  accessibility: ExternalConnectivity;
}

export type ExternalConnectivityStatus = "accessible" | "pending" | "unknown" | "closed" | "unavailable";

export interface ExternalConnectivity {
  status: ExternalConnectivityStatus;
  checkedAt: string | null;
  message: string;
  serverListening: boolean;
  externalValidated: boolean;
  routerForwarding: "confirmed" | "unknown";
}

export interface ServerMetrics {
  cpuPercent: number;
  memoryMb: number;
}

export interface LogEvent {
  source: "steamcmd" | "server" | "app";
  level: "info" | "error";
  line: string;
  timestamp: string;
  instanceId?: string;
}

export interface ServerInstance {
  id: string;
  name: string;
  status: ServerStatus;
  config: ServerConfig;
  connect: ConnectInfo;
  startedAt: string | null;
  playersConnected: number;
  metrics: ServerMetrics;
  recentLogs: LogEvent[];
  paths: {
    root: string;
    configFile: string;
    logs: string;
    plugins: string;
  };
}

export interface SystemResources {
  cpuPercent: number;
  cpuCores: number;
  memoryUsedMb: number;
  memoryTotalMb: number;
  diskFreeGb: number;
  diskTotalGb: number;
}

export interface UpdateHistoryEntry {
  id: string;
  startedAt: string;
  finishedAt: string;
  trigger: "manual" | "automatic";
  status: "updated" | "already-current" | "failed";
  message: string;
}

export interface AppSettings {
  steamWebApiKey: string;
  maxServers: number | null;
}

export interface ServerCapacity {
  suggestedMaxServers: number;
  effectiveMaxServers: number;
  currentServers: number;
  status: "reasonable" | "regular" | "poor" | "over-limit";
  message: string;
}

export interface FirewallPortRule {
  port: number;
  udp: boolean;
  tcp: boolean;
  ruleNames: string[];
}

export type NatStatus = "direct" | "cgnat" | "incomplete";

export interface NetworkDiagnostic {
  publicIp: string | null;
  wanIp: string | null;
  localIp: string;
  natStatus: NatStatus;
  portForwardingStatus: "available" | "unlikely" | "unknown";
  firewallStatus: "open" | "partial" | "closed";
  serverStatus: "online" | "offline";
  checkedAt: string;
  message: string;
  recommendations: string[];
}

export interface AppState {
  steamCmdInstalled: boolean;
  serverInstalled: boolean;
  instances: ServerInstance[];
  firewallPorts: FirewallPortRule[];
  networkDiagnostic: NetworkDiagnostic;
  system: SystemResources;
  updateHistory: UpdateHistoryEntry[];
  settings: AppSettings;
  capacity: ServerCapacity;
  paths: {
    root: string;
    steamcmd: string;
    cs2Base: string;
    instances: string;
  };
}

export interface OperationResult {
  ok: boolean;
  message: string;
}

export interface InstanceStatusEvent {
  instanceId: string;
  status: ServerStatus;
}

export const ipcChannels = {
  getState: "app:get-state",
  installServer: "server:install",
  createInstance: "instance:create",
  deleteInstance: "instance:delete",
  saveConfig: "instance:save-config",
  saveSettings: "settings:save",
  startServer: "instance:start",
  stopServer: "instance:stop",
  restartServer: "instance:restart",
  openServerFolder: "instance:open-folder",
  openConnectLink: "instance:open-connect-link",
  copyConnectCommand: "connect:copy-command",
  openFirewallPort: "instance:open-firewall-port",
  closeFirewallPort: "firewall:close-port",
  log: "log:event",
  status: "server:status"
} as const;

export interface ElectronApi {
  getState: () => Promise<AppState>;
  installServer: () => Promise<OperationResult>;
  createInstance: () => Promise<OperationResult>;
  deleteInstance: (instanceId: string) => Promise<OperationResult>;
  saveConfig: (instanceId: string, config: ServerConfig) => Promise<OperationResult>;
  saveSettings: (settings: AppSettings) => Promise<OperationResult>;
  startServer: (instanceId: string) => Promise<OperationResult>;
  stopServer: (instanceId: string) => Promise<OperationResult>;
  restartServer: (instanceId: string) => Promise<OperationResult>;
  openServerFolder: (instanceId: string) => Promise<OperationResult>;
  openConnectLink: (instanceId: string) => Promise<OperationResult>;
  copyConnectCommand: (command: string) => Promise<OperationResult>;
  openFirewallPort: (instanceId: string) => Promise<OperationResult>;
  closeFirewallPort: (port: number) => Promise<OperationResult>;
  onLog: (callback: (event: LogEvent) => void) => () => void;
  onStatus: (callback: (event: InstanceStatusEvent) => void) => () => void;
}
