import fs from "node:fs/promises";
import path from "node:path";
import { appPaths } from "../utils/appPaths";
import type { AppSettings } from "../../shared/ipc";

const defaultSettings: AppSettings = {
  steamWebApiKey: "",
  maxServers: null
};

function normalizeSettings(value: Partial<AppSettings>): AppSettings {
  const maxServers = value.maxServers;
  return {
    steamWebApiKey: value.steamWebApiKey?.trim() ?? defaultSettings.steamWebApiKey,
    maxServers: typeof maxServers === "number" && Number.isInteger(maxServers) && maxServers > 0 ? maxServers : null
  };
}

export class SettingsStore {
  public async load(): Promise<AppSettings> {
    try {
      const content = await fs.readFile(appPaths.settingsStore, "utf8");
      return normalizeSettings(JSON.parse(content) as Partial<AppSettings>);
    } catch {
      await this.save(defaultSettings);
      return defaultSettings;
    }
  }

  public async save(settings: AppSettings): Promise<AppSettings> {
    const normalized = normalizeSettings(settings);
    await fs.mkdir(path.dirname(appPaths.settingsStore), { recursive: true });
    await fs.writeFile(appPaths.settingsStore, JSON.stringify(normalized, null, 2), "utf8");
    return normalized;
  }
}
