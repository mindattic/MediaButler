import { useCallback, useEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import type { BridgeError } from "@mindattic/electron-bridge";
import { host } from "../host";
import { LogBuffer, type RunLogRow } from "./logBuffer";

export interface RunLogLines {
  readonly rows: readonly RunLogRow[];
  /** How often the log was cleared while this page was open. */
  readonly clears: number;
  /** Why the lines written before now could not be loaded. */
  readonly error: BridgeError | undefined;
  readonly retry: () => void;
  /** Tell it when the person scrolls up to read, and when they are back at the newest line. */
  readonly setReading: (reading: boolean) => void;
}

/** The host's log, kept whole over a page reload, a reconnect and a host restart. */
export function useRunLog(): RunLogLines {
  const connection = host.useConnectionState();
  const runLog = host.useHostState("run.log");
  const { call: getLog, error } = host.useHostCall("log.get");
  const [buffer] = useState(() => new LogBuffer());
  const [{ rows, clears }, setView] = useState({ rows: buffer.rows, clears: buffer.clears });
  const frame = useRef(0);

  // Once per frame, however fast batches come. The browser reports a scroll just before the frame's callbacks, so
  // drawing right here lets LogView see that the person scrolled up before new lines would pull it back down.
  const show = useCallback(() => {
    if (frame.current !== 0) return;
    frame.current = requestAnimationFrame(() => {
      frame.current = 0;
      flushSync(() => {
        setView({ rows: buffer.rows, clears: buffer.clears });
      });
    });
  }, [buffer]);

  useEffect(
    () => () => {
      cancelAnimationFrame(frame.current);
      frame.current = 0;
    },
    [],
  );

  const sync = useCallback(async () => {
    let missing = true;
    while (missing) {
      buffer.beginSync();
      const snapshot = await getLog({});
      if (!snapshot) return; // error says why, and a lost connection syncs again when it is back
      missing = buffer.addSnapshot(snapshot);
      show();
    }
  }, [buffer, getLog, show]);

  host.useHostEvent("log.lines", (batch) => {
    if (buffer.addBatch(batch)) void sync();
    else show();
  });

  // The status is a new object for every connection, so this also runs when one drops and returns between renders.
  useEffect(() => {
    if (connection.state === "open") void sync();
  }, [connection, sync]);

  useEffect(() => {
    if (!runLog) return;
    buffer.applyClear(runLog);
    show();
  }, [buffer, runLog, show]);

  const setReading = useCallback(
    (reading: boolean) => {
      buffer.setReading(reading);
      show();
    },
    [buffer, show],
  );

  return {
    rows,
    clears,
    error: connection.state === "open" ? error : undefined,
    retry: () => void sync(),
    setReading,
  };
}
