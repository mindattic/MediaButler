import { useRef, useState } from "react";
import { Button } from "@mindattic/electron-react";
import { host } from "../host";
import { useDryRunOnOpen } from "../useDryRunOnOpen";
import { RunActions, type PipelineAction } from "./RunActions";
import { RunHeader } from "./RunHeader";
import { RunLog } from "./RunLog";
import "./run.css";

/** The window's one page: the mode, the folders and FileBot, the buttons that start an action, and the log. */
export function RunPage() {
  const connected = host.useConnectionState().state === "open";
  const header = host.useHostState("run.header");
  const busy = host.useHostState("run.busy");
  const dryRun = useDryRunOnOpen();
  const { call: setDryRun, error: setDryRunError } = host.useHostCall("settings.setDryRun");
  const { call: refreshHeader, error: refreshError } = host.useHostCall("header.refresh");
  const { call: runAction, error: runError } = host.useHostCall("actions.run");
  const { call: clearLog, error: clearError } = host.useHostCall("log.clear");

  // The ref stops a second click that lands before the buttons are drawn disabled.
  const requesting = useRef(false);
  const [requestPending, setRequestPending] = useState(false);

  // An unknown busy state counts as busy: the host has not said yet.
  const locked = !connected || !dryRun.ready || busy?.busy !== false || requestPending;

  const request = async (work: () => Promise<unknown>) => {
    if (locked || requesting.current) return;
    requesting.current = true;
    setRequestPending(true);
    try {
      await work();
    } finally {
      requesting.current = false;
      setRequestPending(false);
    }
  };

  const onRun = (action: PipelineAction) =>
    request(async () => {
      // Vault may have switched dry-run off since run.header was published, so ask again. A live run needs the
      // confirmation MB-T151 adds; until then it must not start.
      const current = await refreshHeader({});
      if (current?.dryRun !== true) return;
      await runAction({ action });
    });

  const error = [
    setDryRunError && `The mode could not be changed: ${setDryRunError.message}`,
    refreshError && `Nothing was started, because the mode could not be checked: ${refreshError.message}`,
    runError && `The action could not be started: ${runError.message}`,
    clearError && `The log could not be cleared: ${clearError.message}`,
  ].filter((text) => text !== undefined);

  return (
    <main id="main-content" className="mb-page">
      <RunHeader locked={locked} onDryRunChange={(on) => void request(() => setDryRun({ dryRun: on }))} />
      {header?.dryRun === false && !dryRun.ready && busy?.busy && (
        <p role="alert">
          An action was already running in LIVE mode when this window opened. It may be moving real files. Dry-run mode
          comes back on when it ends.
        </p>
      )}
      {header?.dryRun === false && dryRun.ready && (
        <p role="alert">Actions can&apos;t be started in LIVE mode yet. Turn on Dry-run mode to use them.</p>
      )}
      {dryRun.error && !dryRun.ready && !busy?.busy && (
        <div role="alert">
          <p>Dry-run mode could not be turned on: {dryRun.error.message}</p>
          <Button onClick={dryRun.retry}>Try again</Button>
        </div>
      )}
      {error.map((text) => (
        <p key={text} role="alert">
          {text}
        </p>
      ))}
      <RunActions
        locked={locked}
        onRun={(action) => void onRun(action)}
        onClearLog={() => void request(() => clearLog({}))}
      />
      <RunLog />
    </main>
  );
}
