using MediaButler.Desktop;
using MediaButler.Media;
using MediaButler.Pipeline;
using MediaButler.Settings;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="DesktopRunner"/>, the run path both desktop shells share: the console comes back after a
/// throwing run, the source/destination guard, what FixLibrary and Relocate do to the run settings and
/// where the summary is cut off (MB-T42). <see cref="PathGuardTests"/> and
/// <see cref="PipelineRunnerTests"/> cover the rest of the guard and the CLI. Every folder is inside the
/// test's own temp folder, FileBot is a .cmd stub there and no folder it sees holds a file.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DesktopRunnerTests
{
    private TempDir tmp = null!;
    private string stubPath = null!;
    private DesktopRunner runner = null!;
    private List<string> lines = null!;
    private TextWriter previousOut = null!;
    private TextWriter previousError = null!;

    [SetUp]
    public void SetUp()
    {
        tmp = new TempDir();
        stubPath = Path.Combine(tmp.Path, "filebot.cmd");
        File.WriteAllText(stubPath, "@exit 0\r\n");
        runner = new DesktopRunner(new SettingsService());
        lines = [];
        previousOut = Console.Out;
        previousError = Console.Error;
    }

    [TearDown]
    public void TearDown()
    {
        Console.SetOut(previousOut);
        Console.SetError(previousError);
        tmp.Dispose();
    }

    private MediaButlerSettings Settings(string source) => new()
    {
        SourcePath = source,
        TvDestination = tmp.MakeDir("TV"),
        MoviesDestination = tmp.MakeDir("Movies"),
        MusicDestination = tmp.MakeDir("Music"),
        VariationCatalogPath = Path.Combine(tmp.Path, "variations.json"),
        FileBotPath = stubPath,
    };

    private string Missing => Path.Combine(tmp.Path, "nowhere");

    private string Output => string.Join("\n", lines);

    private PipelineReport Run(PipelineAction action, MediaButlerSettings s, string? folder = null) =>
        runner.Run(action, lines.Add, folder, s);

    // ---- Console redirection ----------------------------------------------------------------

    [Test]
    public void Run_sends_output_to_the_sink_and_restores_the_console()
    {
        var (output, error) = (Console.Out, Console.Error);

        Run(PipelineAction.Scan, Settings(Missing));

        Assert.That(Output, Does.Contain("Source path not found: " + Missing));
        Assert.That(Console.Out, Is.SameAs(output));
        Assert.That(Console.Error, Is.SameAs(error));
    }

    [Test]
    public void Run_restores_the_console_when_the_run_throws()
    {
        var (output, error) = (Console.Out, Console.Error);
        var s = Settings(Missing);

        Assert.That(
            () => runner.Run(PipelineAction.Scan, _ => throw new InvalidOperationException("sink"), runSettings: s),
            Throws.InvalidOperationException.With.Message.EqualTo("sink"));

        Assert.That(Console.Out, Is.SameAs(output));
        Assert.That(Console.Error, Is.SameAs(error));

        // The lock was released too: the next run works.
        Run(PipelineAction.Scan, s);
        Assert.That(Output, Does.Contain("Source path not found"));
    }

    // ---- Source/destination guard -----------------------------------------------------------

    [TestCase(@"C:\",               @"C:\Media\TV", true)]  // a drive root contains everything on it
    [TestCase(@"C:\Media\TV",       @"C:\",         true)]
    [TestCase(@"c:\media\tv",       @"C:\Media\TV", true)]
    [TestCase(@"C:\Media\In\..\TV", @"C:\Media\TV", true)]
    [TestCase("   ",                @"C:\Media\TV", false)]
    [TestCase(@"C:\Media\TV",       @"C:\Media\TV2", false)]
    [TestCase(@"D:\Media",          @"C:\Media",     false)]
    public void PathOverlaps_handles_roots_case_and_relative_segments(string source, string other, bool expected) =>
        Assert.That(PathGuard.PathOverlaps(source, other), Is.EqualTo(expected));

    [TestCase("TV")]
    [TestCase("Movies")]
    [TestCase("Music")]
    public void ValidatePaths_blocks_an_overlapping_destination_live_and_only_warns_in_dry_run(string destination)
    {
        var s = Settings("");
        s.SourcePath = tmp.MakeDir(destination);
        var captured = new StringWriter();
        Console.SetOut(captured);

        s.DryRun = false;
        Assert.That(PathGuard.ValidatePaths(s), Is.False);
        Assert.That(captured.ToString(), Does.Contain("REFUSING TO RUN"));

        var dry = new StringWriter();
        Console.SetOut(dry);
        s.DryRun = true;
        Assert.That(PathGuard.ValidatePaths(s), Is.True);
        Assert.That(dry.ToString(), Does.Contain("WARNING: Source path overlaps"));
        Assert.That(dry.ToString(), Does.Not.Contain("REFUSING TO RUN"));
    }

    [Test]
    public void ValidatePaths_passes_a_separate_source_and_fails_a_missing_one()
    {
        var captured = new StringWriter();
        Console.SetOut(captured);

        Assert.That(PathGuard.ValidatePaths(Settings(tmp.MakeDir("In"))), Is.True);
        Assert.That(captured.ToString(), Is.Empty);
        Assert.That(PathGuard.ValidatePaths(Settings(Missing)), Is.False);
        Assert.That(captured.ToString(), Does.Contain("Source path not found: " + Missing));
    }

    [TestCase(PipelineAction.RunFull)]
    [TestCase(PipelineAction.Rename)]
    [TestCase(PipelineAction.Move)]
    [TestCase(PipelineAction.FileBotSubtitles)]
    public void A_live_run_refuses_a_source_that_is_a_destination(PipelineAction action)
    {
        var s = Settings("");
        s.SourcePath = s.MoviesDestination;
        s.DryRun = false;
        s.EnableSubtitles = true;

        Run(action, s);

        Assert.That(Output, Does.Contain("REFUSING TO RUN"));
    }

    // ---- FixLibrary -------------------------------------------------------------------------

    [TestCase(PipelineAction.FixLibraryMovies, "No movie folders to process.")]
    [TestCase(PipelineAction.FixLibraryTv, "No TV season folders to process.")]
    public void FixLibrary_narrows_the_run_to_the_chosen_folder_without_the_guard(PipelineAction action, string expected)
    {
        var s = Settings(Missing);
        s.ExtraSources = [tmp.MakeDir("Extra")];
        s.Recursive = true;
        s.NoGuard = false;
        s.DryRun = false;
        var library = s.MoviesDestination;

        Run(action, s, $"  {library}  ");

        Assert.Multiple(() =>
        {
            Assert.That(s.SourcePath, Is.EqualTo(library));
            Assert.That(s.NoGuard, Is.True);
            Assert.That(s.ExtraSources, Is.Empty);
            Assert.That(s.Recursive, Is.False);
            Assert.That(Output, Does.Contain(expected));
            Assert.That(Output, Does.Not.Contain("REFUSING TO RUN"));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void FixLibrary_without_a_folder_changes_nothing(string? folder)
    {
        var s = Settings(Missing);
        s.ExtraSources = [@"X:\Two"];
        s.Recursive = true;

        Run(PipelineAction.FixLibraryMovies, s, folder);

        Assert.Multiple(() =>
        {
            Assert.That(Output, Does.Contain("No library folder supplied."));
            Assert.That(s.SourcePath, Is.EqualTo(Missing));
            Assert.That(s.NoGuard, Is.False);
            Assert.That(s.ExtraSources, Is.EqualTo(new[] { @"X:\Two" }));
            Assert.That(s.Recursive, Is.True);
        });
    }

    [Test]
    public void FixLibrary_reports_a_folder_that_does_not_exist()
    {
        Run(PipelineAction.FixLibraryTv, Settings(tmp.MakeDir("In")), Missing);

        Assert.That(Output, Does.Contain("Folder not found: " + Missing));
    }

    // ---- Relocate ---------------------------------------------------------------------------

    [Test]
    public void Relocate_takes_the_chosen_folder_as_the_source()
    {
        var s = Settings(Missing);
        var library = s.TvDestination;

        Run(PipelineAction.Relocate, s, $"  {library}  ");

        Assert.That(s.SourcePath, Is.EqualTo(library));
        Assert.That(Output, Does.Contain("Relocate scan: " + library));
        Assert.That(s.NoGuard, Is.False, "Relocate needs no guard override");
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Relocate_without_a_folder_keeps_the_configured_source(string? folder)
    {
        var source = tmp.MakeDir("In");
        var s = Settings(source);

        Run(PipelineAction.Relocate, s, folder);

        Assert.That(s.SourcePath, Is.EqualTo(source));
        Assert.That(Output, Does.Contain("Relocate scan: " + source));
    }

    [Test]
    public void Relocate_reports_a_folder_that_does_not_exist()
    {
        Run(PipelineAction.Relocate, Settings(tmp.MakeDir("In")), Missing);

        Assert.That(Output, Does.Contain("Source path not found: " + Missing));
        Assert.That(Output, Does.Not.Contain("Relocate scan"));
    }

    // ---- FormatReport -----------------------------------------------------------------------

    private static PipelineReport Report(int errors, int manual)
    {
        var r = new PipelineReport();
        for (var i = 1; i <= errors; i++) r.RecordError($"item{i:00}", "boom");
        for (var i = 1; i <= manual; i++) r.RecordManual($@"X:\In\manual{i:00}", MediaKind.Unknown, "why");
        return r;
    }

    private static int Count(string text, string start) =>
        text.Split('\n').Count(l => l.StartsWith(start, StringComparison.Ordinal));

    [Test]
    public void FormatReport_of_a_clean_run_has_no_error_or_manual_section()
    {
        var text = DesktopRunner.FormatReport(new MediaButlerSettings { DryRun = true }, new PipelineReport());

        Assert.That(text, Does.Contain("Mode             : DRY RUN"));
        Assert.That(text, Does.Not.Contain("Errors:" + Environment.NewLine));
        Assert.That(text, Does.Not.Contain("Needs manual review:"));
    }

    [TestCase(20, 30)]
    [TestCase(1, 1)]
    public void FormatReport_lists_everything_up_to_the_caps(int errors, int manual)
    {
        var text = DesktopRunner.FormatReport(new MediaButlerSettings { DryRun = false }, Report(errors, manual));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Mode             : LIVE"));
            Assert.That(Count(text, "  ! "), Is.EqualTo(errors));
            Assert.That(Count(text, "  - "), Is.EqualTo(manual));
            Assert.That(text, Does.Not.Contain("...and"));
            Assert.That(text, Does.Contain("  - [Unknown] manual01 — why"));
        });
    }

    [Test]
    public void FormatReport_cuts_errors_at_20_and_manual_items_at_30()
    {
        var text = DesktopRunner.FormatReport(new MediaButlerSettings(), Report(25, 37));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Errors           : 25"));
            Assert.That(text, Does.Contain("Needs manual fix : 37"));
            Assert.That(Count(text, "  ! "), Is.EqualTo(20));
            Assert.That(Count(text, "  - "), Is.EqualTo(30));
            Assert.That(text, Does.Contain("item20: boom"));
            Assert.That(text, Does.Not.Contain("item21"));
            Assert.That(text, Does.Contain("  ...and 5 more"));
            Assert.That(text, Does.Contain("manual30"));
            Assert.That(text, Does.Not.Contain("manual31"));
            Assert.That(text, Does.Contain("  ...and 7 more"));
        });
    }
}
