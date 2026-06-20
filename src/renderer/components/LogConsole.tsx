import type React from "react";
import { useEffect, useRef } from "react";
import type { LogEvent } from "../../shared/ipc";

interface LogConsoleProps {
  logs: LogEvent[];
  paused: boolean;
  onPausedChange: (paused: boolean) => void;
}

export function LogConsole({ logs, paused, onPausedChange }: LogConsoleProps): React.JSX.Element {
  const bottomRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    if (paused) {
      return;
    }

    bottomRef.current?.scrollIntoView({ block: "end" });
  }, [logs, paused]);

  return (
    <section className="panel logs-panel">
      <div className="panel-header">
        <div>
          <h2>Logs</h2>
          <p>Saída em tempo real do SteamCMD e do servidor.</p>
        </div>
        <button className="secondary-button" type="button" onClick={() => onPausedChange(!paused)}>
          {paused ? "Retomar logs" : "Pausar logs"}
        </button>
      </div>
      <div className="console" role="log" aria-live="polite">
        {logs.length === 0 ? (
          <div className="console-empty">Aguardando eventos...</div>
        ) : (
          logs.map((log, index) => (
            <div className={`log-line log-${log.level}`} key={`${log.timestamp}-${index}`}>
              <span>{new Date(log.timestamp).toLocaleTimeString()}</span>
              <strong>{log.source}</strong>
              <code>{log.line}</code>
            </div>
          ))
        )}
        <div ref={bottomRef} />
      </div>
    </section>
  );
}
