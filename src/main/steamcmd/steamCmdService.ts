import fs from "node:fs/promises";
import { createWriteStream } from "node:fs";
import https from "node:https";
import path from "node:path";
import { appPaths } from "../utils/appPaths";
import { runCommand } from "../utils/processUtils";
import type { AppLogger } from "../utils/logger";

const steamCmdUrl = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip";

export class SteamCmdService {
  public constructor(private readonly logger: AppLogger) {}

  public async isInstalled(): Promise<boolean> {
    try {
      await fs.access(appPaths.steamcmdExe);
      return true;
    } catch {
      return false;
    }
  }

  public async ensureInstalled(): Promise<void> {
    if (await this.isInstalled()) {
      this.logger.info("steamcmd", "SteamCMD já instalado.");
      return;
    }

    this.logger.info("steamcmd", "Baixando SteamCMD...");
    await fs.mkdir(appPaths.steamcmd, { recursive: true });
    await this.downloadFile(steamCmdUrl, appPaths.steamcmdZip);
    this.logger.info("steamcmd", "Extraindo SteamCMD...");

    const result = await runCommand(
      "powershell.exe",
      [
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-Command",
        `Expand-Archive -LiteralPath '${appPaths.steamcmdZip}' -DestinationPath '${appPaths.steamcmd}' -Force`
      ],
      (line) => this.logger.info("steamcmd", line),
      (line) => this.logger.error("steamcmd", line)
    );

    if (result.exitCode !== 0) {
      throw new Error(`Falha ao extrair SteamCMD: ${result.stderr || result.stdout}`);
    }

    await fs.rm(appPaths.steamcmdZip, { force: true });
    if (!(await this.isInstalled())) {
      throw new Error("steamcmd.exe não foi encontrado após a extração.");
    }
    this.logger.info("steamcmd", "SteamCMD instalado com sucesso.");
  }

  private downloadFile(url: string, destination: string): Promise<void> {
    return new Promise((resolve, reject) => {
      const request = https.get(url, (response) => {
        if (response.statusCode && response.statusCode >= 300 && response.statusCode < 400 && response.headers.location) {
          this.downloadFile(response.headers.location, destination).then(resolve).catch(reject);
          return;
        }

        if (response.statusCode !== 200) {
          reject(new Error(`Download falhou com HTTP ${response.statusCode ?? "desconhecido"}.`));
          return;
        }

        fs.mkdir(path.dirname(destination), { recursive: true })
          .then(() => {
            const file = createWriteStream(destination);
            response.pipe(file);
            file.on("finish", () => file.close(() => resolve()));
            file.on("error", reject);
          })
          .catch(reject);
      });

      request.on("error", reject);
      request.setTimeout(60000, () => {
        request.destroy(new Error("Timeout ao baixar SteamCMD."));
      });
    });
  }
}
