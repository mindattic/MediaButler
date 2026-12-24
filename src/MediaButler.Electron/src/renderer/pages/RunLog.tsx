import { useMemo, useRef, type CSSProperties, type KeyboardEvent } from "react";
import { Button, copyText } from "@mindattic/electron-react";
import { LogView } from "@mindattic/electron-react/rich";
import { useRunLog } from "./useRunLog";

/** The output log. It follows the newest line until the person scrolls up, and again once they are back down. */
export function RunLog() {
  const { rows, clears, error, retry, setReading } = useRunLog();
  const selected = useRef<ReadonlySet<string>>(new Set());
  const columns = useMemo(() => rows.reduce((widest, row) => Math.max(widest, row.columns), 0), [rows]);

  // LogView's own copy adds the time and level columns, which these lines don't have.
  const onKeyDownCapture = (event: KeyboardEvent) => {
    if (!(event.ctrlKey || event.metaKey) || event.key.toLowerCase() !== "c") return;
    const lines = rows.filter((row) => selected.current.has(String(row.id)));
    if (lines.length === 0) return;
    event.preventDefault();
    event.stopPropagation();
    void copyText(lines.map((row) => row.message).join("\n"));
  };

  return (
    <section aria-label="Pipeline output log" className="mb-log">
      {error && (
        <div role="alert">
          <p>The earlier log lines could not be loaded: {error.message}</p>
          <Button onClick={retry}>Try again</Button>
        </div>
      )}
      {/* A cleared log starts a new view, which follows the newest line again wherever the old one was scrolled to. */}
      <LogView
        key={clears}
        id="log-output"
        label="Pipeline output log"
        rows={rows}
        showSource={false}
        emptyText="No output yet."
        style={{ "--mb-log-columns": columns } as CSSProperties}
        onSelectionChange={(keys) => {
          selected.current = keys;
        }}
        onFollowChange={(following) => {
          setReading(!following);
        }}
        onKeyDownCapture={onKeyDownCapture}
      />
    </section>
  );
}
