import type { BrowserWindow } from "electron";
import fs from "node:fs";
import path from "node:path";
import { ipcChannels, type LogEvent } from "../../shared/ipc";
import { appPaths } from "./appPaths";

export class AppLogger {
  private window: BrowserWindow | null = null;

  public setWindow(window: BrowserWindow): void {
    this.window = window;
  }

  public info(source: LogEvent["source"], line: string): void {
    this.log({ source, level: "info", line, timestamp: new Date().toISOString() });
  }

  public error(source: LogEvent["source"], line: string): void {
    this.log({ source, level: "error", line, timestamp: new Date().toISOString() });
  }

  public log(event: LogEvent): void {
    this.writeFileLog(event);
    this.window?.webContents.send(ipcChannels.log, event);
  }

  private writeFileLog(event: LogEvent): void {
    try {
      fs.mkdirSync(appPaths.root, { recursive: true });
      fs.appendFileSync(
        path.join(appPaths.root, "app.log"),
        `[${event.timestamp}] [${event.level}] [${event.source}${event.instanceId ? `:${event.instanceId}` : ""}] ${event.line}\n`,
        "utf8"
      );
    } catch {
      // File logging must never break app flow.
    }
  }
}
