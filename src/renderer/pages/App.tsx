import type React from "react";
import { useEffect, useMemo, useState } from "react";
import {
  Activity,
  BarChart3,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  ChevronUp,
  Clipboard,
  Cpu,
  Gauge,
  HardDrive,
  History,
  LayoutDashboard,
  ListPlus,
  MemoryStick,
  Network,
  Play,
  RotateCcw,
  ScrollText,
  Server,
  Settings,
  ShieldCheck,
  Square,
  Trash2,
  Users,
  XCircle,
  Wrench
} from "lucide-react";
import { LogConsole } from "../components/LogConsole";
import { StatusBadge } from "../components/StatusBadge";
import { useAppState } from "../hooks/useAppState";
import appIcon from "../components/icon.png";
import type {
  AppSettings,
  AppState,
  FirewallPortRule,
  GameMode,
  LogEvent,
  NetworkDiagnostic,
  OperationResult,
  ServerConfig,
  ServerInstance,
  UpdateHistoryEntry
} from "../../shared/ipc";

type ActiveView = "dashboard" | "servers" | "ports" | "logs" | "updates" | "settings" | "resources";

type ModalState =
  | { type: "confirm"; title: string; message: string; action: () => Promise<OperationResult> }
  | { type: "logs"; instance: ServerInstance }
  | { type: "config"; instance: ServerInstance }
  | null;

interface SummaryData {
  online: number;
  offline: number;
  players: number;
  memoryText: string;
  diskText: string;
}

interface ServerActions {
  onStart: () => Promise<OperationResult>;
  onStop: () => void;
  onRestart: () => Promise<OperationResult>;
  onConfigure: () => void;
  onLogs: () => void;
  onDelete: () => void;
  onCopyConnect: () => Promise<OperationResult>;
  onOpenFirewallPort: () => void;
}

const gameModeLabels: Record<GameMode, string> = {
  casual: "Casual",
  competitive: "Competitivo",
  wingman: "Wingman",
  deathmatch: "Deathmatch"
};

const viewMeta: Record<ActiveView, { eyebrow: string; title: string; description: string }> = {
  dashboard: {
    eyebrow: "Professional CS2 Hosting Manager",
    title: "Dashboard de servidores",
    description: "Monitore instancias, recursos e operacoes de todos os servidores em uma unica visao."
  },
  servers: {
    eyebrow: "Server Fleet",
    title: "Servidores",
    description: "Controle processos, status, mapas, slots e recursos de cada instancia."
  },
  ports: {
    eyebrow: "Windows Firewall",
    title: "Portas",
    description: "Veja as portas liberadas pelo painel e remova regras quando nao forem mais necessarias."
  },
  logs: {
    eyebrow: "Observabilidade",
    title: "Logs",
    description: "Acompanhe eventos do SteamCMD, do aplicativo e das instancias em tempo real."
  },
  updates: {
    eyebrow: "Base CS2",
    title: "Atualizacoes",
    description: "Veja quantas verificacoes e atualizacoes da base CS2 ja foram executadas."
  },
  settings: {
    eyebrow: "Configuracoes",
    title: "Configuracoes do ambiente",
    description: "Confira caminhos de instalacao, base compartilhada e pastas das instancias."
  },
  resources: {
    eyebrow: "Recursos do Sistema",
    title: "Recursos do sistema",
    description: "Monitore CPU, memoria, disco e consumo agregado dos servidores."
  }
};

