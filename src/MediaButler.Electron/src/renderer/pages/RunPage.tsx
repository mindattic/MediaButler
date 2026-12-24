import { useEffect, useRef, useState } from "react";
import { Button } from "@mindattic/electron-react";
import { host } from "../host";
import { useDryRunOnOpen } from "../useDryRunOnOpen";
import { RunActions, type ActionInfo } from "./RunActions";
import { pickFolder, useRunDialogs, type RunHeaderState } from "./RunDialogs";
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
  /** Why the page itself stopped the last request. */
  const [notice, setNotice] = useState<string>();

  // A question whose connection drops is answered no.
  const dialogs = useRunDialogs();
  const { dismiss } = dialogs;
  const connectionsLost = useRef(0);
  useEffect(() => {
    if (connected) return;
    connectionsLost.current++;
    dismiss();
  }, [connected, dismiss]);

  // An unknown busy state counts as busy: the host has not said yet.
  const locked = !connected || !dryRun.ready || busy?.busy !== false || requestPending;

  const request = async (work: () => Promise<unknown>) => {
    if (locked || requesting.current) return;
    requesting.current = true;
    setRequestPending(true);
    setNotice(undefined);
    try {
      await work();
    } finally {
      requesting.current = false;
      setRequestPending(false);
    }
  };

  const onRun = (info: ActionInfo) =>
    request(async () => {
      const shownLive = header?.dryRun === false;
      const connection = connectionsLost.current;
      // A yes given over a connection that has since dropped doesn't count, even when it is back.
      const lost = () => {
        if (connectionsLost.current === connection) return false;
        setNotice("Nothing was started, because the connection to MediaButler was lost.");
        return true;
      };

      let action = info.action;
      let folder: string | undefined;
      if (info.folderPrompt) {
        try {
          folder = await pickFolder(info.folderPrompt, header?.sourcePath ?? "");
        } catch (reason) {
          setNotice(`Nothing was started, because the folder could not be asked for: ${String(reason)}`);
          return;
        }
        if (lost() || !folder) return;
        if (info.choice) {
          const chosen = await dialogs.choose(info.folderPrompt.title, info.choice, folder);
          if (lost() || !chosen) return;
          action = chosen;
        }
      }

      // Vault may have switched dry-run off since run.header was published, so ask again.
      const current = await refreshHeader({});
      if (lost() || !current) return;
      let confirmedLive = false;
      if (!current.dryRun && info.liveConfirmation) {
        confirmedLive = await dialogs.confirmLive(info, info.liveConfirmation, current, folder);
        if (lost() || !confirmedLive) return;
        // The yes was for the folders it named.
        const now = await refreshHeader({});
        if (lost() || !now) return;
        if (foldersOf(now) !== foldersOf(current)) {
          setNotice("Nothing was started, because the folders changed in the settings while you were being asked.");
          return;
        }
      } else if (!current.dryRun && !shownLive) {
        setNotice(
          "Nothing was started, because the settings were switched to LIVE mode. Start it again to run it LIVE.",
        );
        return;
      }
      await runAction({ action, folder, confirmedLive });
    });

  const error = [
    notice,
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
        onRun={(info) => void onRun(info)}
        onClearLog={() => void request(() => clearLog({}))}
      />
      <RunLog />
      {dialogs.dialog}
    </main>
  );
}

function foldersOf({ sources, destinations }: RunHeaderState): string {
  return JSON.stringify([sources, destinations]);
}
