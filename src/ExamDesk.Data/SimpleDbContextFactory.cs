using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed class SimpleDbContextFactory(DbContextOptions<ExamDbContext> options) : IDbContextFactory<ExamDbContext>
{
    public ExamDbContext CreateDbContext() => new(options);

    public static SimpleDbContextFactory ForSqlite(string databasePath) =>
        new(new DbContextOptionsBuilder<ExamDbContext>()
            .UseSqlite($"Data Source={databasePath};Default Timeout=30;Foreign Keys=True")
            .Options);
}