export function App(): React.JSX.Element {
  const appState = useAppState();
  const [toast, setToast] = useState<OperationResult | null>(null);
  const [modal, setModal] = useState<ModalState>(null);
  const [collapsed, setCollapsed] = useState(false);
  const [activeView, setActiveView] = useState<ActiveView>("dashboard");

  useEffect(() => {
    if (!toast) {
      return;
    }

    const timer = window.setTimeout(() => setToast(null), 4200);
    return () => window.clearTimeout(timer);
  }, [toast]);

  async function run(action: () => Promise<OperationResult>): Promise<void> {
    const result = await action();
    setToast(result);
    setModal(null);
  }

  const state = appState.state;
  const currentView = viewMeta[activeView];
  const canCreateServer = state ? state.instances.length < state.capacity.effectiveMaxServers : false;
  const summary = useMemo<SummaryData>(() => {
    const instances = state?.instances ?? [];
    const online = instances.filter((instance) => instance.status === "online").length;
    const offline = instances.filter((instance) => instance.status === "offline").length;
    const players = instances.reduce((total, instance) => total + instance.playersConnected, 0);
    const memoryText = state ? `${Math.round(state.system.memoryUsedMb / 1024)} / ${Math.round(state.system.memoryTotalMb / 1024)} GB` : "-";
    const diskText = state?.system.diskTotalGb ? `${state.system.diskFreeGb} GB livres` : "-";
    return { online, offline, players, memoryText, diskText };
  }, [state]);

  function getServerActions(instance: ServerInstance): ServerActions {
    return {
      onStart: () => appState.startServer(instance.id),
      onStop: () =>
        setModal({
          type: "confirm",
          title: "Parar servidor",
          message: `Parar "${instance.name}" agora? Jogadores conectados serao desconectados.`,
          action: () => appState.stopServer(instance.id)
        }),
      onRestart: () => appState.restartServer(instance.id),
      onConfigure: () => setModal({ type: "config", instance }),
      onLogs: () => setModal({ type: "logs", instance }),
      onCopyConnect: () => appState.copyConnectCommand(instance.connect.consoleCommand),
      onOpenFirewallPort: () =>
        setModal({
          type: "confirm",
          title: "Liberar porta no Firewall",
          message: `Liberar entrada UDP/TCP para a porta ${instance.config.port} no Firewall do Windows?\n\nO Windows deve solicitar permissao de administrador. Isso libera a porta no Firewall do Windows, mas nao configura automaticamente o roteador. Para jogadores externos conectarem com baixa latencia, use IPv4 publico com Port Forwarding manual ou UPnP quando disponivel.`,
          action: () => appState.openFirewallPort(instance.id)
        }),
      onDelete: () =>
        setModal({
          type: "confirm",
          title: "Excluir instancia",
          message: `Excluir "${instance.name}"? A pasta da instancia sera removida permanentemente.`,
          action: () => appState.deleteInstance(instance.id)
        })
    };
  }

  return (
    <main className={`app-shell ${collapsed ? "sidebar-collapsed" : ""}`}>
      <aside className="sidebar">
        <div className="brand">
          <img className="brand-mark" src={appIcon} alt="" />
          <div className="brand-copy">
            <h1>ServerMaster</h1>
            <p>CS2 Control Panel</p>
          </div>
        </div>

        <nav className="sidebar-nav">
          <NavItem icon={<LayoutDashboard size={18} />} label="Dashboard" view="dashboard" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<Server size={18} />} label="Servidores" view="servers" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<ShieldCheck size={18} />} label="Portas" view="ports" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<ScrollText size={18} />} label="Logs" view="logs" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<History size={18} />} label="Atualizacoes" view="updates" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<Settings size={18} />} label="Configuracoes" view="settings" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
          <NavItem icon={<Gauge size={18} />} label="Recursos do Sistema" view="resources" activeView={activeView} collapsed={collapsed} onClick={setActiveView} />
        </nav>

        <button className="collapse-button" title={collapsed ? "Expandir sidebar" : "Recolher sidebar"} onClick={() => setCollapsed((value) => !value)}>
          {collapsed ? <ChevronRight size={18} /> : <ChevronLeft size={18} />}
        </button>
      </aside>

      <section className="content">
        <header className="hero-bar">
          <div>
            <span className="eyebrow">{currentView.eyebrow}</span>
            <h2>{currentView.title}</h2>
            <p>{currentView.description}</p>
          </div>
          <div className="topbar-actions">
            <button className="secondary-button" disabled={appState.busy} onClick={() => void appState.refresh()}>
              <RotateCcw size={17} />
              Atualizar
            </button>
            <button disabled={appState.busy} onClick={() => void run(appState.installServer)}>
              {appState.busy ? <span className="spinner" /> : <HardDrive size={17} />}
              Atualizar base CS2
            </button>
            <button
              disabled={appState.busy || !canCreateServer}
              title={state && !canCreateServer ? `Limite de servidores atingido (${state.capacity.effectiveMaxServers})` : "Nova instancia"}
              onClick={() => {
                void run(appState.createInstance).then(() => setActiveView("servers"));
              }}
            >
              <ListPlus size={17} />
              Nova instancia
            </button>
          </div>
        </header>

        {state ? (
          <ViewContent
            view={activeView}
            state={state}
            summary={summary}
            logs={appState.logs}
            logsPaused={appState.logsPaused}
            setLogsPaused={appState.setLogsPaused}
            disabled={appState.busy}
            onRun={run}
            onSaveSettings={appState.saveSettings}
            onCloseFirewallPort={(port) =>
              setModal({
                type: "confirm",
                title: "Remover regras de Firewall",
                message: `Remover as regras CS2 Server UDP/TCP ${port} do Firewall do Windows?\n\nIsso desfaz apenas as regras criadas pelo ServerMaster para esta porta. O Windows deve solicitar permissao de administrador.`,
                action: () => appState.closeFirewallPort(port)
              })
            }
            getServerActions={getServerActions}
          />
        ) : (
          <SkeletonDashboard />
        )}
      </section>

      {toast ? <Toast result={toast} /> : null}
      {modal ? (
        <Modal
          modal={modal}
          disabled={appState.busy}
          onClose={() => setModal(null)}
          onRun={run}
          onSaveConfig={(instanceId, config) => appState.saveConfig(instanceId, config)}
        />
      ) : null}
    </main>
  );
}

interface NavItemProps {
  icon: React.ReactNode;
  label: string;
  view: ActiveView;
  activeView: ActiveView;
  collapsed: boolean;
  onClick: (view: ActiveView) => void;
}

function NavItem({ icon, label, view, activeView, collapsed, onClick }: NavItemProps): React.JSX.Element {
  return (
    <button className={`nav-item ${activeView === view ? "active" : ""}`} title={collapsed ? label : undefined} onClick={() => onClick(view)}>
      {icon}
      <span>{label}</span>
    </button>
  );
}

