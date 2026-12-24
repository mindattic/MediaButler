import { useEffect, useState } from "react";
import { Badge, Button, Card, Toggle } from "@mindattic/electron-react";
import { host } from "../host";

interface RunHeaderProps {
  /** An action, a dry-run change or the window's own start is in the way of changing the mode. */
  readonly locked: boolean;
  readonly onDryRunChange: (dryRun: boolean) => void;
}

/** The title with the settings cog, then the mode, the folders and FileBot, all as the host last said them. */
export function RunHeader({ locked, onDryRunChange }: RunHeaderProps) {
  const connected = host.useConnectionState().state === "open";
  const header = host.useHostState("run.header");
  const { call: openSettings, error: openError } = host.useHostCall("settings.open");
  const { call: refresh, error: refreshError } = host.useHostCall("header.refresh");
  const [cogStatus, setCogStatus] = useState("");

  // Settings saved in MindAttic Vault meanwhile show up when the window is used again.
  useEffect(() => {
    if (!connected) return;
    const onFocus = () => {
      setCogStatus("");
      void refresh({});
    };
    window.addEventListener("focus", onFocus);
    return () => {
      window.removeEventListener("focus", onFocus);
    };
  }, [connected, refresh]);

  const onSettings = async () => {
    const result = await openSettings({});
    if (result) setCogStatus(result.message);
  };

  return (
    <>
      <header className="mb-title-row">
        <h1>MediaButler</h1>
        <span role="status" aria-live="polite" className="mb-muted">
          {cogStatus}
        </span>
        <Button
          id="settings-cog"
          variant="tool"
          icon="&#xE713;"
          iconOnly
          label="Settings (opens MindAttic Vault)"
          disabled={!connected}
          onClick={() => void onSettings()}
        />
      </header>
      {openError && <p role="alert">Settings could not be opened: {openError.message}</p>}
      {refreshError && <p role="alert">The settings could not be read again: {refreshError.message}</p>}
      {header && (
        <Card aria-label="Status">
          <div className="mb-mode-row">
            {/* Controlled by the host's state, so a change that fails leaves the switch where it was. */}
            <Toggle id="dryrun" checked={header.dryRun} disabled={locked} onCheckedChange={onDryRunChange}>
              Dry-run mode
            </Toggle>
            <Badge kind={header.dryRun ? "good" : "bad"}>{header.modeBadge}</Badge>
          </div>
          <p className="mb-muted mb-line">{header.pathsLine}</p>
          <p className="mb-muted mb-line">{header.fileBotLine}</p>
        </Card>
      )}
    </>
  );
}
