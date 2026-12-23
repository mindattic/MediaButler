import { Badge, Button } from "@mindattic/electron-react";
import { host } from "../host";
import { useDryRunOnOpen } from "../useDryRunOnOpen";
import "./run.css";

/** The window's one page: what the host says about the mode, the paths, FileBot and the current action. */
export function RunPage() {
  const header = host.useHostState("run.header");
  const busy = host.useHostState("run.busy");
  const dryRun = useDryRunOnOpen();

  return (
    <main id="main-content" className="mb-page">
      <h1>MediaButler</h1>
      {header && (
        <section aria-label="Status">
          <Badge kind={header.dryRun ? "good" : "bad"}>{header.modeBadge}</Badge>
          <p>{header.pathsLine}</p>
          <p>{header.fileBotLine}</p>
        </section>
      )}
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
      <p role="status">{busy?.busyText}</p>
    </main>
  );
}