interface ViewContentProps {
  view: ActiveView;
  state: AppState;
  summary: SummaryData;
  logs: LogEvent[];
  logsPaused: boolean;
  setLogsPaused: (paused: boolean) => void;
  disabled: boolean;
  onRun: (action: () => Promise<OperationResult>) => Promise<void>;
  onSaveSettings: (settings: AppSettings) => Promise<OperationResult>;
  onCloseFirewallPort: (port: number) => void;
  getServerActions: (instance: ServerInstance) => ServerActions;
}

function ViewContent({
  view,
  state,
  summary,
  logs,
  logsPaused,
  setLogsPaused,
  disabled,
  onRun,
  onSaveSettings,
  onCloseFirewallPort,
  getServerActions
}: ViewContentProps): React.JSX.Element {
  if (view === "logs") {
    return <LogConsole logs={logs} paused={logsPaused} onPausedChange={setLogsPaused} />;
  }

  if (view === "updates") {
    return <UpdateHistoryView history={state.updateHistory} />;
  }

  if (view === "ports") {
    return (
      <>
        <NetworkDiagnosticCard diagnostic={state.networkDiagnostic} />
        <FirewallPortsView ports={state.firewallPorts} onCloseFirewallPort={onCloseFirewallPort} disabled={disabled} />
      </>
    );
  }

  if (view === "settings") {
    return (
      <>
        <SteamApiKeySettings settings={state.settings} disabled={disabled} onSave={(settings) => onRun(() => onSaveSettings(settings))} />
        <SystemCapacitySettings
          state={state}
          disabled={disabled}
          onSave={(settings) => onRun(() => onSaveSettings(settings))}
        />
        <section className="settings-grid">
          <PathCard label="Raiz" value={state.paths.root} />
          <PathCard label="SteamCMD" value={state.paths.steamcmd} />
          <PathCard label="Base CS2 compartilhada" value={state.paths.cs2Base} />
          <PathCard label="Instancias" value={state.paths.instances} />
        </section>
      </>
    );
  }

  if (view === "resources") {
    return (
      <>
        <SummaryCards state={state} summary={summary} />
        <section className="settings-grid">
          <ResourceCard label="CPU dos servidores" value={`${state.system.cpuPercent.toFixed(1)}%`} />
          <ResourceCard label="Memoria usada" value={summary.memoryText} />
          <ResourceCard label="Disco livre" value={summary.diskText} />
          <ResourceCard label="Jogadores conectados" value={String(summary.players)} />
        </section>
      </>
    );
  }

  return (
    <>
      {view === "dashboard" ? <SummaryCards state={state} summary={summary} /> : null}
      <ServerSection state={state} disabled={disabled} onRun={onRun} getServerActions={getServerActions} />
      {view === "dashboard" ? <LogConsole logs={logs} paused={logsPaused} onPausedChange={setLogsPaused} /> : null}
    </>
  );
}

function SummaryCards({ state, summary }: { state: AppState; summary: SummaryData }): React.JSX.Element {
  const diskValue = summary.diskText.replace("livres", "Livres");

  return (
    <section className="summary-grid" aria-label="Resumo do dashboard">
      <SummaryCard icon={<Activity />} label="Servidores Online" value={String(summary.online)} tone="online" />
      <SummaryCard icon={<Server />} label="Servidores Offline" value={String(summary.offline)} tone="offline" />
      <SummaryCard icon={<Users />} label="Jogadores" value={String(summary.players)} tone="blue" />
      <SummaryCard icon={<Cpu />} label="CPU" value={`${state.system.cpuPercent.toFixed(1)}%`} tone="orange" />
      <SummaryCard icon={<MemoryStick />} label="Memoria" value={summary.memoryText} tone="purple" />
      <SummaryCard icon={<HardDrive />} label="Disco" value={diskValue} tone="cyan" title={`Disco do sistema\n${state.paths.cs2Base}`} />
    </section>
  );
}

function ServerSection({
  state,
  disabled,
  onRun,
  getServerActions
}: {
  state: AppState;
  disabled: boolean;
  onRun: (action: () => Promise<OperationResult>) => Promise<void>;
  getServerActions: (instance: ServerInstance) => ServerActions;
}): React.JSX.Element {
  const [expandedServers, setExpandedServers] = useState<Set<string>>(() => new Set());

  function toggleServerDetails(instanceId: string): void {
    setExpandedServers((current) => {
      const next = new Set(current);
      if (next.has(instanceId)) {
        next.delete(instanceId);
      } else {
        next.add(instanceId);
      }
      return next;
    });
  }

  return (
    <>
      <section className="section-heading">
        <div>
          <h3>Servidores</h3>
          <p>{state.instances.length} instancia(s) configurada(s)</p>
        </div>
        <span className="base-path">Base: {state.paths.cs2Base}</span>
      </section>

      <section className="server-grid">
        {state.instances.map((instance) => (
          <ServerCard
            key={instance.id}
            instance={instance}
            networkDiagnostic={state.networkDiagnostic}
            disabled={disabled}
            expanded={expandedServers.has(instance.id)}
            onRun={onRun}
            onToggleExpanded={() => toggleServerDetails(instance.id)}
            {...getServerActions(instance)}
          />
        ))}
      </section>
    </>
  );
}

