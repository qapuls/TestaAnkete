using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StudentTesting.Api.Data;

public sealed class TestingDbContextFactory : IDesignTimeDbContextFactory<TestingDbContext>
{
    public TestingDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=localhost;Database=student_testing;Username=postgres";
        var options = new DbContextOptionsBuilder<TestingDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new TestingDbContext(options);
    }
}
