using System.Threading.Tasks;

namespace PunchKioskMobile.Services;

public interface ISyncService
{
    Task SyncEmployeesAsync();
    Task<bool> PushPunchesAsync();
    Task ClearAllPunchesAsync();
}
