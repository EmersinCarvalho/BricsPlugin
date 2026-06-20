import fs from "node:fs/promises";
import type { ServerConfig } from "../../shared/ipc";

function cfgQuote(value: string): string {
  return value.replaceAll("\\", "\\\\").replaceAll("\"", "\\\"");
}

export async function writeServerCfg(configFile: string, config: ServerConfig): Promise<void> {
  const lines = [
    `hostname "${cfgQuote(config.hostname)}"`,
    `sv_password "${cfgQuote(config.password)}"`,
    `mp_maxplayers ${config.maxPlayers}`,
    "sv_cheats 0",
    "sv_lan 0"
  ];

  await fs.writeFile(configFile, `${lines.join("\n")}\n`, "utf8");
}
