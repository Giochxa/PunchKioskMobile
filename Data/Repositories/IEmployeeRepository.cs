using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Data.Repositories;

public interface IEmployeeRepository
{
    Task<List<Employee>> GetAllAsync();
    Task<Employee?> GetByUniqueIdAsync(string uniqueId);
    Task AddOrUpdateAsync(Employee employee);
    Task AddRangeOrUpdateAsync(IEnumerable<Employee> employees);
}
