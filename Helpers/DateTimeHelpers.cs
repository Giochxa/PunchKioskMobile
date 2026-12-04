using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace PunchKioskMobile.Helpers;

public static class DateTimeHelpers
{
    /// <summary>
    /// Converts UTC time to local device time safely.
    /// </summary>
    public static DateTime ToLocalSafe(this DateTime utc)
    {
        if (utc == DateTime.MinValue) return utc;
        return utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
    }

    /// <summary>
    /// Returns formatted string like "19-10-2025 14:32"
    /// </summary>
    public static string ToReadableString(this DateTime dt)
    {
        return dt.ToLocalSafe().ToString("dd-MM-yyyy HH:mm");
    }
}
