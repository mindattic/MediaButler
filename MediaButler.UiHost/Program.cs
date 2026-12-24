using MediaButler.Contract;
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
builder.AddContract<IMediaButlerMethods, RunPageMethods>();

using var app = builder.Build();

app.MapElectronHost();
// A second host's Run() starts nothing and returns, but this runs before it: Start() must not flip the running
// host back to dry-run.
if (app.Services.GetRequiredService<IElectronHostInfo>().IsPrimary)
{
    app.Services.GetRequiredService<RunState>().Start();
    app.Services.GetRequiredService<LogStream>().Start();
}
app.Run();
