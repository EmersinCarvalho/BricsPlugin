import type React from "react";
import { useEffect, useState } from "react";
import type { ServerConfig } from "../../shared/ipc";

interface ConfigFormProps {
  config: ServerConfig;
  disabled: boolean;
  onSave: (config: ServerConfig) => Promise<void>;
}

export function ConfigForm({ config, disabled, onSave }: ConfigFormProps): React.JSX.Element {
  const [form, setForm] = useState<ServerConfig>(config);

  useEffect(() => {
    setForm(config);
  }, [config]);

  return (
    <form
      className="panel config-form"
      onSubmit={(event) => {
        event.preventDefault();
        void onSave(form);
      }}
    >
      <div className="panel-header">
        <div>
          <h2>Configuração</h2>
          <p>Gera o arquivo server.cfg automaticamente.</p>
        </div>
        <button type="submit" disabled={disabled}>
          Salvar cfg
        </button>
      </div>

      <label>
        Hostname
        <input
          value={form.hostname}
          onChange={(event) => setForm((current) => ({ ...current, hostname: event.target.value }))}
          disabled={disabled}
        />
      </label>

      <div className="form-grid">
        <label>
          Mapa
          <input
            value={form.map}
            onChange={(event) => setForm((current) => ({ ...current, map: event.target.value }))}
            disabled={disabled}
          />
        </label>

        <label>
          Max players
          <input
            type="number"
            min={1}
            max={64}
            value={form.maxPlayers}
            onChange={(event) =>
              setForm((current) => ({ ...current, maxPlayers: Number.parseInt(event.target.value, 10) || 1 }))
            }
            disabled={disabled}
          />
        </label>
      </div>

      <label>
        Senha
        <input
          type="password"
          value={form.password}
          onChange={(event) => setForm((current) => ({ ...current, password: event.target.value }))}
          disabled={disabled}
          placeholder="Vazio para público"
        />
      </label>
    </form>
  );
}
