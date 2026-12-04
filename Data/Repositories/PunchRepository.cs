using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Data.Repositories;

public class PunchRepository : IPunchRepository
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public PunchRepository(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<PunchRecord>> GetUnsyncedAsync()
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        return await context.PunchRecords
            .Include(p => p.Employee)
            .Where(p => !p.IsSynced)
            .ToListAsync();
    }

    public async Task AddAsync(PunchRecord punch)
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        context.PunchRecords.Add(punch);
        await context.SaveChangesAsync();
    }

    public async Task MarkAsSyncedAsync(PunchRecord punch)
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        punch.IsSynced = true;
        punch.SyncedAt = DateTime.UtcNow;
        context.PunchRecords.Update(punch);
        await context.SaveChangesAsync();
    }
}

