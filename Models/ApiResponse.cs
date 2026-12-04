using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PunchKioskMobile.Models;

// Matches typical response from /api/punch and other endpoints
public class ApiResponse
{
    public bool Success { get; set; }

    // Optional descriptive message (e.g., "Punch recorded")
    public string? Message { get; set; }

    // When server returns error, capture it here
    public string? ErrorMessage { get; set; }

    // For /api/punch: relative image path returned by server (if any)
    public string? Image { get; set; }

    // For /api/punch: initials computed server-side (e.g., "G.C.")
    public string? EmployeeInitials { get; set; }
}
