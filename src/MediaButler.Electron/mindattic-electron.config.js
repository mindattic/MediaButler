/** Options for `mindattic-electron` (build, dev, release); everything left out is the kit's default. */
export default {
  appName: "MediaButler",
  main: { bundle: [/^@mindattic\//] },
  builder: {
    // The release number is mediabutler.exe's; run from the repo root.
    version: { command: "dotnet msbuild MediaButler/MediaButler.csproj -getProperty:Version" },
    appId: "com.mindattic.mediabutler",
    icon: "../../assets/icon.ico",
    config: { productName: "MediaButler.Electron", executableName: "MediaButler.Electron" },
  },
};
