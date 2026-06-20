import { contextBridge, ipcRenderer } from "electron";
import {
  ipcChannels,
  type AppSettings,
  type AppState,
  type ElectronApi,
  type InstanceStatusEvent,
  type LogEvent,
  type OperationResult,
  type ServerConfig
} from "../shared/ipc";

const api: ElectronApi = {
  getState: () => ipcRenderer.invoke(ipcChannels.getState) as Promise<AppState>,
  installServer: () => ipcRenderer.invoke(ipcChannels.installServer) as Promise<OperationResult>,
  createInstance: () => ipcRenderer.invoke(ipcChannels.createInstance) as Promise<OperationResult>,
  deleteInstance: (instanceId: string) =>
    ipcRenderer.invoke(ipcChannels.deleteInstance, instanceId) as Promise<OperationResult>,
  saveConfig: (instanceId: string, config: ServerConfig) =>
    ipcRenderer.invoke(ipcChannels.saveConfig, instanceId, config) as Promise<OperationResult>,
  saveSettings: (settings: AppSettings) => ipcRenderer.invoke(ipcChannels.saveSettings, settings) as Promise<OperationResult>,
  startServer: (instanceId: string) => ipcRenderer.invoke(ipcChannels.startServer, instanceId) as Promise<OperationResult>,
  stopServer: (instanceId: string) => ipcRenderer.invoke(ipcChannels.stopServer, instanceId) as Promise<OperationResult>,
  restartServer: (instanceId: string) => ipcRenderer.invoke(ipcChannels.restartServer, instanceId) as Promise<OperationResult>,
  openServerFolder: (instanceId: string) =>
    ipcRenderer.invoke(ipcChannels.openServerFolder, instanceId) as Promise<OperationResult>,
  openConnectLink: (instanceId: string) =>
    ipcRenderer.invoke(ipcChannels.openConnectLink, instanceId) as Promise<OperationResult>,
  copyConnectCommand: (command: string) =>
    ipcRenderer.invoke(ipcChannels.copyConnectCommand, command) as Promise<OperationResult>,
  openFirewallPort: (instanceId: string) =>
    ipcRenderer.invoke(ipcChannels.openFirewallPort, instanceId) as Promise<OperationResult>,
  closeFirewallPort: (port: number) =>
    ipcRenderer.invoke(ipcChannels.closeFirewallPort, port) as Promise<OperationResult>,
  onLog: (callback: (event: LogEvent) => void) => {
    const listener = (_event: Electron.IpcRendererEvent, payload: LogEvent): void => callback(payload);
    ipcRenderer.on(ipcChannels.log, listener);
    return () => ipcRenderer.removeListener(ipcChannels.log, listener);
  },
  onStatus: (callback: (event: InstanceStatusEvent) => void) => {
    const listener = (_event: Electron.IpcRendererEvent, payload: InstanceStatusEvent): void => callback(payload);
    ipcRenderer.on(ipcChannels.status, listener);
    return () => ipcRenderer.removeListener(ipcChannels.status, listener);
  }
};

contextBridge.exposeInMainWorld("electronApi", api);
