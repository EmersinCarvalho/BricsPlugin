import fs from "node:fs/promises";
import path from "node:path";
import { appPaths, getInstancePath } from "../utils/appPaths";
import type { GameMode, ServerConfig } from "../../shared/ipc";

export interface StoredServerInstance {
  id: string;
  name: string;
  config: ServerConfig;
}

const defaultConfig: ServerConfig = {
  hostname: "Meu Servidor CS2",
  map: "de_mirage",
  gameMode: "casual",
  maxPlayers: 12,
  password: "",
  tickrate: 64,
  port: 27015
};

function normalizeConfig(value: Partial<ServerConfig>, fallback: ServerConfig = defaultConfig): ServerConfig {
  const maxPlayers = value.maxPlayers;
  const tickrate = value.tickrate;
  const port = value.port;
  const gameMode = normalizeGameMode(value.gameMode, fallback.gameMode);

  return {
    hostname: value.hostname?.trim() || fallback.hostname,
    map: value.map?.trim() || fallback.map,
    gameMode,
    maxPlayers: typeof maxPlayers === "number" && Number.isInteger(maxPlayers) && maxPlayers > 0 ? maxPlayers : fallback.maxPlayers,
    password: value.password ?? fallback.password,
    tickrate: typeof tickrate === "number" && Number.isInteger(tickrate) && tickrate > 0 ? tickrate : fallback.tickrate,
    port: typeof port === "number" && Number.isInteger(port) && port > 0 ? port : fallback.port
  };
}

function normalizeGameMode(value: unknown, fallback: GameMode): GameMode {
  return value === "casual" || value === "competitive" || value === "wingman" || value === "deathmatch" ? value : fallback;
}

function normalizeInstance(value: Partial<StoredServerInstance>, index: number): StoredServerInstance {
  const id = value.id?.trim() || `server-${index + 1}`;
  const config = normalizeConfig(value.config ?? {}, { ...defaultConfig, port: defaultConfig.port + index });

  return {
    id,
    name: value.name?.trim() || `Servidor ${index + 1}`,
    config: {
      ...config,
      hostname: config.hostname === defaultConfig.hostname ? `Servidor CS2 ${index + 1}` : config.hostname
    }
  };
}

export class InstanceStore {
  public async loadAll(): Promise<StoredServerInstance[]> {
    try {
      const content = await fs.readFile(appPaths.instancesStore, "utf8");
      const parsed = JSON.parse(content) as Partial<StoredServerInstance>[];
      const instances = parsed.map((value, index) => normalizeInstance(value, index));
      if (instances.length > 0) {
        await this.ensureDirectories(instances);
        return instances;
      }
    } catch {
      // Create a default instance below.
    }

    const defaultInstance = normalizeInstance({}, 0);
    await this.saveAll([defaultInstance]);
    return [defaultInstance];
  }

  public async saveAll(instances: StoredServerInstance[]): Promise<void> {
    await fs.mkdir(appPaths.root, { recursive: true });
    await fs.writeFile(appPaths.instancesStore, JSON.stringify(instances, null, 2), "utf8");
    await this.ensureDirectories(instances);
  }

  public async create(): Promise<StoredServerInstance> {
    const instances = await this.loadAll();
    const usedIds = new Set(instances.map((instance) => instance.id));
    const usedPorts = new Set(instances.map((instance) => instance.config.port));
    let index = instances.length + 1;
    let id = `server-${index}`;

    while (usedIds.has(id)) {
      index += 1;
      id = `server-${index}`;
    }

    let port = 27015 + instances.length;
    while (usedPorts.has(port)) {
      port += 1;
    }

    const instance: StoredServerInstance = {
      id,
      name: `Servidor ${index}`,
      config: {
        ...defaultConfig,
        hostname: `Servidor CS2 ${index}`,
        port
      }
    };

    await this.saveAll([...instances, instance]);
    return instance;
  }

  public async updateConfig(instanceId: string, config: ServerConfig): Promise<StoredServerInstance> {
    const instances = await this.loadAll();
    const instance = instances.find((item) => item.id === instanceId);
    if (!instance) {
      throw new Error("Instancia nao encontrada.");
    }

    instance.config = normalizeConfig(config, instance.config);
    instance.name = instance.config.hostname;
    await this.saveAll(instances);
    return instance;
  }

  public async delete(instanceId: string): Promise<StoredServerInstance> {
    const instances = await this.loadAll();
    const instance = instances.find((item) => item.id === instanceId);
    if (!instance) {
      throw new Error("Instancia nao encontrada.");
    }

    await this.saveAll(instances.filter((item) => item.id !== instanceId));
    await fs.rm(getInstancePath(instanceId), { recursive: true, force: true });
    return instance;
  }

  private async ensureDirectories(instances: StoredServerInstance[]): Promise<void> {
    await fs.mkdir(appPaths.instances, { recursive: true });

    await Promise.all(
      instances.flatMap((instance) => [
        fs.mkdir(getInstancePath(instance.id), { recursive: true }),
        fs.mkdir(getInstancePath(instance.id, "logs"), { recursive: true }),
        fs.mkdir(getInstancePath(instance.id, "plugins"), { recursive: true }),
        fs.mkdir(path.dirname(getInstancePath(instance.id, "server.cfg")), { recursive: true })
      ])
    );
  }
}