function PathCard({ label, value }: { label: string; value: string }): React.JSX.Element {
  return (
    <article className="manager-panel compact">
      <span>{label}</span>
      <strong>{value}</strong>
    </article>
  );
}

function ResourceCard({ label, value }: { label: string; value: string }): React.JSX.Element {
  return (
    <article className="manager-panel compact">
      <span>{label}</span>
      <strong>{value}</strong>
    </article>
  );
}

function NetworkDiagnosticCard({ diagnostic }: { diagnostic: NetworkDiagnostic }): React.JSX.Element {
  return (
    <section className={`manager-panel network-diagnostic network-${diagnostic.natStatus}`}>
      <div>
        <span className={`network-badge network-badge-${diagnostic.natStatus}`}>{networkStatusLabel(diagnostic.natStatus)}</span>
        <h3>Diagnostico de Rede</h3>
        <p>{diagnostic.message}</p>
        {diagnostic.recommendations.length > 0 ? (
          <div className="network-recommendations">
            {diagnostic.recommendations.map((recommendation) => (
              <span key={recommendation}>{recommendation}</span>
            ))}
          </div>
        ) : null}
      </div>

      <div className="network-diagnostic-grid">
        <DiagnosticItem label="IP Publico" value={diagnostic.publicIp ?? "Indisponivel"} />
        <DiagnosticItem label="IP WAN" value={diagnostic.wanIp ?? "Nao detectado"} />
        <DiagnosticItem label="IP Local" value={diagnostic.localIp} />
        <DiagnosticItem label="Status NAT" value={networkStatusLabel(diagnostic.natStatus)} />
        <DiagnosticItem label="Port Forwarding" value={portForwardingLabel(diagnostic.portForwardingStatus)} />
        <DiagnosticItem label="Firewall" value={firewallDiagnosticLabel(diagnostic.firewallStatus)} />
        <DiagnosticItem label="Servidor CS2" value={diagnostic.serverStatus === "online" ? "Online" : "Offline"} />
        <DiagnosticItem label="Verificado" value={new Date(diagnostic.checkedAt).toLocaleTimeString()} />
      </div>
    </section>
  );
}

