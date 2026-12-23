using MediaButler.Desktop;
using MediaButler.Diagnostics;
using MediaButler.Settings;
using MediaButler.UiHost;
using MediaButler.UiHost.Methods;
using MindAttic.Components.Electron.Host;
using MindAttic.Vault.Credentials;
using MindAttic.Vault.Settings.Manifest;

// LAMP (MB-T27): same install-time switch as the CLI and the WPF shell (seed + manifest, then exit).
if (SettingsManifestCommand.TryRun<MediaButlerSettings>(args)) return;
KeyImporter.ImportAppScopedFor(MediaButlerSettings.AppId);

// Same crash record as the other front doors. There is no dispatcher here: the Electron host answers a
// method's exception as an error and logs it, so only what escapes every handler arrives here.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    if (e.ExceptionObject is Exception ex) CrashLog.Fatal("AppDomain unhandled exception", ex);
};

var builder = WebApplication.CreateBuilder(args);
builder.AddElectronHost(host =>
{
    host.AppName = MediaButlerSettings.AppId;
    host.HostName = "MediaButler.UiHost";
    // Two hosts could run two pipelines over the same inbox at once.
    host.SingleInstance = true;
    host.LogComponent = "UiHost";
});
builder.Services.AddSingleton<SettingsService>();
builder.Services.AddSingleton<DesktopRunner>();
builder.Services.AddSingleton<RunState>();
builder.Services.AddSingleton<LogStream>();
builder.Services.AddSingleton<ActionRuns>();

using var app = builder.Build();

// A second host must not flip the running one back to dry-run. It also stops here rather than in Run():
// Electron.Host 5.0.0 cancels Kestrel's start, which throws and would land in the crash log.
if (!app.Services.GetRequiredService<IElectronHostInfo>().IsPrimary)
{
    app.Logger.LogWarning("Another MediaButler.UiHost is already running for this user; this one exits");
    return;
}

app.MapElectronHost();
app.MapHostMethods<RunPageMethods>();
app.Services.GetRequiredService<RunState>().Start();
app.Run();
