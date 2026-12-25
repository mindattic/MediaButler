using MediaButler.FileBot;
using MediaButler.Media;
using MediaButler.Pipeline;
using MediaButler.Settings;
using MindAttic.Vault.Paths;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="FileBotStage"/>: how FileBot's exit code and output become report entries, the folder
/// renames that follow a rename, and the subtitle, dry-run, limit and per-item error rules (MB-T5).
///
/// FileBot is a .cmd stub written into the test's own temp folder: it logs its arguments and plays
/// back a scripted exit code and output, so no real FileBot, media folder, login or network is used.
/// Credentials are always passed in empty, never loaded from the Vault. The Vault roots point at the
/// same temp folder so the audit log of a folder rename lands there too.
/// </summary>
[TestFixture]
[NonParallelizable]
public class FileBotStageTests
{
    private const string CredentialWarning = "OpenSubtitles rejected the login";

    private TempDir tmp = null!;
    private string source = null!;
    private string stubDir = null!;
    private string stubPath = null!;
    private MediaButlerSettings settings = null!;
    private PipelineReport report = null!;
    private StringWriter console = null!;
    private TextWriter previousConsole = null!;
    private string? previousRoaming;
    private string? previousLocal;

    [SetUp]
    public void SetUp()
    {
        tmp = new TempDir();
        previousRoaming = Environment.GetEnvironmentVariable(VaultPaths.RoamingRootEnvVar);
        previousLocal = Environment.GetEnvironmentVariable(VaultPaths.LocalRootEnvVar);
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, tmp.MakeDir("Roaming"));
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, tmp.MakeDir("Local"));
        AuditLog.ResetFailureCount();

        source = tmp.MakeDir("Torrents");
        stubDir = tmp.MakeDir("FileBot");
        stubPath = Path.Combine(stubDir, "filebot.cmd");
        Script(exitCode: 0);

        settings = new MediaButlerSettings
        {
            SourcePath = source,
            TvDestination = tmp.MakeDir("TV"),
            MoviesDestination = tmp.MakeDir("Movies"),
            VariationCatalogPath = Path.Combine(tmp.Path, "variations.json"),
            FileBotPath = stubPath,
            FetchArtwork = false,
        };
        report = new PipelineReport();

        previousConsole = Console.Out;
        console = new StringWriter();
        Console.SetOut(console);
    }

    [TearDown]
    public void TearDown()
    {
        Console.SetOut(previousConsole);
        console.Dispose();
        AuditLog.ResetFailureCount();
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, previousRoaming);
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, previousLocal);
        tmp.Dispose();
    }

    /// <summary>(Re)write the stub so every later call prints this and exits with this code.</summary>
    private void Script(int exitCode, string stdout = "", string stderr = "")
    {
        File.WriteAllText(Path.Combine(stubDir, "out.txt"), stdout);
        File.WriteAllText(Path.Combine(stubDir, "err.txt"), stderr);
        File.WriteAllText(stubPath,
            "@echo off\r\n" +
            ">>\"%~dp0calls.log\" echo ARGS %*\r\n" +
            "type \"%~dp0out.txt\"\r\n" +
            "type \"%~dp0err.txt\" 1>&2\r\n" +
            $"exit {exitCode}\r\n");
    }

    private IReadOnlyList<string> Calls()
    {
        var log = Path.Combine(stubDir, "calls.log");
        return File.Exists(log) ? File.ReadAllLines(log) : Array.Empty<string>();
    }

    private FileBotStage Stage()
    {
        var client = FileBotClient.TryCreate(settings)!;
        // TryCreate falls back to an installed FileBot when the configured path is missing.
        Assert.That(client.ExePath, Is.EqualTo(stubPath), "tests must only ever run the stub");
        return new FileBotStage(settings, client, report, new SubtitleCredentials());
    }

    private static void MakeFile(string folder, string name, int bytes = 16)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name), new byte[bytes]);
    }

    private string Season(string folder, params string[] episodes)
    {
        var dir = Path.Combine(source, folder);
        foreach (var e in episodes) MakeFile(dir, e);
        return dir;
    }

    private string Movie(string folder, string file, int bytes = 2000)
    {
        var dir = Path.Combine(source, folder);
        MakeFile(dir, file, bytes);
        return dir;
    }

    private string InSource(string name) => Path.Combine(source, name);

    // ---- Outcome mapping --------------------------------------------------------------------

    [Test]
    public void Exit_0_counts_the_rename_as_ok()
    {
        Movie("Zorbo Quest (2019)", "Zorbo Quest (2019).mkv");

        Stage().RunMovies();

        Assert.That(report.FileBotMoviesOk, Is.EqualTo(1));
        Assert.That(report.Errors, Is.Empty);
    }

    [Test]
    public void Processed_0_files_counts_as_already_named()
    {
        Script(exitCode: 1, stdout: "Processed 0 files\r\n");
        Season("Zorbo.Tales.S01", "Zorbo Tales - S01E01 - Pilot.mkv");

        Stage().RunTv();

        Assert.That(report.FileBotTvOk, Is.EqualTo(1));
        Assert.That(report.Errors, Is.Empty);
        Assert.That(console.ToString(), Does.Contain("already named"));
    }

    [Test]
    public void Dry_run_TEST_plan_lines_count_as_ok_despite_exit_1()
    {
        settings.DryRun = true;
        Script(exitCode: 1, stdout: "[TEST] from [a.mkv] to [b.mkv]\r\nProcessed 1 files\r\n");
        Season("Zorbo.Tales.S01", "Zorbo.Tales.S01E01.mkv");

        Stage().RunTv();

        Assert.That(report.FileBotTvOk, Is.EqualTo(1));
        Assert.That(report.Errors, Is.Empty);
        Assert.That(Calls().Single(), Does.Contain("--action TEST"));
    }

    [Test]
    public void TEST_plan_lines_with_exit_1_are_a_failure_in_a_live_run()
    {
        Script(exitCode: 1, stdout: "[TEST] from [a.mkv] to [b.mkv]\r\nProcessed 1 files\r\n");
        Season("Zorbo.Tales.S01", "Zorbo.Tales.S01E01.mkv");

        Stage().RunTv();

        Assert.That(report.FileBotTvOk, Is.Zero);
        Assert.That(report.Errors, Has.Count.EqualTo(1));
    }

    [Test]
    public void A_real_failure_records_the_last_interesting_line_and_leaves_the_folder()
    {
        Script(exitCode: 3, stdout: "Rename episodes\r\n",
            stderr: "first line\r\nNo match found\r\nPicked up _JAVA_OPTIONS: -Dx\r\n\r\n");
        var dir = Season("Zorbo.Tales.S01", "Zorbo Tales - S01E01 - Pilot.mkv");

        Stage().RunTv();

        Assert.That(report.Errors, Is.EqualTo(new[] { $"{dir}: FileBot rename exit 3: No match found" }));
        Assert.That(report.FileBotTvOk, Is.Zero);
        Assert.That(Directory.Exists(dir), Is.True, "a failed rename must not sync the folder name");
    }

    [Test]
    public void A_long_failure_line_is_truncated_to_240_characters()
    {
        Script(exitCode: 3, stderr: new string('x', 300) + "\r\n");
        var dir = Movie("Zorbo Quest (2019)", "Zorbo Quest (2019).mkv");

        Stage().RunMovies();

        var detail = new string('x', 239) + "…";
        Assert.That(report.Errors, Is.EqualTo(new[] { $"{dir}: FileBot rename exit 3: {detail}" }));
    }

    // ---- Movie folder sync ------------------------------------------------------------------

    [Test]
    public void A_movie_folder_takes_the_stem_of_its_largest_video()
    {
        settings.FetchArtwork = true;
        var dir = Movie("Zorbo.Quest.2019.1080p", "Zorbo Quest (2019).mkv", bytes: 5000);
        MakeFile(dir, "aaa-trailer.mkv", 10); // sorts first, so only size can pick the feature

        Stage().RunMovies();

        var renamed = InSource("Zorbo Quest (2019)");
        Assert.That(Directory.Exists(dir), Is.False);
        Assert.That(File.Exists(Path.Combine(renamed, "Zorbo Quest (2019).mkv")), Is.True);
        Assert.That(Calls()[^1], Does.Contain("fn:artwork").And.Contain(renamed), "artwork runs on the renamed folder");
    }

    [Test]
    public void A_movie_folder_is_not_renamed_over_an_existing_one()
    {
        var dir = Movie("Zorbo.Quest.2019.1080p", "Zorbo Quest (2019).mkv");
        var existing = Directory.CreateDirectory(InSource("Zorbo Quest (2019)")).FullName;

        Stage().RunMovies();

        Assert.That(Directory.Exists(dir), Is.True);
        Assert.That(Directory.EnumerateFileSystemEntries(existing), Is.Empty);
        Assert.That(report.Errors, Is.Empty);
    }

    [Test]
    public void A_movie_folder_is_not_renamed_in_a_dry_run()
    {
        settings.DryRun = true;
        var dir = Movie("Zorbo.Quest.2019.1080p", "Zorbo Quest (2019).mkv");

        Stage().RunMovies();

        Assert.That(Directory.Exists(dir), Is.True);
        Assert.That(Directory.Exists(InSource("Zorbo Quest (2019)")), Is.False);
        Assert.That(console.ToString(), Does.Contain("[dry: folder -> Zorbo Quest (2019)]"));
    }

    // ---- TV folder sync ---------------------------------------------------------------------

    [Test]
    public void A_season_folder_is_named_from_its_renamed_episodes()
    {
        settings.FetchArtwork = true;
        var dir = Season("Zorbo.S01.1080p", "Zorbo Tales - S01E01 - Pilot.mkv");

        Stage().RunTv();

        var renamed = InSource("Zorbo Tales - Season 01");
        Assert.That(Directory.Exists(dir), Is.False);
        Assert.That(Directory.Exists(renamed), Is.True);
        Assert.That(Calls()[^1], Does.Contain("-script").And.Contain(renamed), "artwork runs on the renamed folder");
    }

    [Test]
    public void A_year_tag_on_the_season_folder_is_preserved()
    {
        Season("Zorbo.Tales.2024.S02", "Zorbo Tales - S02E01 - Return.mkv");

        Stage().RunTv();

        Assert.That(Directory.Exists(InSource("Zorbo Tales (2024) - Season 02")), Is.True);
    }

    [Test]
    public void A_season_folder_is_not_renamed_over_an_existing_one()
    {
        var dir = Season("Zorbo.S01", "Zorbo Tales - S01E01 - Pilot.mkv");
        // Empty, so the scanner does not classify it as a season of its own.
        var existing = Directory.CreateDirectory(InSource("Zorbo Tales - Season 01")).FullName;

        Stage().RunTv();

        Assert.That(Directory.Exists(dir), Is.True);
        Assert.That(Directory.EnumerateFileSystemEntries(existing), Is.Empty);
    }

    [Test]
    public void A_season_folder_is_not_renamed_in_a_dry_run()
    {
        settings.DryRun = true;
        var dir = Season("Zorbo.S01", "Zorbo Tales - S01E01 - Pilot.mkv");

        Stage().RunTv();

        Assert.That(Directory.Exists(dir), Is.True);
        Assert.That(Directory.Exists(InSource("Zorbo Tales - Season 01")), Is.False);
        Assert.That(console.ToString(), Does.Contain("[dry: folder -> Zorbo Tales - Season 01]"));
    }

    [Test]
    public void A_plain_Season_NN_library_folder_is_never_renamed()
    {
        // The scanner only treats a bare "Season 01" as a season when the catalog pins it as TV.
        File.WriteAllText(settings.VariationCatalogPath, """{ "tv": ["Season 01"] }""");
        var dir = Season("Season 01", "Zorbo Tales - S01E01 - Pilot.mkv");

        Stage().RunTv();

        Assert.That(Calls().Single(), Does.Contain("TheTVDB"), "the folder did reach the rename and sync");
        Assert.That(Directory.Exists(dir), Is.True);
        Assert.That(Directory.Exists(InSource("Zorbo Tales - Season 01")), Is.False);
    }

    // ---- Subtitles --------------------------------------------------------------------------

    [Test]
    public void A_subtitle_401_needs_manual_review_and_warns_about_credentials_once()
    {
        Script(exitCode: 1, stdout: "Could not log in: 401 Unauthorized\r\n");
        var first = Movie("Alpha Zorbo (2019)", "Alpha Zorbo (2019).mkv");
        var second = Movie("Beta Zorbo (2020)", "Beta Zorbo (2020).mkv");

        Stage().RunSubtitles();

        Assert.That(report.Errors, Is.Empty);
        Assert.That(report.SubtitlesOk, Is.Zero);
        Assert.That(report.NeedsManual.Select(m => m.Path), Is.EquivalentTo(new[] { first, second }));
        Assert.That(report.NeedsManual.Select(m => m.Reason), Has.All.Contain("401"));
        Assert.That(console.ToString().Split(CredentialWarning).Length - 1, Is.EqualTo(1));
    }

    [Test]
    public void A_non_zero_subtitle_exit_needs_manual_review()
    {
        Script(exitCode: 4, stdout: "No subtitles found\r\n");
        var dir = Movie("Zorbo Quest (2019)", "Zorbo Quest (2019).mkv");

        Stage().RunSubtitles();

        Assert.That(report.Errors, Is.Empty);
        Assert.That(report.NeedsManual,
            Is.EqualTo(new[] { new ManualItem(dir, MediaKind.Movie, "FileBot subtitle fetch exit 4") }));
        Assert.That(console.ToString(), Does.Not.Contain(CredentialWarning));
    }

    // ---- Dry run, limit, per-item errors ----------------------------------------------------

    [Test]
    public void A_dry_run_skips_artwork_and_subtitles()
    {
        settings.DryRun = true;
        settings.FetchArtwork = true;
        settings.EnableSubtitles = true;
        Season("Zorbo.Tales.S01", "Zorbo.Tales.S01E01.mkv");
        Movie("Zorbo Quest (2019)", "Zorbo Quest (2019).mkv");

        Stage().Run();

        Assert.That(Calls(), Has.Count.EqualTo(2), "one TV rename and one movie rename, nothing else");
        Assert.That(Calls(), Has.All.Contain("-rename").And.All.Contain("--action TEST"));
        Assert.That(report.ArtworkOk, Is.Zero);
        Assert.That(report.SubtitlesOk, Is.Zero);
    }

    [Test]
    public void Limit_caps_TV_rename_movie_rename_and_subtitles()
    {
        settings.Limit = 1;
        Season("Alpha.Zorbo.S01", "Alpha Zorbo - S01E01 - Pilot.mkv");
        Season("Beta.Zorbo.S01", "Beta Zorbo - S01E01 - Pilot.mkv");
        Movie("Gamma Zorbo (2019)", "Gamma Zorbo (2019).mkv");
        Movie("Delta Zorbo (2020)", "Delta Zorbo (2020).mkv");

        var stage = Stage();
        stage.RunTv();
        stage.RunMovies();
        stage.RunSubtitles();

        Assert.That(report.FileBotTvOk, Is.EqualTo(1));
        Assert.That(report.FileBotMoviesOk, Is.EqualTo(1));
        Assert.That(report.SubtitlesOk, Is.EqualTo(1));
        Assert.That(Calls(), Has.Count.EqualTo(3));
        Assert.That(Calls()[0], Does.Contain("Alpha"), "TV is taken in show order");
        Assert.That(Calls()[1], Does.Contain("Delta"), "movies are taken in title order");
    }

    [TestCase("tv")]
    [TestCase("movies")]
    [TestCase("subtitles")]
    public void An_exception_on_one_item_is_recorded_and_the_batch_goes_on(string pass)
    {
        var dirs = pass == "tv"
            ? new[]
            {
                Season("Alpha.Zorbo.S01", "Alpha Zorbo - S01E01 - Pilot.mkv"),
                Season("Beta.Zorbo.S01", "Beta Zorbo - S01E01 - Pilot.mkv"),
            }
            : new[]
            {
                Movie("Alpha Zorbo (2019)", "Alpha Zorbo (2019).mkv"),
                Movie("Beta Zorbo (2020)", "Beta Zorbo (2020).mkv"),
            };
        var stage = Stage();
        File.Delete(stubPath); // every launch now throws

        switch (pass)
        {
            case "tv": stage.RunTv(); break;
            case "movies": stage.RunMovies(); break;
            default: stage.RunSubtitles(); break;
        }

        Assert.That(report.Errors, Has.Count.EqualTo(2), "the second item was still tried");
        Assert.That(report.Errors[0], Does.StartWith(dirs[0] + ": "));
        Assert.That(report.Errors[1], Does.StartWith(dirs[1] + ": "));
        Assert.That(report.Errors, Has.None.Contain("FileBot "), "recorded from the exception, not from an exit code");
    }
}
