import { useEffect } from "react";
import type { ResultOf } from "@mindattic/electron-bridge/contract";
import { Button, Card, Spinner } from "@mindattic/electron-react";
import type contract from "../../../contract";
import { host } from "../host";

export type ActionInfo = ResultOf<typeof contract, "catalog.get">["actions"][number];
export type PipelineAction = ActionInfo["action"];

const LIBRARY_ACTIONS: ReadonlySet<PipelineAction> = new Set([
  "fixLibraryMovies",
  "fixLibraryTv",
  "relocate",
  "scan",
  "status",
]);

interface RunActionsProps {
  /** Nothing may start now: the window is still opening, or something else is running. */
  readonly locked: boolean;
  readonly onRun: (action: ActionInfo) => void;
  readonly onClearLog: () => void;
}

/** The Pipeline and Library Tools buttons, worded by the host's catalog, and the status line under them. */
export function RunActions({ locked, onRun, onClearLog }: RunActionsProps) {
  const connected = host.useConnectionState().state === "open";
  const busy = host.useHostState("run.busy");
  const { call: loadCatalog, data: catalog, error: catalogError } = host.useHostCall("catalog.get");

  useEffect(() => {
    if (connected && !catalog) void loadCatalog({});
  }, [connected, catalog, loadCatalog]);

  // The two Fix Library actions share one button, so only the first of each label gets one.
  const buttons = (catalog?.actions ?? []).filter(
    (info, index, all) => all.findIndex((other) => other.buttonLabel === info.buttonLabel) === index,
  );

  const renderButton = (info: ActionInfo) => (
    <Button
      key={info.action}
      variant={info.action === "runFull" ? "primary" : "default"}
      title={info.tooltip}
      disabled={locked}
      onClick={() => {
        onRun(info);
      }}
    >
      {info.buttonLabel}
    </Button>
  );

  return (
    <>
      {catalogError && (
        <div role="alert">
          <p>The actions could not be loaded: {catalogError.message}</p>
          <Button onClick={() => void loadCatalog({})}>Try again</Button>
        </div>
      )}
      <Card aria-labelledby="pipeline-heading">
        <h2 id="pipeline-heading">Pipeline</h2>
        <div className="mb-buttons">{buttons.filter((i) => !LIBRARY_ACTIONS.has(i.action)).map(renderButton)}</div>
      </Card>
      <Card aria-labelledby="library-heading">
        <h2 id="library-heading">Library Tools</h2>
        <div className="mb-buttons">{buttons.filter((i) => LIBRARY_ACTIONS.has(i.action)).map(renderButton)}</div>
        <div className="mb-status-row">
          <span role="status" aria-live="polite" className="mb-muted mb-busy">
            {busy?.busyText}
          </span>
          {busy?.busy && <Spinner size="sm" aria-hidden="true" />}
          <Button variant="text" disabled={locked} onClick={onClearLog}>
            Clear log
          </Button>
        </div>
      </Card>
    </>
  );
}
