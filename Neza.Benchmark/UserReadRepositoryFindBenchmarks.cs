using BenchmarkDotNet.Attributes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Neza.Infrastructure.Persistence;
using Neza.Infrastructure.Users;
using Snowfake.ix;

namespace Neza.Benchmark;

[MemoryDiagnoser]
[ShortRunJob]
public class UserReadRepositoryFindBenchmarks
{
    private const int UserCount = 1000;
    private const int OperationsPerInvokeCount = 128;
    private Sfid[] _sampleIds = new Sfid[OperationsPerInvokeCount];
    private SqliteConnection _connection = null!;
    private DbContextOptions<NezaReadDbContext> _dbOptions = null!;
    private LegacyUserReadRepository _legacyRepository = null!;
    private UserReadRepository _optimizedRepository = null!;
    private NezaReadDbContext _readDbContext = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        (_connection, _dbOptions, _sampleIds) = UserReadRepositoryBenchmarkDatabase.Create(UserCount, OperationsPerInvokeCount);
        _readDbContext = new NezaReadDbContext(_dbOptions);
        _legacyRepository = new LegacyUserReadRepository(_readDbContext);
        _optimizedRepository = new UserReadRepository(_readDbContext);
    }

    [GlobalCleanup]
    public void GlobalCleanup()
    {
        _readDbContext.Dispose();
        _connection.Dispose();
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = OperationsPerInvokeCount)]
    public async Task LegacyFindAsync()
    {
        for (var i = 0; i < OperationsPerInvokeCount; i++)
        {
            _ = await _legacyRepository.FindAsync(_sampleIds[i], CancellationToken.None);
        }
    }

    [Benchmark(OperationsPerInvoke = OperationsPerInvokeCount)]
    public async Task OptimizedFindAsync()
    {
        for (var i = 0; i < OperationsPerInvokeCount; i++)
        {
            _ = await _optimizedRepository.FindAsync(_sampleIds[i], CancellationToken.None);
        }
    }
}
