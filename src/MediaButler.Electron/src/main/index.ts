import { createApp } from "@mindattic/electron-main";

void createApp({
  name: "mediabutler",
  title: "MediaButler",
  bridgeRole: "electron",
  window: { width: 1100, height: 900, minWidth: 800, minHeight: 600 },
  backend: {
    appName: "MediaButler",
    devPath: "../../MediaButler.UiHost/bin/{configuration}/net10.0-windows/MediaButler.UiHost.exe",
    configurations: ["Debug", "Release"],
  },
});
