using System.Reflection;
using MediaButler.FileBot;
using MediaButler.Media;
using MediaButler.Pipeline;
using MediaButler.Settings;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="PipelineRunner"/> orchestration: which inboxes get processed, how per-source exit codes
/// combine, what a stage run returns, and which commands skip the source/destination overlap guard
/// (MB-T6). Every folder a test touches is inside its own temp folder. FileBot is a .cmd stub there,
/// the subtitle stage is never enabled, and the OpenSubtitles environment variables are cleared (the
/// assembly's <see cref="TestEnvironment"/> already points the Vault roots at a temp folder).
/// </summary>
[TestFixture]
[NonParallelizable]
public class PipelineRunnerTests
{
    private static readonly string[] CredentialVariables =
    [
        "MindAttic__Vault__Subtitles__OpenSubtitles__user",
        "MindAttic__Vault__Subtitles__OpenSubtitles__password",
    ];

    private TempDir tmp = null!;
    private string stubPath = null!;
    private PipelineRunner runner = null!;
    private StringWriter console = null!;
    private TextWriter previousConsole = null!;
    private string?[] previousCredentials = null!;

    [SetUp]
    public void SetUp()
    {
        tmp = new TempDir();
        stubPath = Path.Combine(tmp.Path, "filebot.cmd");
        File.WriteAllText(stubPath, "@exit 0\r\n");
        previousCredentials = CredentialVariables.Select(Environment.GetEnvironmentVariable).ToArray();
        foreach (var name in CredentialVariables) Environment.SetEnvironmentVariable(name, null);
        runner = new PipelineRunner(new SettingsService());
        previousConsole = Console.Out;
        console = new StringWriter();
        Console.SetOut(console);
    }

    [TearDown]
    public void TearDown()
    {
        Console.SetOut(previousConsole);
        console.Dispose();
        for (var i = 0; i < CredentialVariables.Length; i++)
            Environment.SetEnvironmentVariable(CredentialVariables[i], previousCredentials[i]);
        tmp.Dispose();
    }

    private MediaButlerSettings Settings(string source) => new()
    {
        SourcePath = source,
        TvDestination = tmp.MakeDir("TV"),
        MoviesDestination = tmp.MakeDir("Movies"),
        MusicDestination = "",
        VariationCatalogPath = Path.Combine(tmp.Path, "variations.json"),
        FileBotPath = stubPath,
    };

    private string Missing => Path.Combine(tmp.Path, "nowhere");

    // ---- EffectiveSources -------------------------------------------------------------------

    [Test]
    public void EffectiveSources_trims_drops_blanks_and_keeps_order()
    {
        var s = new MediaButlerSettings
        {
            SourcePath = @"  X:\In  ",
            ExtraSources = ["", "   ", "\t", @"X:\Two", @" X:\Three "],
        };

        Assert.That(PipelineRunner.EffectiveSources(s), Is.EqualTo(new[] { @"X:\In", @"X:\Two", @"X:\Three" }));
    }

