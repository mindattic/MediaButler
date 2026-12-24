import { useCallback, useRef, useState, type ReactNode } from "react";
import type { ResultOf } from "@mindattic/electron-bridge/contract";
import { Button, Modal, openFile } from "@mindattic/electron-react";
import type contract from "../../../contract";
import type { ActionInfo, PipelineAction } from "./RunActions";

export type RunHeaderState = ResultOf<typeof contract, "header.refresh">;
type LiveConfirmation = NonNullable<ActionInfo["liveConfirmation"]>;
type FolderPrompt = NonNullable<ActionInfo["folderPrompt"]>;
type ActionChoice = NonNullable<ActionInfo["choice"]>;

interface Question {
  readonly title: string;
  readonly body?: ReactNode;
  readonly cancelText: string;
  readonly answers: readonly { readonly label: string; readonly value: string }[];
  /** Null means no: Cancel, Esc, the close button, a click outside, or dismiss(). */
  readonly answer: (value: string | null) => void;
}

/**
 * The questions the Run page asks before it starts an action. Render `dialog` in the page. Cancel has the focus in
 * each, and only a press of another button counts as a yes.
 */
export function useRunDialogs() {
  const [question, setQuestion] = useState<Question>();
  const open = useRef<Question>(undefined);

  const ask = useCallback(
    (asked: Omit<Question, "answer">) =>
      new Promise<string | null>((resolve) => {
        const next: Question = {
          ...asked,
          answer: (value) => {
            if (open.current !== next) return;
            open.current = undefined;
            setQuestion(undefined);
            resolve(value);
          },
        };
        open.current?.answer(null);
        open.current = next;
        setQuestion(next);
      }),
    [],
  );

  /** Answers the open question, if there is one, with no. */
  const dismiss = useCallback(() => open.current?.answer(null), []);

  /** Asks before files really move, naming every folder the run touches. */
  const confirmLive = async (action: ActionInfo, text: LiveConfirmation, header: RunHeaderState, folder?: string) => {
    const sources = folder === undefined ? header.sources : [folder];
    const folders = [...sources.map((path) => ({ label: "From", path })), ...header.destinations];
    const answer = await ask({
      title: text.title,
      body: (
        <>
          <p>
            <strong>{action.logLabel} will really move files.</strong> It touches these folders:
          </p>
          <dl className="mb-folders">
            {folders.map(({ label, path }) => (
              <div key={label + path}>
                <dt>{label}</dt>
                <dd>{path}</dd>
              </div>
            ))}
          </dl>
          <p className="mb-message">{text.message}</p>
        </>
      ),
      cancelText: text.cancelText,
      answers: [{ label: text.acceptText, value: "accept" }],
    });
    return answer === "accept";
  };

  /** Asks which of the button's actions to run on `folder`; undefined when the person cancels. */
  const choose = async (title: string, choice: ActionChoice, folder: string): Promise<PipelineAction | undefined> => {
    const answer = await ask({
      title,
      body: (
        <>
          <p>{folder}</p>
          <p>{choice.title}</p>
        </>
      ),
      cancelText: choice.cancelText,
      answers: choice.options.map((option) => ({ label: option.label, value: option.action })),
    });
    return choice.options.find((option) => option.action === answer)?.action;
  };

  const dialog = question && <QuestionDialog question={question} />;
  return { dialog, dismiss, confirmLive, choose };
}

/** The native folder picker, the only way to name a folder; undefined when the person cancels. */
export async function pickFolder(prompt: FolderPrompt, sourcePath: string): Promise<string | undefined> {
  const [folder] = await openFile({
    directory: true,
    title: `${prompt.title} - ${prompt.message.replace(/:$/, "")}`,
    defaultPath: prompt.startsWithSourcePath ? sourcePath : undefined,
  });
  return folder;
}

function QuestionDialog({ question }: { readonly question: Question }) {
  const cancel = useRef<HTMLButtonElement>(null);
  const no = () => {
    question.answer(null);
  };
  // Not the kit's Dialog, which gives the focus to the highlighted button.
  return (
    <Modal
      open
      role="alertdialog"
      title={question.title}
      className="mb-question"
      initialFocus={cancel}
      onClose={no}
      footer={
        <>
          <Button ref={cancel} onClick={no}>
            {question.cancelText}
          </Button>
          {question.answers.map(({ label, value }) => (
            <Button
              key={value}
              onClick={() => {
                question.answer(value);
              }}
            >
              {label}
            </Button>
          ))}
        </>
      }
    >
      {question.body}
    </Modal>
  );
}
