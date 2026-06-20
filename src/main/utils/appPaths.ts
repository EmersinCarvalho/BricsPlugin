import path from "node:path";

export const appPaths = {
  root: "C:\\CS2Manager",
  steamcmd: "C:\\CS2Manager\\steamcmd",
  cs2Base: "C:\\CS2Manager\\cs2-base",
  instances: "C:\\CS2Manager\\instances",
  instancesStore: "C:\\CS2Manager\\instances.json",
  settingsStore: "C:\\CS2Manager\\settings.json",
  updateHistoryStore: "C:\\CS2Manager\\update-history.json",
  steamcmdZip: "C:\\CS2Manager\\steamcmd.zip",
  steamcmdExe: "C:\\CS2Manager\\steamcmd\\steamcmd.exe",
  serverExe: "C:\\CS2Manager\\cs2-base\\game\\bin\\win64\\cs2.exe"
} as const;

export function getInstancePath(instanceId: string, ...parts: string[]): string {
  return path.join(appPaths.instances, instanceId, ...parts);
}
