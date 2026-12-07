using System.Text.RegularExpressions;

namespace MediaButler.Media;

/// <summary>
/// Pattern recognition for messy torrent folder names. Each helper has been
/// validated against the canonical pitfall set from the manual run:
///
/// <list type="bullet">
///   <item><c>Better Call Saul Season 1 Complete 1980 x 1080 x264 Phun Psyz</c></item>
///   <item><c>Better.Call.Saul.S05.Complete.1080p.NF.WEBRip.DD+5.1.x264-AJP69</c></item>
///   <item><c>Blindspot.SEASON.01.S01.COMPLETE.720p.WEB-DL.2CH.x265.HEVC-PSA</c></item>
///   <item><c>Bones Complete Series S1-S12 x264 406p + English Subs (MP4)</c></item>
///   <item><c>Breaking Bad (2008) Season 1-5 S01-S05 (1080p BluRay x265 ...)</c></item>
///   <item><c>Law.And.Order.Organized.Crime.S01.COMPLETE.720p.AMZN.WEBRip.x264-GalaxyTV[TGx]</c></item>
///   <item><c>Sherlock.Season.1-4.S01-S04.1080p.10bit.BluRay.5.1.x265.HEVC-MZABI</c></item>
///   <item><c>The Following 2013 Seasons 1 to 3 Complete 720p WEB x264 [i_c]</c></item>
///   <item><c>Wake.Up.Dead.Man.A.Knives.Out.Mystery.2025.2160p.NF.WEB-DL...</c></item>
///   <item><c>Heat (1995) [1080p]</c>, <c>Sicario (2015) [2160p] [4K] [BluRay] [5.1] [YTS.MX]</c></item>
/// </list>
/// </summary>
public static class NameParser
{
    // S01-S05, S1-S12 — used both for detecting multi-season parents and rejecting that match in single-season parse.
    private static readonly Regex MultiSeasonRange = new(
        @"\bS\d{1,2}\s*-\s*S\d{1,2}\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "Seasons 1-5", "Seasons 1 to 3", "Season 1-3"
    private static readonly Regex SeasonRange = new(
        @"\bSeasons?\s+\d{1,2}\s*(?:-|to)\s*\d{1,2}\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "Complete Series", "The Complete Collection" — both signal an all-seasons dump.
    private static readonly Regex CompleteSeries = new(
        @"\b(?:The\s+)?Complete\s+(?:Series|Collection)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Episode marker — used to reject "S01E01" patterns when looking for season-only names
    private static readonly Regex EpisodeMarker = new(
        @"\bS\d{1,2}E\d{1,2}\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // SxxEyy with optional span: "S01E01", "s01e04", "S04E21E22", "S04E25-26",
    // and the split "S01 - E01" shape from flat complete-collection dumps.
    private static readonly Regex EpisodeSxxEyy = new(
        @"\bS(\d{1,2})\s*[-. _]*\s*E(\d{1,3})(?:\s*[-–]\s*E?(\d{1,3})|E(\d{1,3}))?\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "3x09" — season x episode.
    private static readonly Regex EpisodeNxNN = new(
        @"\b(\d{1,2})x(\d{2,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "1.09" — dotted season.episode (e.g. "Battle tech - 1.09 - Road To Camelot").
    // Runs against the RAW name (dots survive), so audio tags like "5.1" (one
    // digit after the dot) and "x265.10bit" (digit before the match) can't hit.
    private static readonly Regex EpisodeDotted = new(
        @"(?<!\d)(\d{1,2})\.(\d{2})(?!\d)",
        RegexOptions.Compiled);

    // "Episode 05" — bare episode files inside an already-identified season folder.
    private static readonly Regex EpisodeWord = new(
        @"\bEpisode\s*(\d{1,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "sample" as its own token in a file stem ("ahsoka...-sample", "Sample.mkv").
    private static readonly Regex SampleToken = new(
        @"(?:^|[\W_])sample(?:[\W_]|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Captures a single Season N or S0N (NOT followed by E\d). Allows leading zero.
    // The non-S-anchor variants (Season N) are tried before bare SN so "Season 5" wins over "S5" inside "Season 5".
    private static readonly Regex SeasonNumber = new(
        @"\b(?:Season\s+|S(?!\d{1,2}E\d{1,2}))0*(\d{1,2})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "Season 1" / "Season 12" / "Season.1" — used when scanning nested subfolders ("Season 1", "Season 10").
    private static readonly Regex BareSeasonFolder = new(
        @"^(?:Season|S)\s*0*(\d{1,2})$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Two distinct year regexes so we can prefer a parenthesised year over a
    // bare leading one — without this, "1917 (2019)" loses the title and parses
    // year=1917.
    private static readonly Regex ParenYear = new(
        @"\(((?:19|20)\d{2})\)",
        RegexOptions.Compiled);

    private static readonly Regex BareYear = new(
        @"\b((?:19|20)\d{2})\b",
        RegexOptions.Compiled);

    // Tail tags FileBot/Plex shouldn't see in a clean title.
    // Anchored by one of the known tokens; the trailing .*$ eats release-group suffixes.
    // DELIBERATELY case-sensitive: "Max" in "Mad Max" must NOT trigger the strip.
    // For mixed-case real-inbox variants add all forms explicitly (Mp4|MP4|mp4, h265|H265).
    // Normalize() converts dots→spaces before this runs, so multi-part tokens use [\s.]?
    // so they match both the raw ("H.265") and normalized ("H 265") forms.
    // Add entries when a new tag turns up before the year in a real-inbox folder name.
    // The (?![A-Za-z]) after the group stops a tag matching the START of an ordinary title word
    // (NFL, MAXIMUM, ENGLAND, PLAYER, Completely...). Digits/punctuation may follow (HDR10, TrueHD7.1,
    // x265-GROUP), so a tag that real names glue to a longer word needs its own alternative (DVD, WEBDL).
    // "Complete" is deliberately NOT a mixed-case tag ("A Complete Unknown"); COMPLETE stays.
    private static readonly Regex TrailingJunk = new(
        // Release flags
        @"\s+(?:COMPLETE|EXTENDED|REMASTERED|PROPER|REPACK|READNFO|UNRATED|Upscaled?|MultiSubs|" +
        // Source / quality tier
        @"WEBSCREENER|TELESYNC|Telesync|DCPRip|DCPRiP|DVDRip|DVD|HDRip|iMAX|IMAX|SDR|Hybrid|UHD|" +
        // Web / optical sources
        @"WEBRip|WEB-DL|WEBDL|WEB|HDTV|BluRay|Bluray|BrRip|BRrip|BDRip|REMUX|BDREMUX|" +
        // Resolution
        @"2160p|1440p|1080p|720p|576p|480p|4K|" +
        // Video codec — [\s.]? handles both raw dots and post-Normalize spaces
        @"AV1|AVC|X265|X264|x265|x264|h265|h264|HEVC|H[\s.]?265|H[\s.]?264|" +
        // Audio codec (DTS also anchors "DTS-HD MA"; bare DDP covers "DDP 5 1" / "DDP.5.1")
        @"TrueHD|OPUS|AAC|AC3|DTS(?:[\s.-]?HDMA)?|DD\+?5[\s.]?1|DDP5[\s.]?1|DDPA|DDP|Atmos|" +
        // HDR / vision
        @"DoVi|MULTiSUBS?|MULTi|HDR|DV|" +
        // Bit depth
        @"10bit|10BIT|10Bit|10bits|10-bit|" +
        // Streaming platform codes (iT = iTunes; others are ALLCAPS forms seen in scene names)
        @"DSNP|ATVP|ATV|PCOK|HULU|PMTP|PLAY|AMZN|NF|HMAX|MAX|iT|" +
        // Broadcaster codes (SBS = Special Broadcasting Service, AU)
        @"SBS|" +
        // Language / subtitle codes (appear before quality tokens when scene packs pre-tag language)
        @"ITA|iTA|ENG|EnG|FRE|LAT|JAP|" +
        // Container
        @"Mp4|MP4|mp4|AVI|MKV)(?![A-Za-z]).*$",
        RegexOptions.Compiled);

    // Index/release-group prefix like "www.UIndex.org    -    " or "[YTS.MX] - ".
    // Always at the very start, ends with a dash + whitespace.
    private static readonly Regex IndexPrefix = new(
        @"^(?:www\.[\w-]+\.\w+|\[[^\]]+\])\s*-\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Top-level folders that are companion content to a show, not a season.
    // Matched against the trailing portion after the last " - " separator.
    private static readonly Regex ExtrasFolder = new(
        @"^(?:Extras|Specials|Bonus|Bonus\s+Disc|Featurettes|Deleted\s+Scenes)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Replace dot/underscore separators with spaces and collapse whitespace.</summary>
    public static string Normalize(string name)
    {
        var n = IndexPrefix.Replace(name, "");
        n = n.Replace('.', ' ').Replace('_', ' ');
        n = Regex.Replace(n, @"\s+", " ");
        return n.Trim();
    }

    /// <summary>
    /// True if the folder name is "Extras", "Specials", "Bonus" (etc.) — these
    /// are companion content to a show and must not be classified as a movie.
    /// </summary>
    public static bool LooksLikeExtras(string folderName)
    {
        var n = Normalize(folderName);
        // Match either the whole thing ("Extras") or the trailing segment after
        // " - " ("The Venture Bros. - Extras").
        var tail = n;
        var dashIdx = n.LastIndexOf(" - ", StringComparison.Ordinal);
        if (dashIdx >= 0) tail = n[(dashIdx + 3)..].Trim();
        return ExtrasFolder.IsMatch(tail);
    }

    /// <summary>True if the folder name itself signals a multi-season dump (range markers, "Complete Series").</summary>
    public static bool LooksLikeMultiSeason(string folderName)
    {
        var n = Normalize(folderName);
        return MultiSeasonRange.IsMatch(n) || SeasonRange.IsMatch(n) || CompleteSeries.IsMatch(n);
    }

    /// <summary>True if a name contains any season marker (single or range).</summary>
    public static bool HasAnySeasonMarker(string folderName)
    {
        var n = Normalize(folderName);
        return SeasonNumber.IsMatch(n) || LooksLikeMultiSeason(n);
    }

    /// <summary>
    /// Parse a single-season folder name. Returns null if no season marker is found.
    /// Rejects multi-season range patterns first so "Seasons 1-5" doesn't return season 1.
    /// </summary>
    public static (string Show, int Season, int? Year)? ParseSingleSeason(string folderName)
    {
        var n = Normalize(folderName);
        if (MultiSeasonRange.IsMatch(n) || SeasonRange.IsMatch(n)) return null;

        var m = SeasonNumber.Match(n);
        if (!m.Success) return null;

        var seasonNum = int.Parse(m.Groups[1].Value);
        // Pre-strip the " - " separator (from our own FormatSeasonFolder output) so
        // the year-in-parens lands at end-of-string before CleanShowName sees it.
        var showPart = Regex.Replace(n[..m.Index].Trim(), @"\s*-+\s*$", "");

        // Extract series-premiere year before CleanShowName strips it.
        // Prefer parenthesised "(2026)" over bare "2026" to mirror movie parsing.
        int? year = null;
        var parenY = ParenYear.Match(showPart);
        if (parenY.Success)
            year = int.Parse(parenY.Groups[1].Value);
        else
        {
            var bareY = BareYear.Match(showPart);
            if (bareY.Success) year = int.Parse(bareY.Groups[1].Value);
        }

        var show = CleanShowName(showPart);
        return string.IsNullOrWhiteSpace(show) ? null : (show, seasonNum, year);
    }

    /// <summary>
    /// Parse a multi-season parent name to recover the show. Strips the range
    /// marker ("S01-S05", "Seasons 1-5", "Complete Series") plus any trailing
    /// year, then cleans junk tags.
    /// </summary>
    public static string? ParseMultiSeasonParent(string folderName)
    {
        var n = Normalize(folderName);
        // Cut at the earliest range/series marker.
        var idx = -1;
        foreach (var r in new[] { MultiSeasonRange, SeasonRange, CompleteSeries })
        {
            var m = r.Match(n);
            if (m.Success && (idx == -1 || m.Index < idx)) idx = m.Index;
        }
        // Some parents only signal multi-season via subfolder structure, not name.
        // In that case keep the whole normalized string and let CleanShowName trim.
        var show = idx >= 0 ? n[..idx].Trim() : n;
        show = CleanShowName(show);
        return string.IsNullOrWhiteSpace(show) ? null : show;
    }

    /// <summary>
    /// Returns the season number if <paramref name="subfolderName"/> looks like a
    /// nested-season subfolder (e.g. "Season 1", "Season 10", "S01",
    /// "Sherlock.Season.1.S01.1080p..."). Otherwise null.
    /// </summary>
    public static int? ParseNestedSeasonName(string subfolderName)
    {
        // Bare "Season N" / "SN"
        var m = BareSeasonFolder.Match(subfolderName.Trim());
        if (m.Success) return int.Parse(m.Groups[1].Value);

        // "Sherlock.Season.1.S01.1080p..." — find first S0N or "Season N"
        var n = Normalize(subfolderName);
        var sm = SeasonNumber.Match(n);
        if (sm.Success) return int.Parse(sm.Groups[1].Value);
        return null;
    }

    /// <summary>
    /// Parse a movie folder name into Title + optional Year. Year is what
    /// disambiguates "Heat (1995)" from a TV show called "Heat".
    /// <para>Pass <paramref name="titleYearOverrides"/> to keep titles like
    /// <c>Blade Runner 2049</c> intact instead of having 2049 parsed as the
    /// release year. The override wins when the normalized folder name starts
    /// with one of the overrides (case-insensitive); any trailing
    /// parenthesised year is still extracted as the release year.</para>
    /// </summary>
    public static (string Title, int? Year) ParseMovie(string folderName, IReadOnlyList<string>? titleYearOverrides = null)
    {
        var n = Normalize(folderName);
        // Strip bracket-tags first ("[YTS.MX]", "[i_c]") — they often follow the title.
        n = Regex.Replace(n, @"\[[^\]]*\]", " ").Trim();
        n = Regex.Replace(n, @"\s+", " ");

        // Title-year overrides: the title itself contains a year-shaped number.
        // Check before generic year parsing so we don't strip the override's
        // suffix as a release year.
        if (titleYearOverrides is not null)
        {
            foreach (var ov in titleYearOverrides)
            {
                if (string.IsNullOrWhiteSpace(ov)) continue;
                if (TryMatchOverride(n, ov, out var ovTitle, out var ovYear))
                    return (ovTitle, ovYear);
            }
        }

        // Prefer a parenthesised year — that's an explicit disambiguation by the
        // user. Only fall back to a bare year if no parens are present.
        int? year = null;
        var titleEnd = n.Length;
        var paren = ParenYear.Match(n);
        if (paren.Success)
        {
            year = int.Parse(paren.Groups[1].Value);
            titleEnd = paren.Index;
        }
        else
        {
            var bare = BareYear.Match(n);
            if (bare.Success)
            {
                year = int.Parse(bare.Groups[1].Value);
                titleEnd = bare.Index;
            }
        }

        var title = n[..titleEnd];
        title = TrailingJunk.Replace(title, "");
        // Final cleanups: strip stray parens/brackets/dashes.
        title = Regex.Replace(title, @"[\(\)\[\]]+", " ");
        title = Regex.Replace(title, @"\s+", " ").Trim().TrimEnd('-').Trim();
        return (title, year);
    }

    /// <summary>Cleans up a show-name remnant after the season marker was sliced off.</summary>
    public static string CleanShowName(string raw)
    {
        var n = raw;
        // Strip dangling bracket tags FIRST. They often trail the year
        // ("Sherlock 2010 [GroupX]") — if the year regexes run first they only
        // match at end-of-string, so the bracket would shield the year and leave
        // "Sherlock 2010" as the show name. Remove brackets, then the year.
        n = Regex.Replace(n, @"\[[^\]]*\]", " ");
        n = Regex.Replace(n, @"\s+", " ").Trim();
        // Strip trailing "(YYYY)" or " YYYY" — keeps "The Following" out of "The Following 2013".
        n = Regex.Replace(n, @"\s*\((19|20)\d{2}\)\s*$", "");
        n = Regex.Replace(n, @"\s+(19|20)\d{2}\s*$", "");
        n = Regex.Replace(n, @"\s+", " ").Trim();
        // Strip the canonical " - " separator MediaButler itself inserts before
        // "Season XX". Critical for idempotency: without this, re-running the
        // rename on "The Mentalist - Season 04" would yield
        // "The Mentalist - - Season 04" and so on indefinitely.
        n = Regex.Replace(n, @"\s*-+\s*$", "");
        return n;
    }

    /// <summary>
    /// MediaButler's canonical pre-FileBot TV folder name: <c>{Show} - Season 01</c>
    /// (or <c>{Show} (YYYY) - Season 01</c> when a series-premiere year is known).
    /// Always two-digit padded.
    /// </summary>
    public static string FormatSeasonFolder(string show, int season, int? year = null) =>
        year.HasValue ? $"{show} ({year}) - Season {season:D2}" : $"{show} - Season {season:D2}";

    /// <summary>MediaButler's canonical pre-FileBot movie folder name: <c>{Title} (YYYY)</c>.</summary>
    public static string FormatMovieFolder(string title, int? year) =>
        year.HasValue ? $"{title} ({year.Value})" : title;

    /// <summary>True if the file name contains an SxxEyy pattern.</summary>
    public static bool LooksLikeEpisodeFile(string fileName) => EpisodeMarker.IsMatch(fileName);

    /// <summary>
    /// True when the name carries a "sample" token — promo clips bundled by
    /// release groups ("ahsoka.s01e04...-sample.mkv", "Sample\..."). Callers
    /// should pair this with a size ceiling before treating a file as junk.
    /// </summary>
    public static bool IsSampleName(string fileOrFolderName) =>
        SampleToken.IsMatch(Path.GetFileNameWithoutExtension(fileOrFolderName));

    /// <summary>
    /// Parse an episode marker out of a folder or file name. Handles, in order:
    /// <c>SxxEyy</c> (with <c>E21E22</c> / <c>E25-26</c> spans and the split
    /// <c>S01 - E01</c> shape), <c>3x09</c>, and dotted <c>1.09</c>. Returns
    /// null when no marker is found. <c>Show</c> is the cleaned text before the
    /// marker and may be empty (e.g. <c>S01 - E01 - Nice Face.mkv</c>).
    /// </summary>
    public static EpisodeInfo? ParseEpisode(string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        var n = Normalize(stem);

        var m = EpisodeSxxEyy.Match(n);
        if (m.Success)
        {
            var end = m.Groups[3].Success ? int.Parse(m.Groups[3].Value)
                    : m.Groups[4].Success ? int.Parse(m.Groups[4].Value)
                    : (int?)null;
            return new EpisodeInfo(
                CleanShowName(n[..m.Index]),
                int.Parse(m.Groups[1].Value),
                int.Parse(m.Groups[2].Value),
                end);
        }

        m = EpisodeNxNN.Match(n);
        if (m.Success)
        {
            return new EpisodeInfo(
                CleanShowName(n[..m.Index]),
                int.Parse(m.Groups[1].Value),
                int.Parse(m.Groups[2].Value),
                null);
        }

        // Dotted form runs on the RAW stem — Normalize would turn "1.09" into
        // "1 09" and lose the marker.
        m = EpisodeDotted.Match(stem);
        if (m.Success)
        {
            var rawShow = stem[..m.Index];
            return new EpisodeInfo(
                CleanShowName(Normalize(rawShow)),
                int.Parse(m.Groups[1].Value),
                int.Parse(m.Groups[2].Value),
                null);
        }

        return null;
    }

    /// <summary>
    /// Episode detection for a file already known to live in season
    /// <paramref name="season"/>. Tries <see cref="ParseEpisode"/> first, then
    /// the season-context-only shapes: <c>Episode 05</c> and the 3-digit scene
    /// code (<c>criminal.minds.202</c> → S02E02, only when the leading digits
    /// equal the season). Used to detect duplicate episodes when merging two
    /// dumps of the same season. Returns null when nothing matches.
    /// </summary>
    public static int? ParseEpisodeNumberInSeason(string fileName, int season) =>
        ParseEpisodeSetInSeason(fileName, season)?.First;

    /// <summary>
    /// The full episode span a file in season <paramref name="season"/> holds:
    /// <c>S01E01E02</c> / <c>S01E01-02</c> → (1, 2); a single episode → (n, n).
    /// Duplicate detection compares this whole span, so a double-episode file is
    /// never treated as a copy of (and replaced by, or deleted for) a file that
    /// holds only one of its episodes. Returns null when nothing matches.
    /// </summary>
    public static (int First, int Last)? ParseEpisodeSetInSeason(string fileName, int season)
    {
        var parsed = ParseEpisode(fileName);
        if (parsed is not null)
        {
            if (parsed.Season != season) return null;
            var last = parsed.EpisodeEnd is { } end && end > parsed.Episode ? end : parsed.Episode;
            return (parsed.Episode, last);
        }

        return ParseSingleEpisodeInSeason(fileName, season) is { } ep ? (ep, ep) : null;
    }

    private static int? ParseSingleEpisodeInSeason(string fileName, int season)
    {

        var n = Normalize(Path.GetFileNameWithoutExtension(fileName));
        var m = EpisodeWord.Match(n);
        if (m.Success) return int.Parse(m.Groups[1].Value);

        // 3-digit (or 4-digit for seasons >= 10) scene code: {season}{ep:D2}.
        // Codec/resolution tags are NOT scene codes: "x264"/"H 265" in season 2
        // and "720p" in season 7 would otherwise give every marker-less file the
        // same "episode", and a KeepLargest merge would delete all but one.
        m = Regex.Match(n, $@"(?<![\dxXhH])(?<![hH] ){season}(\d{{2}})(?![\dpP])");
        if (m.Success) return int.Parse(m.Groups[1].Value);

        return null;
    }

    /// <summary>
    /// True when <paramref name="normalized"/> begins with <paramref name="override_"/>
    /// (followed by end-of-string, space, or open-paren). The override's only job
    /// is to shield the year-shaped number it contains from being mistaken for the
    /// release year — so the title is the override <em>plus any residual title
    /// words</em> that precede the real year, and the year is whatever follows.
    /// </summary>
    private static bool TryMatchOverride(string normalized, string override_, out string title, out int? year)
    {
        title = override_;
        year  = null;
        if (!normalized.StartsWith(override_, StringComparison.OrdinalIgnoreCase)) return false;

        // Reject "Blade Runner 2049 Extra" matching override "Blade Runner" —
        // require word boundary after the override.
        if (normalized.Length > override_.Length)
        {
            var next = normalized[override_.Length];
            if (next != ' ' && next != '(' && next != '[') return false;
        }

        var rest = normalized[override_.Length..];
        // Find the release year in the REST only (never inside the override) and
        // split the residual title from it. Prefer a parenthesised year
        // ("300 Rise of an Empire (2014)"); fall back to a bare trailing year
        // ("Blade Runner 2049 2017"). Resolution tags (1080p/2160p) can't match
        // the 19xx/20xx shape, so quality markers won't be read as the year.
        var tailEnd = rest.Length;
        var paren = ParenYear.Match(rest);
        if (paren.Success) { year = int.Parse(paren.Groups[1].Value); tailEnd = paren.Index; }
        else
        {
            var bare = BareYear.Match(rest);
            if (bare.Success) { year = int.Parse(bare.Groups[1].Value); tailEnd = bare.Index; }
        }

        // Keep residual title words ("300" + "Rise of an Empire") instead of
        // truncating to just the override. Strip junk/quality tags and stray
        // brackets the same way the generic movie parser does.
        var tail = rest[..tailEnd];
        tail = TrailingJunk.Replace(tail, "");
        tail = Regex.Replace(tail, @"[\(\)\[\]]+", " ");
        tail = Regex.Replace(tail, @"\s+", " ").Trim().TrimEnd('-').Trim();
        title = string.IsNullOrEmpty(tail) ? override_ : $"{override_} {tail}";
        return true;
    }
}

/// <summary>An episode marker recovered from a folder or file name.</summary>
/// <param name="Show">Cleaned text before the marker; may be empty.</param>
/// <param name="EpisodeEnd">Second episode of a span (<c>S04E21E22</c>, <c>S04E25-26</c>), else null.</param>
public sealed record EpisodeInfo(string Show, int Season, int Episode, int? EpisodeEnd);
