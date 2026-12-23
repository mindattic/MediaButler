/** Options for `mindattic-electron` (build, dev, release); everything left out is the kit's default. */
export default {
  appName: "MediaButler",
  main: { bundle: [/^@mindattic\//] },
  builder: {
    appId: "com.mindattic.mediabutler",
    icon: "../../assets/icon.ico",
    config: { productName: "MediaButler.Electron", executableName: "MediaButler.Electron" },
  },
};
