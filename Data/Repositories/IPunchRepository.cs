using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Data.Repositories;

public interface IPunchRepository
{
    Task<List<PunchRecord>> GetUnsyncedAsync();
    Task AddAsync(PunchRecord punch);
    Task MarkAsSyncedAsync(PunchRecord punch);
}
