using MediaButler.Media;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// Every folder-style entry in <see cref="MasterVariations.Movie"/> and <see cref="MasterVariations.Tv"/>
/// classifies into its own category by name alone (MB-T47). File-style entries (video extension) are
/// left out. The order of the checks mirrors the folder checks in <see cref="MediaScanner"/>.
/// </summary>
[TestFixture]
public class MasterVariationsClassificationTests
{
    // TV entries the parser currently reads as movies; remove each mark when MB-T190 fixes it.
    private static readonly HashSet<string> KnownMisclassified =
    [
        "Weekly.TV.Show.S01E01E02.720p.HDTV.x264-GROUP",
        "Miniseries.Show.Name.Part.1.Episode.Title.720p.WEB-DL.x264-GROUP",
        "Daily.TV.Show.2024.01.15.720p.HDTV.x264-GROUP",
        "Daily.TV.Show.2024-01-15.1080p.WEB-DL.x264-GROUP",
        "Show.Name.1x01.720p.HDTV.x264-GROUP",
        "Show Name (2010) {tvdb-123456}",
    ];

    private static IEnumerable<TestCaseData> MovieFolders() => Cases(MasterVariations.Movie);

    private static IEnumerable<TestCaseData> TvFolders() => Cases(MasterVariations.Tv);

    private static IEnumerable<TestCaseData> Cases(IEnumerable<string> entries)
        => entries.Where(IsFolderStyle).Select(name =>
        {
            var data = new TestCaseData(name);
            return KnownMisclassified.Contains(name) ? data.Ignore("MB-T190") : data;
        });

    private static bool IsFolderStyle(string name)
        => Path.GetExtension(name).ToLowerInvariant() is not (".mkv" or ".avi" or ".mp4");

    [TestCaseSource(nameof(MovieFolders))]
    public void Movie_folder_name_classifies_as_movie(string name)
        => Assert.That(Classify(name), Is.EqualTo("Movie"), name);

    [TestCaseSource(nameof(TvFolders))]
    public void Tv_folder_name_classifies_as_tv(string name)
        => Assert.That(Classify(name), Is.EqualTo("Tv"), name);

    private static string Classify(string name)
    {
        if (NameParser.LooksLikeExtras(name)) return "Extras";
        if (NameParser.LooksLikeMultiSeason(name)) return "Tv";
        if (NameParser.LooksLikeEpisodeFile(name)
            && NameParser.ParseEpisode(name) is { } episode
            && !string.IsNullOrWhiteSpace(episode.Show)) return "Tv";
        if (NameParser.ParseSingleSeason(name) is not null) return "Tv";
        return NameParser.HasAnySeasonMarker(name) ? "Unknown" : "Movie";
    }
}