    [Test]
    public void EffectiveSources_dedupes_ignoring_case_and_trailing_separators()
    {
        var s = new MediaButlerSettings
        {
            SourcePath = @"X:\In",
            ExtraSources = [@"x:\in", @"X:\IN\", @"X:\Two\", @"X:\Two"],
        };

        // The first spelling of each folder is the one kept.
        Assert.That(PipelineRunner.EffectiveSources(s), Is.EqualTo(new[] { @"X:\In", @"X:\Two\" }));
    }

    [Test]
    public void EffectiveSources_without_Recursive_does_not_expand_containers()
    {
        var root = tmp.MakeDir("In");
        tmp.MakeDir(Path.Combine("In", "temp"));
        var s = Settings(root);
        s.ExcludedFolders = ["temp"];

        Assert.That(PipelineRunner.EffectiveSources(s), Is.EqualTo(new[] { root }));
    }

    [Test]
    public void EffectiveSources_with_Recursive_expands_nested_containers_and_skips_dot_folders()
    {
        var root = tmp.MakeDir("In");
        var temp = tmp.MakeDir(Path.Combine("In", "Temp"));
        var incomplete = tmp.MakeDir(Path.Combine("In", "Temp", "incomplete"));
        var deepest = tmp.MakeDir(Path.Combine("In", "Temp", "incomplete", "temp"));
        tmp.MakeDir(Path.Combine("In", ".cache"));
        tmp.MakeDir(Path.Combine("In", "Some Show", "temp")); // parent is not a container, so never entered
        var s = Settings(root);
        s.Recursive = true;
        s.ExcludedFolders = ["temp", "INCOMPLETE", ".cache"];
        s.ExtraSources = [Missing, temp + Path.DirectorySeparatorChar];

        var sources = PipelineRunner.EffectiveSources(s);

        // The explicit extra source keeps its place and is not added a second time by expansion.
        Assert.That(sources, Is.EqualTo(new[]
        {
            root, Missing, temp + Path.DirectorySeparatorChar, incomplete, deepest,
        }));
    }

    // ---- Exit codes -------------------------------------------------------------------------

    [TestCase(0, 0, 0)]
    [TestCase(0, 2, 2)]
    [TestCase(2, 0, 2)]
    [TestCase(2, 2, 2)]
    [TestCase(0, 1, 1)]
    [TestCase(1, 0, 1)]
    [TestCase(1, 2, 1)]
    [TestCase(2, 1, 1)]
    [TestCase(1, 1, 1)]
    public void CombineExit_ranks_errors_over_manual_over_clean(int a, int b, int expected) =>
        Assert.That(PipelineRunner.CombineExit(a, b), Is.EqualTo(expected));

    private int RunStage(MediaButlerSettings s, Action<PipelineReport> body)
    {
        var method = typeof(PipelineRunner).GetMethod("RunStage", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (int)method.Invoke(runner, [s, body, true])!;
    }

    [TestCase(false, false, PipelineRunner.ExitOk)]
    [TestCase(true, false, PipelineRunner.ExitErrors)]
    [TestCase(false, true, PipelineRunner.ExitNeedsManual)]
    [TestCase(true, true, PipelineRunner.ExitErrors)]
    public void RunStage_maps_the_report_to_an_exit_code(bool error, bool manual, int expected)
    {
        var code = RunStage(Settings(tmp.MakeDir("In")), report =>
        {
            if (error) report.RecordError("item", "boom");
            if (manual) report.RecordManual("item", MediaKind.Unknown, "look at me");
        });

        Assert.That(code, Is.EqualTo(expected));
    }

    [Test]
    public void RunStage_refuses_an_overlapping_source_without_running_the_body_unless_NoGuard()
    {
        var s = Settings("");
        s.SourcePath = s.MoviesDestination;
        var runs = 0;

        Assert.That(RunStage(s, _ => runs++), Is.EqualTo(PipelineRunner.ExitErrors));
        Assert.That(runs, Is.Zero);

        s.NoGuard = true;
        Assert.That(RunStage(s, _ => runs++), Is.EqualTo(PipelineRunner.ExitOk));
        Assert.That(runs, Is.EqualTo(1));
    }

    // ---- Guard bypass -----------------------------------------------------------------------

    [Test]
    public void Relocate_runs_against_a_destination_that_Rename_refuses()
    {
        var s = Settings("");
        s.SourcePath = s.MoviesDestination;

        Assert.That(runner.RunRename(s), Is.EqualTo(PipelineRunner.ExitErrors));
        Assert.That(runner.RunRelocate(s), Is.EqualTo(PipelineRunner.ExitOk));
    }

    [Test]
    public void FileBot_only_commands_run_against_a_destination()
    {
        var s = Settings("");
        s.SourcePath = s.MoviesDestination;
        // TryCreate falls back to an installed FileBot when the configured path is missing.
        Assert.That(FileBotClient.TryCreate(s)!.ExePath, Is.EqualTo(stubPath), "tests must only ever use the stub");

        Assert.Multiple(() =>
        {
            Assert.That(runner.RunFileBotTv(s), Is.EqualTo(PipelineRunner.ExitOk));
            Assert.That(runner.RunFileBotMovies(s), Is.EqualTo(PipelineRunner.ExitOk));
        });
        Assert.That(console.ToString(), Does.Not.Contain("REFUSING TO RUN"));
    }

    // ---- Early returns ----------------------------------------------------------------------

    [Test]
    public void Disabled_subtitles_return_0_without_running_anything()
    {
        var s = Settings(Missing);
        s.EnableSubtitles = false;

        Assert.That(runner.RunFileBotSubtitles(s), Is.EqualTo(PipelineRunner.ExitOk));
        Assert.That(console.ToString(), Does.Contain("Subtitles are disabled"));
        Assert.That(console.ToString(), Does.Not.Contain("Pipeline summary"));
    }

    [Test]
    public void Scan_and_Relocate_return_1_for_a_missing_source()
    {
        var s = Settings(Missing);

        Assert.Multiple(() =>
        {
            Assert.That(runner.RunScan(s), Is.EqualTo(PipelineRunner.ExitErrors));
            Assert.That(runner.RunRelocate(s), Is.EqualTo(PipelineRunner.ExitErrors));
        });
        Assert.That(console.ToString(), Does.Contain("Source path not found"));
    }

    [Test]
    public void A_failing_source_is_not_masked_by_a_later_clean_one()
    {
        var s = Settings(Missing);
        s.ExtraSources = [tmp.MakeDir("In")];

        Assert.That(runner.RunScan(s), Is.EqualTo(PipelineRunner.ExitErrors));
        Assert.That(console.ToString(), Does.Contain("Total: 0 root item(s)."));
    }
}