function DiagnosticItem({ label, value }: { label: string; value: string }): React.JSX.Element {
  return (
    <div className="diagnostic-item">
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}

function networkStatusLabel(status: NetworkDiagnostic["natStatus"]): string {
  if (status === "direct") {
    return "Conexao Direta";
  }

  if (status === "cgnat") {
    return "CGNAT Detectado";
  }

  return "Diagnostico Incompleto";
}

function portForwardingLabel(status: NetworkDiagnostic["portForwardingStatus"]): string {
  if (status === "available") {
    return "Disponivel";
  }

  if (status === "unlikely") {
    return "Provavelmente indisponivel";
  }

  return "Desconhecido";
}

function firewallDiagnosticLabel(status: NetworkDiagnostic["firewallStatus"]): string {
  if (status === "open") {
    return "Liberado";
  }

  if (status === "partial") {
    return "Parcial";
  }

  return "Nao liberado";
}

function FirewallPortsView({
  ports,
  onCloseFirewallPort,
  disabled
}: {
  ports: FirewallPortRule[];
  onCloseFirewallPort: (port: number) => void;
  disabled: boolean;
}): React.JSX.Element {
  return (
    <section className="history-panel">
      <div className="section-heading">
        <div>
          <h3>Portas liberadas</h3>
          <p>{ports.length} porta(s) encontrada(s) com regras criadas pelo ServerMaster</p>
        </div>
      </div>

      <div className="firewall-warning">
        Isso mostra apenas regras nomeadas como CS2 Server UDP/TCP. Remover uma porta desfaz a liberacao no Firewall do Windows,
        mas nao altera Port Forwarding ou UPnP no roteador.
      </div>

      {ports.length === 0 ? (
        <div className="history-empty">Nenhuma porta liberada pelo ServerMaster foi encontrada.</div>
      ) : (
        <div className="ports-table">
          <div className="ports-row ports-head">
            <span>Porta</span>
            <span>UDP</span>
            <span>TCP</span>
            <span>Regras</span>
            <span>Acoes</span>
          </div>
          {ports.map((port) => (
            <div className="ports-row" key={port.port}>
              <strong>{port.port}</strong>
              <StatusPill active={port.udp} label={port.udp ? "Liberada" : "Ausente"} />
              <StatusPill active={port.tcp} label={port.tcp ? "Liberada" : "Ausente"} />
              <span>{port.ruleNames.join(", ")}</span>
              <button className="danger-button" disabled={disabled} onClick={() => onCloseFirewallPort(port.port)}>
                <XCircle size={17} />
                Desfazer
              </button>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}

function StatusPill({ active, label }: { active: boolean; label: string }): React.JSX.Element {
  return <span className={`port-status ${active ? "port-status-active" : "port-status-missing"}`}>{label}</span>;
}

function SteamApiKeySettings({
  settings,
  disabled,
  onSave
}: {
  settings: AppSettings;
  disabled: boolean;
  onSave: (settings: AppSettings) => Promise<void>;
}): React.JSX.Element {
  const [steamWebApiKey, setSteamWebApiKey] = useState(settings.steamWebApiKey);

  useEffect(() => {
    setSteamWebApiKey(settings.steamWebApiKey);
  }, [settings.steamWebApiKey]);

  return (
    <form
      className="manager-panel settings-form-panel"
      onSubmit={(event) => {
        event.preventDefault();
        void onSave({ ...settings, steamWebApiKey });
      }}
    >
      <div>
        <h3>Steam Web API Key</h3>
        <p>Use sua propria chave para futuras integracoes com a Steam Web API, consulta de perfis, bans e dados publicos.</p>
      </div>
      <label className="settings-field">
        Chave da Steam Web API
        <input
          type="password"
          value={steamWebApiKey}
          onChange={(event) => setSteamWebApiKey(event.target.value)}
          disabled={disabled}
          placeholder="Cole sua chave aqui"
          autoComplete="off"
        />
      </label>
      <button type="submit" disabled={disabled}>
        <Settings size={17} />
        Salvar chave
      </button>
    </form>
  );
}

function SystemCapacitySettings({
  state,
  disabled,
  onSave
}: {
  state: AppState;
  disabled: boolean;
  onSave: (settings: AppSettings) => Promise<void>;
}): React.JSX.Element {
  const [maxServers, setMaxServers] = useState(String(state.capacity.effectiveMaxServers));

  useEffect(() => {
    setMaxServers(String(state.capacity.effectiveMaxServers));
  }, [state.capacity.effectiveMaxServers]);

  const statusLabel = capacityStatusLabel(state.capacity.status);
  const statusClass = `capacity-${state.capacity.status}`;
  const memoryGb = Math.round(state.system.memoryTotalMb / 1024);

  return (
    <form
      className={`manager-panel capacity-panel ${statusClass}`}
      onSubmit={(event) => {
        event.preventDefault();
        const parsedMaxServers = Number.parseInt(maxServers, 10);
        void onSave({
          ...state.settings,
          maxServers: Number.isInteger(parsedMaxServers) && parsedMaxServers > 0 ? parsedMaxServers : null
        });
      }}
    >
      <div>
        <h3>Capacidade do sistema</h3>
        <p>{state.capacity.message}</p>
        <div className="capacity-facts">
          <span>CPU: {state.system.cpuCores} cores</span>
          <span>Memoria: {memoryGb} GB</span>
          <span>Servidores: {state.capacity.currentServers}/{state.capacity.effectiveMaxServers}</span>
          <span>Sugerido: {state.capacity.suggestedMaxServers}</span>
        </div>
      </div>

      <div className="capacity-rating">
        <span>Avaliacao</span>
        <strong>{statusLabel}</strong>
      </div>

      <label className="settings-field">
        Limite maximo de servidores
        <input
          type="number"
          min={1}
          max={64}
          value={maxServers}
          onChange={(event) => setMaxServers(event.target.value)}
          disabled={disabled}
        />
      </label>

      <div className="capacity-actions">
        <p>Alterar o limite de servidores pode deixar seu sistema lento se o valor for maior que o recomendado para o hardware.</p>
        <button type="submit" disabled={disabled}>
          <Settings size={17} />
          Salvar limite
        </button>
      </div>
    </form>
  );
}

function capacityStatusLabel(status: AppState["capacity"]["status"]): string {
  if (status === "reasonable") {
    return "Razoavel";
  }

  if (status === "regular") {
    return "Regular";
  }

  if (status === "poor") {
    return "Ruim";
  }

  return "Acima do limite";
}

function UpdateHistoryView({ history }: { history: UpdateHistoryEntry[] }): React.JSX.Element {
  const updatedCount = history.filter((entry) => entry.status === "updated").length;
  const checkedCount = history.length;
  const failedCount = history.filter((entry) => entry.status === "failed").length;
  const lastEntry = history[0];

  return (
    <>
      <section className="summary-grid" aria-label="Resumo de atualizacoes">
        <SummaryCard icon={<History />} label="Verificacoes" value={String(checkedCount)} detail="Total registrado" tone="blue" />
        <SummaryCard icon={<HardDrive />} label="Atualizacoes aplicadas" value={String(updatedCount)} detail="Base alterada" tone="online" />
        <SummaryCard icon={<Activity />} label="Sem alteracao" value={String(history.filter((entry) => entry.status === "already-current").length)} detail="Ja estava atualizada" tone="orange" />
        <SummaryCard icon={<Server />} label="Falhas" value={String(failedCount)} detail="Requer atencao" tone="offline" />
        <SummaryCard
          icon={<RotateCcw />}
          label="Ultima verificacao"
          value={lastEntry ? new Date(lastEntry.finishedAt).toLocaleString() : "-"}
          detail={lastEntry ? statusLabel(lastEntry.status) : "Sem registros"}
          tone="blue"
        />
      </section>

      <section className="history-panel">
        <div className="section-heading">
          <div>
            <h3>Atualizacoes</h3>
            <p>{history.length} evento(s) registrado(s)</p>
          </div>
        </div>

        {history.length === 0 ? (
          <div className="history-empty">Nenhuma verificacao de atualizacao registrada ainda.</div>
        ) : (
          <div className="history-table">
            <div className="history-row history-head">
              <span>Data</span>
              <span>Tipo</span>
              <span>Status</span>
              <span>Mensagem</span>
            </div>
            {history.map((entry) => (
              <div className="history-row" key={entry.id}>
                <span>{new Date(entry.finishedAt).toLocaleString()}</span>
                <span>{entry.trigger === "automatic" ? "Automatica" : "Manual"}</span>
                <span className={`history-status history-${entry.status}`}>{statusLabel(entry.status)}</span>
                <span>{entry.message}</span>
              </div>
            ))}
          </div>
        )}
      </section>
    </>
  );
}

function statusLabel(status: UpdateHistoryEntry["status"]): string {
  if (status === "updated") {
    return "Atualizado";
  }

  if (status === "already-current") {
    return "Sem atualizacao";
  }

  return "Falhou";
}

interface SummaryCardProps {
  icon: React.ReactElement;
  label: string;
  value: string;
  detail?: string;
  title?: string;
  tone: "online" | "offline" | "blue" | "orange" | "purple" | "cyan";
}

function SummaryCard({ icon, label, value, detail, title, tone }: SummaryCardProps): React.JSX.Element {
  return (
    <article className={`summary-card summary-${tone}`} title={title}>
      <div className="summary-icon">{icon}</div>
      <div>
        <strong>{value}</strong>
        <p>{detail ?? label}</p>
      </div>
    </article>
  );
}

interface ServerCardProps extends ServerActions {
  instance: ServerInstance;
  networkDiagnostic: NetworkDiagnostic;
  disabled: boolean;
  expanded: boolean;
  onRun: (action: () => Promise<OperationResult>) => Promise<void>;
  onToggleExpanded: () => void;
}

function ServerCard({
  instance,
  networkDiagnostic,
  disabled,
  expanded,
  onRun,
  onToggleExpanded,
  onStart,
  onStop,
  onRestart,
  onConfigure,
  onLogs,
  onDelete,
  onCopyConnect,
  onOpenFirewallPort
}: ServerCardProps): React.JSX.Element {
  const [showConnectionDetails, setShowConnectionDetails] = useState(false);
  const uptime = getUptime(instance.startedAt);
  const canStart = instance.status === "offline";
  const canStop = instance.status === "online" || instance.status === "starting";
  const connectivity = instance.connect.accessibility;
  const connectionSummary = getConnectionSummary(instance, networkDiagnostic);

  return (
    <article className={`server-card ${expanded ? "expanded" : "compact"} status-ring-${instance.status}`}>
      <div className="server-card-header">
        <div>
          <h3>{instance.name}</h3>
          <p>{instance.connect.preferredAddress}</p>
        </div>
        <StatusBadge status={instance.status} />
      </div>

      <div className="server-quick-stats" aria-label={`Resumo de ${instance.name}`}>
        <Metric icon={<MapIcon />} label="Mapa" value={instance.config.map} />
        <Metric icon={<Users size={16} />} label="Jogadores" value={`${instance.playersConnected}/${instance.config.maxPlayers}`} />
        <Metric icon={<Activity size={16} />} label="Uptime" value={uptime} />
      </div>

      <div className="card-actions primary-actions" aria-label={`Acoes principais de ${instance.name}`}>
        <IconButton title="Iniciar" disabled={disabled || !canStart} onClick={() => void onRun(onStart)}>
          <Play size={18} />
        </IconButton>
        <IconButton title="Parar" disabled={disabled || !canStop} onClick={onStop} danger>
          <Square size={18} />
        </IconButton>
        <IconButton title="Reiniciar" disabled={disabled} onClick={() => void onRun(onRestart)} blue>
          <RotateCcw size={18} />
        </IconButton>
        <button className="secondary-button expand-button" type="button" onClick={onToggleExpanded}>
          {expanded ? <ChevronUp size={17} /> : <ChevronDown size={17} />}
          {expanded ? "Ver menos" : "Ver mais"}
        </button>
      </div>

      {expanded ? (
        <div className="server-expanded-content">
          <div className={`connection-summary connection-summary-${connectionSummary.tone}`}>
            <div>
              <span className="connection-state">
                <span className="connection-state-dot" />
                {connectionSummary.title}
              </span>
              <p>{connectionSummary.message}</p>
              {connectionSummary.action ? <p>{connectionSummary.action}</p> : null}
            </div>
            <button className="secondary-button details-button" type="button" onClick={() => setShowConnectionDetails((value) => !value)}>
              <Network size={15} />
              {showConnectionDetails ? "Ocultar detalhes" : "Detalhes"}
            </button>
          </div>

          {showConnectionDetails ? (
            <div className="connection-panel connection-panel-technical">
              <TechnicalItem label="Porta configurada" value={String(instance.config.port)} />
              <TechnicalItem label="Status da porta" value={connectivity.serverListening ? "Porta local ativa" : "Porta local sem confirmacao"} />
              <TechnicalItem label="Firewall" value={firewallDiagnosticLabel(networkDiagnostic.firewallStatus)} />
              <TechnicalItem label="IP local" value={instance.connect.localAddress} />
              <TechnicalItem label="IP publico" value={instance.connect.publicAddress ?? networkDiagnostic.publicIp ?? "Indisponivel"} />
              <TechnicalItem label="IP WAN" value={networkDiagnostic.wanIp ?? "Nao detectado"} />
              <TechnicalItem label="Diagnostico CGNAT" value={networkStatusLabel(networkDiagnostic.natStatus)} />
              <TechnicalItem label="Resultado dos testes" value={connectivity.externalValidated ? "Conexao externa confirmada" : "Conexao externa pendente"} />
            </div>
          ) : null}

          <div className="server-stats">
            <Metric icon={<MapIcon />} label="Mapa" value={instance.config.map} />
            <Metric icon={<Settings size={16} />} label="Modo" value={gameModeLabels[instance.config.gameMode]} />
            <Metric icon={<Gauge size={16} />} label="Tickrate" value={String(instance.config.tickrate)} />
            <Metric icon={<Users size={16} />} label="Jogadores" value={`${instance.playersConnected}/${instance.config.maxPlayers}`} />
            <Metric icon={<Activity size={16} />} label="Uptime" value={uptime} />
            <Metric icon={<Cpu size={16} />} label="CPU" value={`${instance.metrics.cpuPercent.toFixed(1)}%`} />
            <Metric icon={<MemoryStick size={16} />} label="RAM" value={`${instance.metrics.memoryMb.toFixed(1)} MB`} />
          </div>

          <div className="card-actions secondary-actions" aria-label={`Acoes avancadas de ${instance.name}`}>
            <IconButton title="Configurar" disabled={disabled} onClick={onConfigure}>
              <Wrench size={18} />
            </IconButton>
            <IconButton title="Ver logs" disabled={disabled} onClick={onLogs}>
              <ScrollText size={18} />
            </IconButton>
            <IconButton title="Copiar Connect" disabled={disabled} onClick={() => void onRun(onCopyConnect)} blue>
              <Clipboard size={18} />
            </IconButton>
            <IconButton title="Liberar Porta no Firewall" disabled={disabled} onClick={onOpenFirewallPort} blue>
              <ShieldCheck size={18} />
            </IconButton>
            <IconButton title="Estatisticas" disabled={disabled}>
              <BarChart3 size={18} />
            </IconButton>
            <IconButton title="Excluir instancia" disabled={disabled} onClick={onDelete} danger>
              <Trash2 size={18} />
            </IconButton>
          </div>
        </div>
      ) : null}
    </article>
  );
}

interface ConnectionSummary {
  title: "Online" | "Atencao" | "Problema de Conexao" | "Offline";
  tone: "online" | "attention" | "problem" | "offline";
  message: string;
  action?: string;
}

function getConnectionSummary(instance: ServerInstance, diagnostic: NetworkDiagnostic): ConnectionSummary {
  if (instance.status === "offline" || instance.status === "stopping") {
    return {
      title: "Offline",
      tone: "offline",
      message: "Servidor nao esta em execucao."
    };
  }

  if (diagnostic.natStatus === "cgnat") {
    return {
      title: "Problema de Conexao",
      tone: "problem",
      message: "CGNAT detectado. Jogadores externos nao conseguirao conectar diretamente.",
      action: "Solicite um IPv4 publico a sua operadora."
    };
  }

  if (!instance.connect.accessibility.serverListening || instance.connect.accessibility.status === "closed") {
    return {
      title: "Problema de Conexao",
      tone: "problem",
      message: "O servidor esta online, mas jogadores externos podem nao conseguir conectar."
    };
  }

  if (instance.connect.accessibility.status === "accessible" && instance.connect.accessibility.externalValidated) {
    return {
      title: "Online",
      tone: "online",
      message: "Servidor ativo e pronto para receber jogadores."
    };
  }

  return {
    title: "Atencao",
    tone: "attention",
    message: "Servidor ativo. A conexao externa ainda nao foi verificada."
  };
}

function TechnicalItem({ label, value }: { label: string; value: string }): React.JSX.Element {
  return (
    <div className="connection-address">
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}

function MapIcon(): React.JSX.Element {
  return <span className="map-icon">de</span>;
}

function Metric({ icon, label, value }: { icon: React.ReactNode; label: string; value: string }): React.JSX.Element {
  return (
    <div>
      {icon}
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}

function IconButton({
  title,
  disabled,
  danger,
  blue,
  onClick,
  children
}: {
  title: string;
  disabled?: boolean;
  danger?: boolean;
  blue?: boolean;
  onClick?: () => void;
  children: React.ReactNode;
}): React.JSX.Element {
  return (
    <button className={`icon-button ${danger ? "danger" : ""} ${blue ? "blue" : ""}`} title={title} disabled={disabled} onClick={onClick}>
      {children}
    </button>
  );
}

function Modal({
  modal,
  disabled,
  onClose,
  onRun,
  onSaveConfig
}: {
  modal: NonNullable<ModalState>;
  disabled: boolean;
  onClose: () => void;
  onRun: (action: () => Promise<OperationResult>) => Promise<void>;
  onSaveConfig: (instanceId: string, config: ServerConfig) => Promise<OperationResult>;
}): React.JSX.Element {
  if (modal.type === "logs") {
    return (
      <ModalShell title={`Logs - ${modal.instance.name}`} onClose={onClose}>
        <div className="modal-log-list">
          {modal.instance.recentLogs.length === 0 ? (
            <span>Nenhum log recente.</span>
          ) : (
            modal.instance.recentLogs.slice(-20).map((log, index) => <LogLine log={log} key={`${log.timestamp}-${index}`} />)
          )}
        </div>
      </ModalShell>
    );
  }

  if (modal.type === "config") {
    return (
      <ModalShell title={`Configurar - ${modal.instance.name}`} onClose={onClose}>
        <ConfigEditor instance={modal.instance} disabled={disabled} onSave={(config) => onRun(() => onSaveConfig(modal.instance.id, config))} />
      </ModalShell>
    );
  }

  return (
    <ModalShell title={modal.title} onClose={onClose}>
      <p className="confirm-copy">{modal.message}</p>
      <div className="modal-actions">
        <button className="secondary-button" disabled={disabled} onClick={onClose}>
          Cancelar
        </button>
        <button className="danger-button" disabled={disabled} onClick={() => void onRun(modal.action)}>
          Confirmar
        </button>
      </div>
    </ModalShell>
  );
}

function ModalShell({ title, onClose, children }: { title: string; onClose: () => void; children: React.ReactNode }): React.JSX.Element {
  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={onClose}>
      <section className="modal" role="dialog" aria-modal="true" aria-label={title} onMouseDown={(event) => event.stopPropagation()}>
        <div className="modal-header">
          <h3>{title}</h3>
          <button className="icon-button" title="Fechar" onClick={onClose}>
            x
          </button>
        </div>
        {children}
      </section>
    </div>
  );
}

function ConfigEditor({
  instance,
  disabled,
  onSave
}: {
  instance: ServerInstance;
  disabled: boolean;
  onSave: (config: ServerConfig) => Promise<void>;
}): React.JSX.Element {
  const [form, setForm] = useState<ServerConfig>(instance.config);
  const update = (partial: Partial<ServerConfig>): void => setForm((current) => ({ ...current, ...partial }));

  return (
    <form
      className="instance-form"
      onSubmit={(event) => {
        event.preventDefault();
        void onSave(form);
      }}
    >
      <label>
        Nome
        <input value={form.hostname} onChange={(event) => update({ hostname: event.target.value })} disabled={disabled} />
      </label>
      <label>
        Mapa
        <input value={form.map} onChange={(event) => update({ map: event.target.value })} disabled={disabled} />
      </label>
      <label>
        Modo de jogo
        <select
          value={form.gameMode}
          onChange={(event) => update({ gameMode: event.target.value as GameMode })}
          disabled={disabled}
        >
          <option value="casual">Casual</option>
          <option value="competitive">Competitivo</option>
          <option value="wingman">Wingman</option>
          <option value="deathmatch">Deathmatch</option>
        </select>
      </label>
      <div className="form-grid">
        <label>
          Porta
          <input type="number" min={1024} max={65535} value={form.port} onChange={(event) => update({ port: Number.parseInt(event.target.value, 10) || 27015 })} disabled={disabled} />
        </label>
        <label>
          Slots
          <input type="number" min={1} max={64} value={form.maxPlayers} onChange={(event) => update({ maxPlayers: Number.parseInt(event.target.value, 10) || 1 })} disabled={disabled} />
        </label>
      </div>
      <div className="form-grid">
        <label>
          Tickrate
          <input type="number" min={1} max={128} value={form.tickrate} onChange={(event) => update({ tickrate: Number.parseInt(event.target.value, 10) || 64 })} disabled={disabled} />
        </label>
        <label>
          Senha
          <input type="password" value={form.password} onChange={(event) => update({ password: event.target.value })} disabled={disabled} placeholder="Publico" />
        </label>
      </div>
      <button type="submit" disabled={disabled}>
        <Settings size={17} />
        Salvar configuracao
      </button>
    </form>
  );
}

function LogLine({ log }: { log: LogEvent }): React.JSX.Element {
  return (
    <code className={log.level === "error" ? "log-snippet-error" : ""}>
      <span>{new Date(log.timestamp).toLocaleTimeString()}</span>
      {log.line}
    </code>
  );
}

function Toast({ result }: { result: OperationResult }): React.JSX.Element {
  return (
    <div className={`toast ${result.ok ? "toast-ok" : "toast-error"}`}>
      <span>{result.ok ? "OK" : "Erro"}</span>
      <p>{result.message}</p>
    </div>
  );
}

function SkeletonDashboard(): React.JSX.Element {
  return (
    <>
      <section className="summary-grid">
        {Array.from({ length: 6 }).map((_, index) => (
          <div className="skeleton-card" key={index} />
        ))}
      </section>
      <section className="server-grid">
        {Array.from({ length: 2 }).map((_, index) => (
          <div className="skeleton-server" key={index} />
        ))}
      </section>
    </>
  );
}

function getUptime(startedAt: string | null): string {
  if (!startedAt) {
    return "-";
  }

  const elapsedSeconds = Math.max(0, Math.floor((Date.now() - new Date(startedAt).getTime()) / 1000));
  const hours = Math.floor(elapsedSeconds / 3600);
  const minutes = Math.floor((elapsedSeconds % 3600) / 60);
  return `${hours}h ${minutes}m`;
}
