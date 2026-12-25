using System.Text.Json;
using MediaButler.Media;
using MediaButler.Settings;
using MindAttic.Vault.Paths;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="VariationCatalog"/>: seeding on load, path precedence, lenient JSON, the section each
/// kind is recorded in, and when <see cref="VariationCatalog.Save"/> writes (MB-T46).
///
/// Every test points both fallbacks of <see cref="VariationCatalog.ResolvePath"/> (the environment
/// variable and the Vault roaming root) at its own temp folder, so none can reach the real catalog.
/// Comments and unknown sections surviving a save are deliberately not pinned here.
/// </summary>
[TestFixture]
[NonParallelizable]
public class VariationCatalogLoadTests
{
    private const string PathVar = "MEDIABUTLER_VARIATIONS_PATH";

    private string root = null!;
    private string path = null!;
    private string? previousPathVar;
    private string? previousRoamingRoot;

    [SetUp]
    public void SetUp()
    {
        root = Path.Combine(Path.GetTempPath(), "mediabutler-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        path = Path.Combine(root, "variations.json");

        previousPathVar = Environment.GetEnvironmentVariable(PathVar);
        previousRoamingRoot = Environment.GetEnvironmentVariable(VaultPaths.RoamingRootEnvVar);
        Environment.SetEnvironmentVariable(PathVar, path);
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, root);

        Assert.That(VariationCatalog.DefaultPath, Does.StartWith(root + Path.DirectorySeparatorChar),
            "the default catalog must be inside the test's temp folder, never the real one");
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(PathVar, previousPathVar);
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, previousRoamingRoot);
        Directory.Delete(root, recursive: true);
    }

    private void WriteCatalog(string[]? movie = null, string[]? tv = null, string[]? music = null,
        string[]? unknown = null)
        => File.WriteAllText(path, JsonSerializer.Serialize(new { movie, tv, music, unknown }));

    private static IEnumerable<string> Everything(VariationCatalog cat)
        => cat.Movies.Concat(cat.Tv).Concat(cat.Music).Concat(cat.Unknown);

    private static int Occurrences(VariationCatalog cat, string name)
        => Everything(cat).Count(e => string.Equals(e, name, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Seeds
        => MasterVariations.Movie.Concat(MasterVariations.Tv).Concat(MasterVariations.Music);

    [Test]
    public void A_missing_file_is_seeded_from_the_master_list_and_saved()
    {
        var nested = Path.Combine(root, "new", "variations.json");

        var cat = VariationCatalog.Load(nested);
        cat.Save();

        var saved = VariationCatalog.Load(nested);
        Assert.Multiple(() =>
        {
            Assert.That(saved.LoadFailed, Is.False);
            Assert.That(Seeds.Except(Everything(saved), StringComparer.OrdinalIgnoreCase), Is.Empty);
            Assert.That(saved.Movies, Does.Contain(MasterVariations.Movie[0]));
            Assert.That(saved.Tv, Does.Contain(MasterVariations.Tv[0]));
            Assert.That(saved.Music, Does.Contain(MasterVariations.Music[0]));
        });
    }

    [Test]
    public void Seeding_keeps_the_users_entries_first_and_in_their_order()
    {
        string[] movie = ["Zulu mine", "Alpha mine"];
        string[] tv = ["Zulu show", "Alpha show"];
        string[] music = ["Zulu album", "Alpha album"];
        string[] unknown = ["Zulu thing", "Alpha thing"];
        WriteCatalog(movie, tv, music, unknown);

        VariationCatalog.Load(path).Save();

        var saved = VariationCatalog.Load(path);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Movies.Take(2), Is.EqualTo(movie));
            Assert.That(saved.Tv.Take(2), Is.EqualTo(tv));
            Assert.That(saved.Music.Take(2), Is.EqualTo(music));
            Assert.That(saved.Unknown, Is.EqualTo(unknown));
            Assert.That(saved.Movies, Has.Count.GreaterThan(2), "the seeds follow the user's entries");
        });
    }

    [Test]
    public void A_seed_the_user_moved_is_not_added_back_to_its_old_section()
    {
        var movieSeed = MasterVariations.Movie[0];
        var tvSeed = MasterVariations.Tv[0];
        var musicSeed = MasterVariations.Music[0];
        WriteCatalog(tv: [movieSeed], music: [tvSeed], unknown: [musicSeed]);

        VariationCatalog.Load(path).Save();

        var saved = VariationCatalog.Load(path);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Tv, Does.Contain(movieSeed));
            Assert.That(saved.Music, Does.Contain(tvSeed));
            Assert.That(saved.Unknown, Does.Contain(musicSeed));
            Assert.That(Occurrences(saved, movieSeed), Is.EqualTo(1));
            Assert.That(Occurrences(saved, tvSeed), Is.EqualTo(1));
            Assert.That(Occurrences(saved, musicSeed), Is.EqualTo(1));
        });
    }

    [Test]
    public void A_users_entry_that_differs_from_a_seed_only_by_case_keeps_the_users_spelling()
    {
        var mine = MasterVariations.Movie[0].ToUpperInvariant();
        Assert.That(mine, Is.Not.EqualTo(MasterVariations.Movie[0]));
        WriteCatalog(movie: [mine]);

        VariationCatalog.Load(path).Save();

        var saved = VariationCatalog.Load(path);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Movies[0], Is.EqualTo(mine));
            Assert.That(Occurrences(saved, mine), Is.EqualTo(1));
        });
    }

    [Test]
    public void Comments_and_trailing_commas_are_accepted_and_the_entries_survive_a_save()
    {
        File.WriteAllText(path, """
            {
              // hand edited
              "movie": [ "My Movie", /* keep */ ],
              "tv": [ "My Show", ],
              "music": [ "My Album", ],
              "unknown": [ "My Thing", ],
            }
            """);

        var cat = VariationCatalog.Load(path);
        Assert.That(cat.LoadFailed, Is.False);
        cat.Save();

        var saved = VariationCatalog.Load(path);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Movies, Does.Contain("My Movie"));
            Assert.That(saved.Tv, Does.Contain("My Show"));
            Assert.That(saved.Music, Does.Contain("My Album"));
            Assert.That(saved.Unknown, Does.Contain("My Thing"));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("""{ "movie": [ "Mine" """)]
    public void An_empty_or_truncated_file_is_never_overwritten(string content)
    {
        File.WriteAllText(path, content);

        var cat = VariationCatalog.Load(path);
        cat.Record("Something New (2024)", MediaKind.Movie);
        cat.Save();

        Assert.That(cat.LoadFailed, Is.True);
        Assert.That(File.ReadAllText(path), Is.EqualTo(content));
    }

    [Test]
    public void A_locked_file_is_not_overwritten_once_it_is_free_again()
    {
        const string content = """{ "movie": [ "Mine" ] }""";
        File.WriteAllText(path, content);

        VariationCatalog cat;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            cat = VariationCatalog.Load(path);
        cat.Record("Something New (2024)", MediaKind.Movie);
        cat.Save();

        Assert.That(cat.LoadFailed, Is.True);
        Assert.That(File.ReadAllText(path), Is.EqualTo(content));
    }

    [TestCase(MediaKind.Movie, "movie")]
    [TestCase(MediaKind.MoviePack, "movie")]
    [TestCase(MediaKind.TvSeason, "tv")]
    [TestCase(MediaKind.TvEpisode, "tv")]
    [TestCase(MediaKind.MultiSeasonParent, "tv")]
    [TestCase(MediaKind.Music, "music")]
    [TestCase(MediaKind.Unknown, "unknown")]
    public void Record_files_each_kind_in_its_section(MediaKind kind, string section)
    {
        var cat = VariationCatalog.Load(path);

        Assert.That(cat.Record("Recorded name", kind), Is.True);

        var found = new Dictionary<string, IReadOnlyList<string>>
        {
            ["movie"] = cat.Movies, ["tv"] = cat.Tv, ["music"] = cat.Music, ["unknown"] = cat.Unknown,
        }.Where(s => s.Value.Contains("Recorded name")).Select(s => s.Key);
        Assert.That(found, Is.EqualTo(new[] { section }));
    }

    [TestCase("Recorded name", MediaKind.Empty)]
    [TestCase("Recorded name", MediaKind.Extras)]
    [TestCase("Recorded name", MediaKind.MovieCollection)]
    [TestCase("", MediaKind.Movie)]
    [TestCase("   ", MediaKind.Movie)]
    public void Record_ignores_shells_and_blank_names(string name, MediaKind kind)
    {
        var cat = VariationCatalog.Load(path);
        var before = Everything(cat).Count();

        Assert.That(cat.Record(name, kind), Is.False);
        Assert.That(Everything(cat).Count(), Is.EqualTo(before));
    }

    [Test]
    public void Save_does_not_write_when_nothing_is_new()
    {
        VariationCatalog.Load(path).Save();
        var cat = VariationCatalog.Load(path);
        Assert.That(cat.Record(MasterVariations.Movie[0], MediaKind.Movie), Is.False);
        File.Delete(path); // a write would bring it back

        cat.Save();

        Assert.That(File.Exists(path), Is.False);
    }

    [Test]
    public void Save_writes_once_for_each_change()
    {
        var cat = VariationCatalog.Load(path);
        cat.Save();
        File.Delete(path);

        cat.Save();
        Assert.That(File.Exists(path), Is.False);

        cat.Record("Recorded name", MediaKind.Movie);
        cat.Save();
        Assert.That(VariationCatalog.Load(path).Movies, Does.Contain("Recorded name"));
    }

    [Test]
    public void ResolvePath_prefers_the_setting_then_the_variable_then_the_default()
    {
        var fromSetting = Path.Combine(root, "setting.json");
        var fromVariable = Path.Combine(root, "variable.json");
        var fallback = Path.Combine(root, "MediaButler", "variations.json");
        var set = new MediaButlerSettings { VariationCatalogPath = fromSetting };
        var blank = new MediaButlerSettings { VariationCatalogPath = "   " };

        Environment.SetEnvironmentVariable(PathVar, fromVariable);
        Assert.That(VariationCatalog.ResolvePath(set), Is.EqualTo(fromSetting));
        Assert.That(VariationCatalog.ResolvePath(blank), Is.EqualTo(fromVariable));

        Environment.SetEnvironmentVariable(PathVar, "   ");
        Assert.That(VariationCatalog.ResolvePath(blank), Is.EqualTo(fallback));

        Environment.SetEnvironmentVariable(PathVar, null);
        Assert.That(VariationCatalog.ResolvePath(new MediaButlerSettings()), Is.EqualTo(fallback));
    }
}
