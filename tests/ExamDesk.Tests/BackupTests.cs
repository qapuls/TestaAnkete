using ExamDesk.Client;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Tests;

public class BackupTests
{
    [Fact]
    public async Task Backup_and_restore_round_trip_with_rotation()
    {
        await using var env = await TestEnv.CreateAsync();
        var root = Path.Combine(Path.GetTempPath(), $"examdesk-backups-{Guid.NewGuid():N}");
        var service = new LocalBackupService(env.DbPath, root);
        try
        {
            int usersBefore;
            await using (var db = await env.Factory.CreateDbContextAsync()) usersBefore = await db.Users.CountAsync();

            // Scheduled run creates daily, weekly and monthly copies; a second run on the same day creates nothing.
            var created = service.RunScheduled(new DateTime(2026, 11, 4, 9, 0, 0));
            Assert.Equal(3, created.Count);
            Assert.Empty(service.RunScheduled(new DateTime(2026, 11, 4, 18, 0, 0)));

            // Old daily copies (> 30 days) are pruned.
            var old = Path.Combine(root, "daily", "examdesk-20260901-090000.db");
            File.Copy(created[0], old);
            service.RunScheduled(new DateTime(2026, 11, 5, 9, 0, 0));
            Assert.False(File.Exists(old));

            // Change data, then restore the backup: the change disappears.
            await using (var db = await env.Factory.CreateDbContextAsync())
            {
                db.Users.Add(new ExamDesk.Core.Domain.User { Username = "after-backup", FullName = "Added after backup", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
                await db.SaveChangesAsync();
                Assert.Equal(usersBefore + 1, await db.Users.CountAsync());
            }
            service.Restore(created[0]);
            await using (var db = await env.Factory.CreateDbContextAsync())
                Assert.Equal(usersBefore, await db.Users.CountAsync());
            Assert.True(File.Exists(env.DbPath + ".before-restore"));

            // A file that is not an ExamDesk database is rejected and the live data stays intact.
            var junk = Path.Combine(root, "junk.db");
            await using (var c = new SqliteConnection($"Data Source={junk};Pooling=False"))
            {
                await c.OpenAsync();
                await using var cmd = c.CreateCommand();
                cmd.CommandText = "CREATE TABLE Other(x INT)";
                await cmd.ExecuteNonQueryAsync();
            }
            Assert.Throws<InvalidDataException>(() => service.Restore(junk));
            await using (var db = await env.Factory.CreateDbContextAsync())
                Assert.Equal(usersBefore, await db.Users.CountAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, true); } catch (IOException) { }
            try { File.Delete(env.DbPath + ".before-restore"); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Damaged_database_is_restored_from_newest_intact_backup()
    {
        await using var env = await TestEnv.CreateAsync();
        var root = Path.Combine(Path.GetTempPath(), $"examdesk-repair-{Guid.NewGuid():N}");
        var service = new LocalBackupService(env.DbPath, root);
        try
        {
            Assert.Null(service.RepairIfDamaged()); // healthy database: nothing happens
            var backup = service.RunScheduled(new DateTime(2026, 11, 4, 9, 0, 0))[0];
            int users;
            await using (var db = await env.Factory.CreateDbContextAsync()) users = await db.Users.CountAsync();

            // Simulate a torn write: overwrite a few database pages in the middle of the file.
            await using (var c = new SqliteConnection($"Data Source={env.DbPath};Pooling=False"))
            {
                await c.OpenAsync();
                await using var cmd = c.CreateCommand();
                cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
                await cmd.ExecuteNonQueryAsync();
            }
            SqliteConnection.ClearAllPools();
            await using (var fs = new FileStream(env.DbPath, FileMode.Open, FileAccess.ReadWrite))
            {
                fs.Position = 4096;
                var garbage = new byte[(int)Math.Min(4096 * 12, fs.Length - 4096)];
                new Random(7).NextBytes(garbage);
                fs.Write(garbage);
            }
            Assert.False(LocalBackupService.IsIntact(env.DbPath));

            var result = service.RepairIfDamaged();
            Assert.NotNull(result);
            Assert.Equal(backup, result!.RestoredFrom);
            Assert.True(File.Exists(result.DamagedFile));
            Assert.True(LocalBackupService.IsIntact(env.DbPath));
            await using (var db = await env.Factory.CreateDbContextAsync())
                Assert.Equal(users, await db.Users.CountAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, true); } catch (IOException) { }
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(env.DbPath)!, Path.GetFileName(env.DbPath) + ".damaged-*"))
                try { File.Delete(f); } catch (IOException) { }
        }
    }
}
