import type React from "react";
import type { ServerStatus } from "../../shared/ipc";

interface StatusBadgeProps {
  status: ServerStatus;
}

const labels: Record<ServerStatus, string> = {
  offline: "Offline",
  starting: "Iniciando",
  online: "Online",
  stopping: "Parando"
};

export function StatusBadge({ status }: StatusBadgeProps): React.JSX.Element {
  return <span className={`status status-${status}`}>{labels[status]}</span>;
}
