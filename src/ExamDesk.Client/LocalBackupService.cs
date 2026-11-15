using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ExamDesk.Client;

/// <summary>
/// Online backups of the local (demo) SQLite database with the rotation required by the retention policy:
/// daily kept 30 days, weekly kept 6 months, monthly kept 5 years.
/// </summary>
public sealed class LocalBackupService(string databasePath, string backupRoot)
{
    public string BackupRoot { get; } = backupRoot;

    public string CreateBackup(string destinationFile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
        using var source = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        using var target = new SqliteConnection($"Data Source={destinationFile};Pooling=False");
        source.Open();
        target.Open();
        source.BackupDatabase(target); // consistent snapshot even while the app is writing
        return destinationFile;
    }

    /// <summary>Creates the scheduled backups that are due and removes expired ones. Returns created files.</summary>
    public List<string> RunScheduled(DateTime? nowLocal = null)
    {
        var now = nowLocal ?? DateTime.Now;
        var created = new List<string>();
        if (!File.Exists(databasePath)) return created;

        var stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        if (!Latest("daily").Any(d => d.Date == now.Date))
            created.Add(CreateBackup(Path.Combine(BackupRoot, "daily", $"examdesk-{stamp}.db")));
        if (!Latest("weekly").Any(d => now - d < TimeSpan.FromDays(7)))
            created.Add(CreateBackup(Path.Combine(BackupRoot, "weekly", $"examdesk-{stamp}.db")));
        if (!Latest("monthly").Any(d => d.Year == now.Year && d.Month == now.Month))
            created.Add(CreateBackup(Path.Combine(BackupRoot, "monthly", $"examdesk-{stamp}.db")));

        Prune("daily", now.AddDays(-30));
        Prune("weekly", now.AddMonths(-6));
        Prune("monthly", now.AddYears(-5));
        return created;
    }

    public IEnumerable<FileInfo> ListBackups() =>
        new[] { "daily", "weekly", "monthly" }
            .Select(k => new DirectoryInfo(Path.Combine(BackupRoot, k)))
            .Where(d => d.Exists)
            .SelectMany(d => d.GetFiles("examdesk-*.db"))
            .OrderByDescending(f => f.Name);

    /// <summary>
    /// Checks the live database before it is opened. A damaged file (for example after a power cut during a write)
    /// is moved aside together with its WAL journal, and the newest intact backup is restored in its place.
    /// Returns null when the database is fine; otherwise the result describes what was done.
    /// </summary>
    public RepairResult? RepairIfDamaged()
    {
        if (!File.Exists(databasePath) || IsIntact(databasePath)) return null;

        SqliteConnection.ClearAllPools();
        var damaged = $"{databasePath}.damaged-{DateTime.Now:yyyyMMdd-HHmmss}";
        File.Move(databasePath, damaged);
        // The journal belongs to the damaged file: it must never be replayed onto the restored one.
        foreach (var suffix in new[] { "-wal", "-shm" })
            if (File.Exists(databasePath + suffix)) File.Move(databasePath + suffix, damaged + suffix);

        foreach (var backup in ListBackups())
        {
            if (!IsIntact(backup.FullName)) continue;
            using (var source = new SqliteConnection($"Data Source={backup.FullName};Mode=ReadOnly;Pooling=False"))
            using (var target = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
            {
                source.Open();
                target.Open();
                source.BackupDatabase(target);
            }
            return new RepairResult(damaged, backup.FullName, backup.LastWriteTime);
        }
        return new RepairResult(damaged, null, null); // no usable backup: a new database will be created
    }

    /// <summary>SQLite's own structural check (pages, b-trees, indexes).</summary>
    public static bool IsIntact(string file)
    {
        try
        {
            using var c = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check(1)";
            return string.Equals(cmd.ExecuteScalar() as string, "ok", StringComparison.OrdinalIgnoreCase);
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>Replaces the live database with a backup. The app must restart afterwards.</summary>
    public void Restore(string backupFile)
    {
        // Validate that the file is an ExamDesk database before touching the live one.
        using (var check = new SqliteConnection($"Data Source={backupFile};Mode=ReadOnly;Pooling=False"))
        {
            check.Open();
            using var cmd = check.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Users','Tests','Attempts')";
            if (Convert.ToInt32(cmd.ExecuteScalar()) != 3) throw new InvalidDataException("Not an ExamDesk backup.");
        }
        SqliteConnection.ClearAllPools();
        var safety = databasePath + ".before-restore";
        if (File.Exists(databasePath)) File.Copy(databasePath, safety, overwrite: true);
        using var source = new SqliteConnection($"Data Source={backupFile};Mode=ReadOnly;Pooling=False");
        using var target = new SqliteConnection($"Data Source={databasePath};Pooling=False");
        source.Open();
        target.Open();
        source.BackupDatabase(target);
    }

    private IEnumerable<DateTime> Latest(string kind) =>
        Files(kind).Select(f => f.stamp);

    private IEnumerable<(FileInfo file, DateTime stamp)> Files(string kind)
    {
        var dir = new DirectoryInfo(Path.Combine(BackupRoot, kind));
        if (!dir.Exists) yield break;
        foreach (var f in dir.GetFiles("examdesk-*.db"))
            if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f.Name)["examdesk-".Length..], "yyyyMMdd-HHmmss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var stamp))
                yield return (f, stamp);
    }

    private void Prune(string kind, DateTime olderThan)
    {
        foreach (var (file, stamp) in Files(kind).ToList())
            if (stamp < olderThan)
                try { file.Delete(); } catch (IOException) { /* in use; retry next time */ }
    }
}

/// <param name="DamagedFile">Where the damaged database was moved (kept for inspection).</param>
/// <param name="RestoredFrom">Backup that replaced it, or null when none was usable.</param>
public sealed record RepairResult(string DamagedFile, string? RestoredFrom, DateTime? BackupTime);
