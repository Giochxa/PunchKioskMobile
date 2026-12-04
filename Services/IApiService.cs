using System.Collections.Generic;
using System.Threading.Tasks;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Services;

public interface IApiService
{
    Task<List<Employee>> GetEmployeesAsync();
    Task<KioskSettings?> GetKioskSettingsAsync();
    Task<ApiResponse> SaveKioskSettingsAsync(KioskSettings settings);
    Task<ApiResponse> SendPunchAsync(PunchRequestDto punch);
}
