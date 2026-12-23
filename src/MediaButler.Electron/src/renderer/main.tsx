import "@mindattic/electron-react/styles.css";
import "@mindattic/electron-shell/styles.css";
import { createRoot } from "react-dom/client";
import { createBridge } from "@mindattic/electron-react";
import { ConnectionBanner, defineApp, ShellRoot } from "@mindattic/electron-shell";
import contract from "../../contract";
import { RunPage } from "./pages/RunPage";

const app = defineApp({ name: "MediaButler" });

const root = document.querySelector("#root");
if (!root) throw new Error("MediaButler: #root is missing from index.html.");

/** The kit's providers around the one Run page: no sidebar or page routing, as the WPF window had none. */
createRoot(root).render(
  <ShellRoot app={app} bridge={createBridge({ role: "electron" })} contract={contract} deepLinks={false}>
    <ConnectionBanner />
    <RunPage />
  </ShellRoot>,
);
