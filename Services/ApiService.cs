using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using PunchKioskMobile.Config;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Services;

public class ApiService : IApiService
{
    private readonly HttpClient _http;

    public ApiService(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        var baseUrl = AppSettings.ServerBaseUrl.Trim().TrimEnd('/');
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
            _http.BaseAddress = uri;

        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    public async Task<List<Employee>> GetEmployeesAsync()
    {
        try
        {
            var url = AppSettings.EmployeesEndpoint;
            var result = await _http.GetFromJsonAsync<List<Employee>>(url);
            return result ?? new List<Employee>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ApiService.GetEmployeesAsync] {ex.Message}");
            return new List<Employee>();
        }
    }

    public async Task<KioskSettings?> GetKioskSettingsAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<KioskSettings>($"{AppSettings.ServerBaseUrl}/api/kiosk/settings");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ApiService.GetKioskSettingsAsync] {ex.Message}");
            return null;
        }
    }

    public async Task<ApiResponse> SaveKioskSettingsAsync(KioskSettings settings)
    {
        try
        {
            var url = $"{AppSettings.ServerBaseUrl}/api/kiosk/settings";
            var resp = await _http.PutAsJsonAsync(url, settings);

            if (!resp.IsSuccessStatusCode)
                resp = await _http.PatchAsJsonAsync(url, settings);

            if (!resp.IsSuccessStatusCode)
                resp = await _http.PostAsJsonAsync(url, settings);

            if (!resp.IsSuccessStatusCode)
            {
                var allow = resp.Headers.TryGetValues("Allow", out var allowValues)
                    ? string.Join(", ", allowValues)
                    : string.Empty;
                var detail = string.IsNullOrWhiteSpace(allow)
                    ? $"HTTP {resp.StatusCode}"
                    : $"HTTP {resp.StatusCode}. Allowed: {allow}";

                return new ApiResponse { Success = false, ErrorMessage = detail };
            }

            try
            {
                var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse>();
                if (parsed != null)
                    return parsed;
            }
            catch
            {
                // Accept a 2xx response even if the endpoint returns no body.
            }

            return new ApiResponse { Success = true, Message = "OK" };
        }
        catch (Exception ex)
        {
            return new ApiResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<ApiResponse> SendPunchAsync(PunchRequestDto punch)
    {
        try
        {
            if (punch == null)
                return new ApiResponse { Success = false, ErrorMessage = "Invalid payload" };

            var url = AppSettings.PunchEndpoint;
            var resp = await _http.PostAsJsonAsync(url, punch);

            // ❗ If HTTP is not success -> fail
            if (!resp.IsSuccessStatusCode)
                return new ApiResponse { Success = false, ErrorMessage = $"HTTP {resp.StatusCode}" };

            // ✅ HTTP success — try to read JSON, but don't *require* it
            try
            {
                var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse>();
                if (parsed != null)
                    return parsed;
            }
            catch
            {
                // Ignore parse errors
            }

            // ✅ Consider success when HTTP 2xx even if body is empty or not in expected shape
            return new ApiResponse { Success = true, Message = "OK" };
        }
        catch (Exception ex)
        {
            return new ApiResponse { Success = false, ErrorMessage = ex.Message };
        }
    }
}
