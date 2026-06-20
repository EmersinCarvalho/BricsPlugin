import { useCallback, useEffect, useRef, useState } from "react";
import type {
  AppSettings,
  AppState,
  ElectronApi,
  LogEvent,
  OperationResult,
  ServerConfig
} from "../../shared/ipc";

export interface UseAppState {
  state: AppState | null;
  logs: LogEvent[];
  logsPaused: boolean;
  busy: boolean;
  setLogsPaused: (paused: boolean) => void;
  refresh: () => Promise<void>;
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
}

export function useAppState(): UseAppState {
  const api = window.electronApi ?? previewApi;
  const [state, setState] = useState<AppState | null>(null);
  const [logs, setLogs] = useState<LogEvent[]>([]);
  const [logsPaused, setLogsPausedState] = useState(false);
  const logsPausedRef = useRef(false);
  const [busy, setBusy] = useState(false);

  const setLogsPaused = useCallback((paused: boolean) => {
    logsPausedRef.current = paused;
    setLogsPausedState(paused);
  }, []);

  const refresh = useCallback(async () => {
    try {
      setState(await api.getState());
    } catch (error) {
      const message = error instanceof Error ? error.message : "Erro desconhecido ao carregar estado.";
      setLogs((current) => [
        ...current,
        {
          source: "app",
          level: "error",
          line: message,
          timestamp: new Date().toISOString()
        }
      ]);
    }
  }, []);

  const run = useCallback(
    async (action: () => Promise<OperationResult>): Promise<OperationResult> => {
      setBusy(true);
      try {
        const result = await action();
        await refresh();
        return result;
      } finally {
        setBusy(false);
      }
    },
    [refresh]
  );

  useEffect(() => {
    void refresh();
    const refreshTimer = window.setInterval(() => void refresh(), 5000);

    const removeLogListener = api.onLog((event) => {
      if (logsPausedRef.current) {
        return;
      }

      setLogs((current) => [...current.slice(-499), event]);
      if (event.instanceId) {
        setState((current) => {
          if (!current) {
            return current;
          }

          return {
            ...current,
            instances: current.instances.map((instance) =>
              instance.id === event.instanceId
                ? { ...instance, recentLogs: [...instance.recentLogs.slice(-79), event] }
                : instance
            )
          };
        });
      }
    });

    const removeStatusListener = api.onStatus((event) => {
      setState((current) => {
        if (!current) {
          return current;
        }

        return {
          ...current,
          instances: current.instances.map((instance) =>
            instance.id === event.instanceId ? { ...instance, status: event.status } : instance
          )
        };
      });
    });

    return () => {
      window.clearInterval(refreshTimer);
      removeLogListener();
      removeStatusListener();
    };
  }, [refresh]);

  return {
    state,
    logs,
    logsPaused,
    busy,
    setLogsPaused,
    refresh,
    installServer: () => run(() => api.installServer()),
    createInstance: () => run(() => api.createInstance()),
    deleteInstance: (instanceId) => run(() => api.deleteInstance(instanceId)),
    saveConfig: (instanceId, config) => run(() => api.saveConfig(instanceId, config)),
    saveSettings: (settings) => run(() => api.saveSettings(settings)),
    startServer: (instanceId) => run(() => api.startServer(instanceId)),
    stopServer: (instanceId) => run(() => api.stopServer(instanceId)),
    restartServer: (instanceId) => run(() => api.restartServer(instanceId)),
    openServerFolder: (instanceId) => run(() => api.openServerFolder(instanceId)),
    openConnectLink: (instanceId) => run(() => api.openConnectLink(instanceId)),
    copyConnectCommand: (command) => run(() => api.copyConnectCommand(command)),
    openFirewallPort: (instanceId) => run(() => api.openFirewallPort(instanceId)),
    closeFirewallPort: (port) => run(() => api.closeFirewallPort(port))
  };
}

