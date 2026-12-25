using System.Globalization;
using System.Reflection;
using System.Text.Json;
using MediaButler.Media;
using MediaButler.Pipeline;
using MediaButler.Settings;
using MindAttic.Vault.Paths;
using NUnit.Framework;

namespace MediaButler.Tests;

/// <summary>
/// <see cref="AuditLog"/>: the NDJSON record of every mutation, and the failure counter behind the
/// pipeline summary's audit-loss warning (MB-T4).
///
/// The log folder comes from <see cref="VaultPaths.LocalApp"/>. Changing %LOCALAPPDATA% does not
/// move it on Windows (the folder is asked of the OS), so each test points
/// <see cref="VaultPaths.LocalRootEnvVar"/> at its own temp folder and checks that before writing.
/// AuditLog is static, so these tests never run in parallel and reset it on the way in and out.
/// Files are looked up by folder, not by today's name, so midnight UTC cannot break a test.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuditLogTests
{
    private string root = null!;
    private string logDir = null!;
    private string? previousLocalRoot;
    private readonly MediaButlerSettings settings = new();

    [SetUp]
    public void SetUp()
    {
        AuditLog.ResetFailureCount();
        root = Path.Combine(Path.GetTempPath(), "mediabutler-auditlog-" + Guid.NewGuid().ToString("N"));
        logDir = Path.Combine(root, "MediaButler");
        previousLocalRoot = Environment.GetEnvironmentVariable(VaultPaths.LocalRootEnvVar);
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, root);

        // Fails the test before its first write if the redirect did not take.
        Assert.That(AuditLog.FilePath(), Does.StartWith(root + Path.DirectorySeparatorChar),
            "the audit log must be inside the test's temp folder, never the real one");
    }

    [TearDown]
    public void TearDown()
    {
        AuditLog.ResetFailureCount();
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, previousLocalRoot);
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private void Record(string op = "move", string from = @"C:\in\a", string? to = @"C:\out\a",
        bool dryRun = false, MediaKind kind = MediaKind.Movie)
        => AuditLog.Record(settings, dryRun, op, from, to, kind);

    /// <summary>Every line in every day file, oldest day first.</summary>
    private List<string> Lines()
    {
        var lines = new List<string>();
        foreach (var file in Directory.GetFiles(logDir, "audit-*.ndjson").Order(StringComparer.Ordinal))
        {
            // The writer still holds the file open for writing, so the reader has to share that.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null) lines.Add(line);
        }
        return lines;
    }

    private static JsonElement Parse(string line)
    {
        using var doc = JsonDocument.Parse(line);
        return doc.RootElement.Clone();
    }

    /// <summary>Today's and tomorrow's log paths, so a failure set up just before midnight UTC still applies.</summary>
    private string[] TodayAndTomorrow()
    {
        var now = DateTime.UtcNow;
        return new[] { now, now.AddDays(1) }
            .Select(d => Path.Combine(logDir,
                "audit-" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".ndjson"))
            .ToArray();
    }

    private static object? PrivateField(string name)
    {
        var field = typeof(AuditLog).GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(field, Is.Not.Null, $"AuditLog no longer has a '{name}' field");
        return field!.GetValue(null);
    }

    [Test]
    public void Record_appends_one_line_with_every_field()
    {
        var before = DateTime.UtcNow;
        Record("rename", @"C:\in\Show S01", @"C:\out\Show - Season 01", dryRun: true, MediaKind.TvSeason);
        var after = DateTime.UtcNow;

        var lines = Lines();
        Assert.That(lines, Has.Count.EqualTo(1));
        var entry = Parse(lines[0]);
        Assert.That(entry.EnumerateObject().Select(p => p.Name),
            Is.EquivalentTo(new[] { "ts", "op", "kind", "from", "to", "dryRun" }));

        var ts = entry.GetProperty("ts").GetString();
        Assert.That(DateTime.TryParseExact(ts, "o", CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var stamp), Is.True, $"ts '{ts}' is not ISO-8601 'o'");
        Assert.Multiple(() =>
        {
            Assert.That(stamp.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(stamp, Is.InRange(before, after));
            Assert.That(entry.GetProperty("op").GetString(), Is.EqualTo("rename"));
            Assert.That(entry.GetProperty("kind").GetString(), Is.EqualTo("TvSeason"));
            Assert.That(entry.GetProperty("from").GetString(), Is.EqualTo(@"C:\in\Show S01"));
            Assert.That(entry.GetProperty("to").GetString(), Is.EqualTo(@"C:\out\Show - Season 01"));
            Assert.That(entry.GetProperty("dryRun").GetBoolean(), Is.True);
            Assert.That(AuditLog.FailureCount, Is.Zero);
        });
    }

    [Test]
    public void Record_writes_a_null_destination_as_json_null()
    {
        Record("delete-empty", to: null, kind: MediaKind.Empty);

        var entry = Parse(Lines().Single());
        Assert.Multiple(() =>
        {
            Assert.That(entry.GetProperty("to").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(entry.GetProperty("dryRun").GetBoolean(), Is.False);
        });
    }

    [Test]
    public void Record_keeps_a_value_with_line_breaks_on_one_line()
    {
        Record(from: "first\r\nsecond");

        var lines = Lines();
        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.That(Parse(lines[0]).GetProperty("from").GetString(), Is.EqualTo("first\r\nsecond"));
    }

    [Test]
    public void Repeated_calls_keep_appending_in_order()
    {
        for (var i = 1; i <= 3; i++)
        {
            Record("op" + i);
            Assert.That(Lines(), Has.Count.EqualTo(i));
        }

        Assert.That(Lines().Select(l => Parse(l).GetProperty("op").GetString()),
            Is.EqualTo(new[] { "op1", "op2", "op3" }));
    }

    [Test]
    public void Repeated_calls_reuse_the_open_writer()
    {
        Record();
        var writer = PrivateField("writer");
        var path = PrivateField("writerPath");
        Record();
        if (!Equals(path, PrivateField("writerPath")))
        {
            // Midnight UTC fell between the calls, so a new writer is right. It cannot fall twice.
            writer = PrivateField("writer");
            Record();
        }

        Assert.That(writer, Is.Not.Null);
        Assert.That(PrivateField("writer"), Is.SameAs(writer));
    }

    [Test]
    public void FilePath_is_named_for_the_utc_day()
    {
        var before = TodayAndTomorrow()[0];
        var actual = AuditLog.FilePath();
        var after = TodayAndTomorrow()[0];

        Assert.That(actual, Is.EqualTo(before).Or.EqualTo(after));
    }

    [Test]
    public void A_locked_day_file_is_swallowed_and_counted()
    {
        Directory.CreateDirectory(logDir);
        var locks = TodayAndTomorrow()
            .Select(p => new FileStream(p, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            .ToList();
        try
        {
            Assert.DoesNotThrow(() => Record());
            Assert.Multiple(() =>
            {
                Assert.That(AuditLog.FailureCount, Is.EqualTo(1));
                Assert.That(AuditLog.LastFailureMessage, Does.Contain("audit-"));
            });
        }
        finally
        {
            locks.ForEach(s => s.Dispose());
        }
    }

    [Test]
    public void A_directory_at_the_log_path_is_swallowed_and_each_failure_is_counted()
    {
        foreach (var path in TodayAndTomorrow()) Directory.CreateDirectory(path);

        Assert.DoesNotThrow(() => Record());
        Assert.DoesNotThrow(() => Record());

        Assert.Multiple(() =>
        {
            Assert.That(AuditLog.FailureCount, Is.EqualTo(2));
            Assert.That(AuditLog.LastFailureMessage, Does.Contain("audit-"));
        });
    }

    [Test]
    public void ResetFailureCount_clears_the_count_and_the_message()
    {
        foreach (var path in TodayAndTomorrow()) Directory.CreateDirectory(path);
        Record();
        Assert.That(AuditLog.FailureCount, Is.EqualTo(1));
        Assert.That(AuditLog.LastFailureMessage, Is.Not.Null);

        AuditLog.ResetFailureCount();

        Assert.Multiple(() =>
        {
            Assert.That(AuditLog.FailureCount, Is.Zero);
            Assert.That(AuditLog.LastFailureMessage, Is.Null);
        });
    }

    [Test]
    public void ResetFailureCount_closes_the_writer()
    {
        Record();
        var file = Directory.GetFiles(logDir).Single();
        void OpenExclusively()
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        Assert.That(OpenExclusively, Throws.InstanceOf<IOException>(), "the writer should still hold the file");

        AuditLog.ResetFailureCount();

        Assert.That(OpenExclusively, Throws.Nothing);
    }
}
