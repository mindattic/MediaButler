using System.Text.Json;
using MediaButler.Commands;
using MediaButler.Settings;
using MediaButler.Ui;
using NUnit.Framework;
using Spectre.Console.Cli;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="BaseSettings.ApplyTo"/>: the CLI flags laid over the persisted settings (MB-T39).
/// Every flag is checked both ways: given, it changes its own setting and nothing else; not given,
/// the persisted value stays. Everything is in memory; no settings file is read or written.
/// What a run with no flag does when the persisted DryRun is false is deliberately not pinned here.
/// </summary>
[TestFixture]
public class BaseSettingsApplyToTests
{
    private static MediaButlerSettings Persisted(bool dryRun = true) => new()
    {
        SourcePath = @"C:\persisted\in",
        ExtraSources = [@"C:\persisted\extra"],
        TvDestination = @"C:\persisted\tv",
        MoviesDestination = @"C:\persisted\movies",
        MusicDestination = @"C:\persisted\music",
        DryRun = dryRun,
        Limit = 7,
    };

    /// <summary>Applies the flags and returns the names of the settings they changed.</summary>
    private static string[] Changed(BaseSettings flags, MediaButlerSettings s)
    {
        var before = JsonSerializer.SerializeToElement(s);
        flags.ApplyTo(s);
        var after = JsonSerializer.SerializeToElement(s);
        return after.EnumerateObject()
            .Where(p => p.Value.GetRawText() != before.GetProperty(p.Name).GetRawText())
            .Select(p => p.Name)
            .ToArray();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void No_flags_leave_the_persisted_values(bool switches)
    {
        var s = Persisted();
        s.Recursive = switches;
        s.EnableSubtitles = switches;
        s.NoGuard = switches;
        s.DuplicateMovieAction = DuplicateMovieAction.Flag;
        s.DuplicateEpisodeAction = DuplicateMovieAction.Flag;
        var extras = s.ExtraSources;

        Assert.That(Changed(new BaseSettings(), s), Is.Empty);
        Assert.That(s.ExtraSources, Is.SameAs(extras));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DryRun_flag_forces_dry_run(bool persisted)
    {
        var s = Persisted(persisted);

        new BaseSettings { DryRun = true }.ApplyTo(s);

        Assert.That(s.DryRun, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Live_flag_turns_dry_run_off(bool persisted)
    {
        var s = Persisted(persisted);

        new BaseSettings { Live = true }.ApplyTo(s);

        Assert.That(s.DryRun, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DryRun_wins_when_both_flags_are_given(bool persisted)
    {
        var s = Persisted(persisted);

        new BaseSettings { DryRun = true, Live = true }.ApplyTo(s);

        Assert.That(s.DryRun, Is.True);
    }

    [Test]
    public void No_flag_other_than_live_turns_dry_run_off()
    {
        var s = Persisted(dryRun: true);

        new BaseSettings
        {
            Source = [@"C:\flag\in"],
            Subtitles = true,
            Recursive = new FlagValue<bool?> { IsSet = true },
            TvDest = @"C:\flag\tv",
            MoviesDest = @"C:\flag\movies",
            MusicDest = @"C:\flag\music",
            Limit = 1,
            Duplicates = "flag",
            TvDuplicates = "flag",
            NoGuard = true,
            Quiet = true,
            Verbose = true,
        }.ApplyTo(s);

        Assert.That(s.DryRun, Is.True);
    }

    [Test]
    public void One_source_replaces_the_primary_and_clears_the_extras()
    {
        var s = Persisted();

        var changed = Changed(new BaseSettings { Source = [@"  C:\flag\in  "] }, s);

        Assert.Multiple(() =>
        {
            Assert.That(changed, Is.EquivalentTo(new[] { "SourcePath", "ExtraSources" }));
            Assert.That(s.SourcePath, Is.EqualTo(@"C:\flag\in"));
            Assert.That(s.ExtraSources, Is.Empty);
        });
    }

    [Test]
    public void Repeated_sources_keep_their_order_trimmed_without_blanks()
    {
        var s = Persisted();

        new BaseSettings { Source = ["  ", @" C:\one ", "", @"C:\two ", @"C:\three"] }.ApplyTo(s);

        Assert.That(s.SourcePath, Is.EqualTo(@"C:\one"));
        Assert.That(s.ExtraSources, Is.EqualTo(new[] { @"C:\two", @"C:\three" }));
    }

    [Test]
    public void Only_blank_sources_leave_the_persisted_inboxes()
    {
        Assert.That(Changed(new BaseSettings { Source = ["", "   "] }, Persisted()), Is.Empty);
    }

    [Test]
    public void The_extra_sources_are_not_the_flags_array()
    {
        var s = Persisted();
        var persistedExtras = s.ExtraSources;
        var flag = new[] { @"C:\one", @"C:\two" };

        new BaseSettings { Source = flag }.ApplyTo(s);
        flag[1] = @"C:\changed";

        Assert.Multiple(() =>
        {
            Assert.That(s.ExtraSources, Is.EqualTo(new[] { @"C:\two" }));
            Assert.That(persistedExtras, Is.EqualTo(new[] { @"C:\persisted\extra" }),
                "the old array is replaced, never edited");
        });
    }

    [Test]
    public void Subtitles_flag_enables_subtitles_only()
    {
        var s = Persisted();

        Assert.That(Changed(new BaseSettings { Subtitles = true }, s), Is.EqualTo(new[] { "EnableSubtitles" }));
        Assert.That(s.EnableSubtitles, Is.True);
    }

    [Test]
    public void NoGuard_flag_skips_the_guard_only()
    {
        var s = Persisted();

        Assert.That(Changed(new BaseSettings { NoGuard = true }, s), Is.EqualTo(new[] { "NoGuard" }));
        Assert.That(s.NoGuard, Is.True);
    }

    [TestCase(null, false, true)]   // bare --recursive
    [TestCase(true, false, true)]   // --recursive=true
    [TestCase(false, true, false)]  // --recursive=false
    public void Recursive_flag_overrides_the_persisted_value(bool? value, bool persisted, bool expected)
    {
        var s = Persisted();
        s.Recursive = persisted;

        new BaseSettings { Recursive = new FlagValue<bool?> { IsSet = true, Value = value } }.ApplyTo(s);

        Assert.That(s.Recursive, Is.EqualTo(expected));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Unset_recursive_flag_leaves_the_persisted_value(bool persisted)
    {
        var s = Persisted();
        s.Recursive = persisted;

        new BaseSettings { Recursive = new FlagValue<bool?>() }.ApplyTo(s);

        Assert.That(s.Recursive, Is.EqualTo(persisted));
    }

    [Test]
    public void Each_destination_flag_overrides_its_own_setting_trimmed()
    {
        var tv = Persisted();
        var movies = Persisted();
        var music = Persisted();

        Assert.Multiple(() =>
        {
            Assert.That(Changed(new BaseSettings { TvDest = @" C:\flag\tv " }, tv),
                Is.EqualTo(new[] { "TvDestination" }));
            Assert.That(tv.TvDestination, Is.EqualTo(@"C:\flag\tv"));
            Assert.That(Changed(new BaseSettings { MoviesDest = @" C:\flag\movies " }, movies),
                Is.EqualTo(new[] { "MoviesDestination" }));
            Assert.That(movies.MoviesDestination, Is.EqualTo(@"C:\flag\movies"));
            Assert.That(Changed(new BaseSettings { MusicDest = @" C:\flag\music " }, music),
                Is.EqualTo(new[] { "MusicDestination" }));
            Assert.That(music.MusicDestination, Is.EqualTo(@"C:\flag\music"));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Blank_text_flags_leave_the_persisted_values(string blank)
    {
        var flags = new BaseSettings
        {
            TvDest = blank,
            MoviesDest = blank,
            MusicDest = blank,
            Duplicates = blank,
            TvDuplicates = blank,
        };
        var s = Persisted();
        s.DuplicateMovieAction = DuplicateMovieAction.Flag;
        s.DuplicateEpisodeAction = DuplicateMovieAction.Flag;

        Assert.That(Changed(flags, s), Is.Empty);
    }

    [Test]
    public void Limit_flag_overrides_the_persisted_limit_only()
    {
        var s = Persisted();

        Assert.That(Changed(new BaseSettings { Limit = 3 }, s), Is.EqualTo(new[] { "Limit" }));
        Assert.That(s.Limit, Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Limit_below_one_is_refused(int limit)
    {
        var s = Persisted();

        Assert.Throws<InvalidOperationException>(() => new BaseSettings { Limit = limit }.ApplyTo(s));
        Assert.That(s.Limit, Is.EqualTo(7));
    }

    // The values themselves are covered in DuplicateMovieActionTests and DuplicateEpisodeActionTests.
    [Test]
    public void Each_duplicates_flag_changes_only_its_own_policy()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Changed(new BaseSettings { Duplicates = "flag" }, Persisted()),
                Is.EqualTo(new[] { "DuplicateMovieAction" }));
            Assert.That(Changed(new BaseSettings { TvDuplicates = "flag" }, Persisted()),
                Is.EqualTo(new[] { "DuplicateEpisodeAction" }));
        });
    }

    [TestCase(false, false, Verbosity.Normal)]
    [TestCase(true, false, Verbosity.Quiet)]
    [TestCase(false, true, Verbosity.Verbose)]
    [TestCase(true, true, Verbosity.Quiet)]
    public void Verbosity_comes_from_quiet_and_verbose(bool quiet, bool verbose, Verbosity expected)
    {
        Assert.That(new BaseSettings { Quiet = quiet, Verbose = verbose }.Verbosity, Is.EqualTo(expected));
    }
}