const previewApi: ElectronApi = {
  getState: async () => ({
    steamCmdInstalled: true,
    serverInstalled: true,
    system: {
      cpuPercent: 18.4,
      cpuCores: 8,
      memoryUsedMb: 9640,
      memoryTotalMb: 32768,
      diskFreeGb: 412,
      diskTotalGb: 930
    },
    paths: {
      root: "C:\\CS2Manager",
      steamcmd: "C:\\CS2Manager\\steamcmd",
      cs2Base: "C:\\CS2Manager\\cs2-base",
      instances: "C:\\CS2Manager\\instances"
    },
    updateHistory: [
      {
        id: "history-preview-1",
        startedAt: new Date(Date.now() - 3600_000).toISOString(),
        finishedAt: new Date(Date.now() - 3540_000).toISOString(),
        trigger: "automatic",
        status: "already-current",
        message: "Base CS2 ja estava atualizada."
      },
      {
        id: "history-preview-2",
        startedAt: new Date(Date.now() - 86_400_000).toISOString(),
        finishedAt: new Date(Date.now() - 86_340_000).toISOString(),
        trigger: "manual",
        status: "updated",
        message: "Atualizacao manual concluida."
      }
    ],
    settings: {
      steamWebApiKey: "",
      maxServers: null
    },
    firewallPorts: [
      { port: 27015, udp: true, tcp: true, ruleNames: ["CS2 Server UDP 27015", "CS2 Server TCP 27015"] },
      { port: 27016, udp: true, tcp: false, ruleNames: ["CS2 Server UDP 27016"] }
    ],
    networkDiagnostic: {
      publicIp: "187.44.10.25",
      wanIp: "100.64.18.9",
      localIp: "192.168.1.80",
      natStatus: "cgnat",
      portForwardingStatus: "unlikely",
      firewallStatus: "open",
      serverStatus: "online",
      checkedAt: new Date().toISOString(),
      message: "CGNAT detectado. Esta conexao nao permite Port Forwarding direto. Para hospedar um servidor CS2 com baixa latencia, solicite um IPv4 publico a sua operadora.",
      recommendations: [
        "Solicitar IPv4 publico a operadora.",
        "Usar Port Forwarding apenas com IPv4 publico.",
        "Considerar VPS ou servidor dedicado como alternativa profissional."
      ]
    },
    capacity: {
      suggestedMaxServers: 4,
      effectiveMaxServers: 4,
      currentServers: 2,
      status: "reasonable",
      message: "Razoavel para este sistema. Ainda ha margem para operar os servidores configurados."
    },
    instances: [
      {
        id: "server-1",
        name: "CS2 Mirage Prime",
        status: "online",
        config: { hostname: "CS2 Mirage Prime", map: "de_mirage", gameMode: "competitive", maxPlayers: 16, password: "", tickrate: 64, port: 27015 },
        connect: {
          host: "192.168.1.80",
          localHost: "192.168.1.80",
          publicHost: "187.44.10.25",
          port: 27015,
          localAddress: "192.168.1.80:27015",
          publicAddress: "187.44.10.25:27015",
          preferredAddress: "187.44.10.25:27015",
          steamUrl: "steam://connect/187.44.10.25:27015",
          consoleCommand: "connect 187.44.10.25:27015",
          publicConsoleCommand: "connect 187.44.10.25:27015",
          accessibility: {
            status: "accessible",
            checkedAt: new Date().toISOString(),
            message: "Acessibilidade externa validada por teste externo.",
            serverListening: true,
            externalValidated: true,
            routerForwarding: "confirmed"
          }
        },
        startedAt: new Date(Date.now() - 7200_000).toISOString(),
        playersConnected: 8,
        metrics: { cpuPercent: 11.2, memoryMb: 1840.4 },
        recentLogs: [
          { source: "server", level: "info", line: "Servidor online.", timestamp: new Date().toISOString(), instanceId: "server-1" },
          { source: "server", level: "info", line: "Player connected: 7656119...", timestamp: new Date().toISOString(), instanceId: "server-1" }
        ],
        paths: {
          root: "C:\\CS2Manager\\instances\\server-1",
          configFile: "C:\\CS2Manager\\instances\\server-1\\server.cfg",
          logs: "C:\\CS2Manager\\instances\\server-1\\logs",
          plugins: "C:\\CS2Manager\\instances\\server-1\\plugins"
        }
      },
      {
        id: "server-2",
        name: "CS2 Dust Training",
        status: "offline",
        config: { hostname: "CS2 Dust Training", map: "de_dust2", gameMode: "deathmatch", maxPlayers: 12, password: "", tickrate: 128, port: 27016 },
        connect: {
          host: "192.168.1.80",
          localHost: "192.168.1.80",
          publicHost: "187.44.10.25",
          port: 27016,
          localAddress: "192.168.1.80:27016",
          publicAddress: "187.44.10.25:27016",
          preferredAddress: "187.44.10.25:27016",
          steamUrl: "steam://connect/187.44.10.25:27016",
          consoleCommand: "connect 187.44.10.25:27016",
          publicConsoleCommand: "connect 187.44.10.25:27016",
          accessibility: {
            status: "unknown",
            checkedAt: new Date().toISOString(),
            message: "Servidor nao esta em execucao.",
            serverListening: false,
            externalValidated: false,
            routerForwarding: "unknown"
          }
        },
        startedAt: null,
        playersConnected: 0,
        metrics: { cpuPercent: 0, memoryMb: 0 },
        recentLogs: [],
        paths: {
          root: "C:\\CS2Manager\\instances\\server-2",
          configFile: "C:\\CS2Manager\\instances\\server-2\\server.cfg",
          logs: "C:\\CS2Manager\\instances\\server-2\\logs",
          plugins: "C:\\CS2Manager\\instances\\server-2\\plugins"
        }
      }
    ]
  }),
  installServer: async () => ({ ok: true, message: "Base CS2 atualizada." }),
  createInstance: async () => ({ ok: true, message: "Instância criada." }),
  deleteInstance: async () => ({ ok: true, message: "Instância removida." }),
  saveConfig: async () => ({ ok: true, message: "Configuração salva." }),
  saveSettings: async () => ({ ok: true, message: "Configurações salvas." }),
  startServer: async () => ({ ok: true, message: "Servidor iniciado." }),
  stopServer: async () => ({ ok: true, message: "Servidor parado." }),
  restartServer: async () => ({ ok: true, message: "Servidor reiniciado." }),
  openServerFolder: async () => ({ ok: true, message: "Pasta aberta." }),
  openConnectLink: async () => ({ ok: true, message: "Link aberto no Steam." }),
  copyConnectCommand: async () => ({ ok: true, message: "Comando connect copiado." }),
  openFirewallPort: async () => ({ ok: true, message: "Regras do Firewall do Windows aplicadas." }),
  closeFirewallPort: async () => ({ ok: true, message: "Regras do Firewall removidas." }),
  onLog: () => () => undefined,
  onStatus: () => () => undefined
};
