import fs from "node:fs/promises";
import path from "node:path";
import { appPaths } from "../utils/appPaths";
import type { UpdateHistoryEntry } from "../../shared/ipc";

const maxHistoryEntries = 200;

function normalizeEntry(value: Partial<UpdateHistoryEntry>, index: number): UpdateHistoryEntry {
  return {
    id: value.id ?? `history-${index}`,
    startedAt: value.startedAt ?? new Date().toISOString(),
    finishedAt: value.finishedAt ?? value.startedAt ?? new Date().toISOString(),
    trigger: value.trigger === "automatic" ? "automatic" : "manual",
    status:
      value.status === "updated" || value.status === "already-current" || value.status === "failed"
        ? value.status
        : "failed",
    message: value.message ?? ""
  };
}

export class UpdateHistoryStore {
  public async load(): Promise<UpdateHistoryEntry[]> {
    try {
      const content = await fs.readFile(appPaths.updateHistoryStore, "utf8");
      const parsed = JSON.parse(content) as Partial<UpdateHistoryEntry>[];
      return parsed.map((entry, index) => normalizeEntry(entry, index));
    } catch {
      return [];
    }
  }

  public async add(entry: Omit<UpdateHistoryEntry, "id">): Promise<void> {
    const current = await this.load();
    const next: UpdateHistoryEntry = {
      ...entry,
      id: `${Date.now()}-${Math.random().toString(16).slice(2)}`
    };

    await fs.mkdir(path.dirname(appPaths.updateHistoryStore), { recursive: true });
    await fs.writeFile(appPaths.updateHistoryStore, JSON.stringify([next, ...current].slice(0, maxHistoryEntries), null, 2), "utf8");
  }
}
