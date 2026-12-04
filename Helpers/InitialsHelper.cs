using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace PunchKioskMobile.Helpers;

public static class InitialsHelper
{
    /// <summary>
    /// Converts full name into uppercase dotted initials (e.g. "George Chkhaidze" → "G.C.")
    /// </summary>
    public static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return string.Empty;

        var names = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initialsWithDots = string.Join(".", names.Select(n => char.ToUpperInvariant(n[0]))) + ".";
        return initialsWithDots;
    }
}

