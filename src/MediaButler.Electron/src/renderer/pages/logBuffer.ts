import type { EventOf, StateOf } from "@mindattic/electron-bridge/contract";
import type { LogRow } from "@mindattic/electron-react/rich";
import type contract from "../../../contract";

type LogLines = EventOf<typeof contract, "log.lines">;
type RunLog = StateOf<typeof contract, "run.log">;

/** Lines kept while the newest is in view, as the host and the WPF window keep. */
const MAX_LINES = 2000;
/** Lines kept while the person reads further up, so what they read doesn't move. */
const MAX_LINES_READING = 20_000;

export interface RunLogRow extends LogRow {
  readonly logId: string;
  readonly sequence: number;
  /** The text's width in monospace columns. */
  readonly columns: number;
}

/**
 * The log as the page shows it: every line once and in order, whatever mix of batches and log.get answers brought it.
 * docs/electron/contract.md, "Keeping the log", has the rules. `rows` is a new array after every change.
 */
export class LogBuffer {
  rows: readonly RunLogRow[] = [];
  /** How often the log was cleared. */
  clears = 0;

  private logId: string | undefined;
  /** Number of the last line of `logId` seen, shown or not. */
  private last = 0;
  private cleared: RunLog | undefined;
  private reading = false;
  private synced = false;
  private waiting: LogLines[] = [];

  /** Call right before log.get, whose answer covers every batch sent until now. Later ones are held for it. */
  beginSync(): void {
    this.synced = false;
    this.waiting = [];
  }

  /** Adds a batch, or holds it for log.get's answer. Returns true when log.get has to be called for it. */
  addBatch(batch: LogLines): boolean {
    if (this.synced && batch.logId === this.logId && batch.firstSequence <= this.last + 1) {
      this.merge(batch);
      return false;
    }
    const wasSynced = this.synced;
    this.synced = false;
    this.waiting.push(batch);
    return wasSynced;
  }

  /** Adds log.get's answer and the batches held for it. Returns true when log.get has to be called again. */
  addSnapshot(snapshot: LogLines): boolean {
    this.merge(snapshot);
    this.synced = true;
    const held = this.waiting;
    this.waiting = [];
    let missing = false;
    for (const batch of held) if (this.addBatch(batch)) missing = true;
    return missing;
  }

  /** Applies run.log. */
  applyClear(state: RunLog): void {
    const before = this.cleared;
    this.cleared = state;
    if (state.clearedThrough === null) return;
    if (before?.logId === state.logId && before.clearedThrough === state.clearedThrough) return;
    this.clears++;
    this.reading = false;
    this.rows = this.trim(this.rows.filter((row) => !this.isCleared(row)));
  }

  setReading(reading: boolean): void {
    this.reading = reading;
    this.rows = this.trim(this.rows);
  }

  private merge({ logId, firstSequence, lines }: LogLines): void {
    if (logId !== this.logId) {
      this.logId = logId;
      this.last = 0;
      this.rows = this.rows.filter((row) => !this.isCleared(row));
    }
    const added: RunLogRow[] = [];
    const missing = firstSequence - this.last - 1;
    if (this.last > 0 && missing > 0 && lines.length > 0) {
      added.push(toRow(logId, firstSequence - 1, `… ${String(missing)} lines were not kept …`));
    }
    lines.forEach((line, index) => {
      const sequence = firstSequence + index;
      if (sequence > this.last) added.push(toRow(logId, sequence, line));
    });
    this.last = Math.max(this.last, firstSequence + lines.length - 1);
    const shown = added.filter((row) => !this.isCleared(row));
    if (shown.length > 0) this.rows = this.trim([...this.rows, ...shown]);
  }

  private isCleared(row: RunLogRow): boolean {
    const through = this.cleared?.clearedThrough ?? null;
    if (through === null) return false;
    // Another log's rows are older than the clear, unless they are the new host's and its run.log is still to come.
    return row.logId === this.cleared?.logId ? row.sequence <= through : row.logId !== this.logId;
  }

  private trim(rows: readonly RunLogRow[]): readonly RunLogRow[] {
    const max = this.reading ? MAX_LINES_READING : MAX_LINES;
    return rows.length > max ? rows.slice(-max) : rows;
  }
}

function toRow(logId: string, sequence: number, message: string): RunLogRow {
  // Characters outside Latin-1 can take two columns.
  const wide = message.match(/[^ -\u00ff]/g)?.length ?? 0;
  // LogView wants a time and a level; the host's lines have neither, and run.css hides both columns.
  return {
    id: `${logId}:${String(sequence)}`,
    time: 0,
    level: "info",
    message,
    logId,
    sequence,
    columns: message.length + wide,
  };
}
