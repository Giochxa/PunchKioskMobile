using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace PunchKioskMobile.Models;

public class Employee
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("uniqueId")]
    public string UniqueId { get; set; } = null!;

    [JsonPropertyName("fullName")]
    public string FullName { get; set; } = null!;

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("personalId")]
    public string? PersonalId { get; set; }

    [JsonPropertyName("birthDate")]
    public DateTime? BirthDate { get; set; }

    [JsonPropertyName("kioskNote")]
    public string? KioskNote { get; set; }

    [JsonPropertyName("kioskNoteValidFrom")]
    public DateTime? KioskNoteValidFrom { get; set; }

    [JsonPropertyName("kioskNoteValidTo")]
    public DateTime? KioskNoteValidTo { get; set; }

    public string BirthDateText => BirthDate.HasValue
        ? BirthDate.Value.ToString("dd/MM/yyyy")
        : "-";

    public string ActiveStatusText => IsActive ? "Active" : "Inactive";

    public bool HasActiveKioskNote
    {
        get
        {
            if (string.IsNullOrWhiteSpace(KioskNote))
                return false;

            var today = DateTime.Today;
            var validFrom = KioskNoteValidFrom?.Date;
            var validTo = KioskNoteValidTo?.Date;

            return (!validFrom.HasValue || today >= validFrom.Value) &&
                   (!validTo.HasValue || today <= validTo.Value);
        }
    }
}
