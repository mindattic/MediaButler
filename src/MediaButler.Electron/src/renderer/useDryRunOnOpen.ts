import { useEffect, useState } from "react";
import type { BridgeError } from "@mindattic/electron-bridge";
import { host } from "./host";

export interface DryRunOnOpen {
  /** False until the host is back in dry-run. Start no action before then: it could move real files. */
  readonly ready: boolean;
  /** Why the last try failed. */
  readonly error: BridgeError | undefined;
  readonly retry: () => void;
}

/**
 * Puts dry-run back on when the window opens. The host does so only when it starts, and a window can open on a host
 * that is already running and was left LIVE. The host refuses the change while an action runs, so this waits for it.
 */
export function useDryRunOnOpen(): DryRunOnOpen {
  const connected = host.useConnectionState().state === "open";
  const busy = host.useHostState("run.busy")?.busy;
  const { call, error } = host.useHostCall("settings.setDryRun");
  const [ready, setReady] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    // Undefined is not idle: the host has not said yet.
    if (ready || !connected || busy !== false) return;
    void call({ dryRun: true }).then((header) => {
      if (header) setReady(true);
    });
  }, [ready, connected, busy, attempt, call]);

  return {
    ready,
    error,
    retry: () => {
      setAttempt((n) => n + 1);
    },
  };
}
