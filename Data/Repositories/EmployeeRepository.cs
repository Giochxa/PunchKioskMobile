using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PunchKioskMobile.Data.LocalDb;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Data.Repositories;

public class EmployeeRepository : IEmployeeRepository
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public EmployeeRepository(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<Employee>> GetAllAsync()
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        return await context.Employees.AsNoTracking().OrderBy(e => e.FullName).ToListAsync();
    }

    public async Task<Employee?> GetByUniqueIdAsync(string uniqueId)
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        return await context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.UniqueId == uniqueId && e.IsActive);
    }

    public async Task AddOrUpdateAsync(Employee employee)
    {
        await using var context = await _dbFactory.CreateDbContextAsync();
        var existing = await context.Employees.FirstOrDefaultAsync(e => e.UniqueId == employee.UniqueId);
        if (existing != null)
        {
            existing.FullName = employee.FullName;
            existing.IsActive = employee.IsActive;
            existing.PersonalId = employee.PersonalId;
            existing.BirthDate = employee.BirthDate;
            existing.KioskNote = employee.KioskNote;
            existing.KioskNoteValidFrom = employee.KioskNoteValidFrom;
            existing.KioskNoteValidTo = employee.KioskNoteValidTo;
        }
        else
        {
            context.Employees.Add(employee);
        }

        await context.SaveChangesAsync();
    }

    public async Task AddRangeOrUpdateAsync(IEnumerable<Employee> employees)
    {
        foreach (var emp in employees)
            await AddOrUpdateAsync(emp);
    }
}
