using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PunchKioskMobile.Models;

public class PunchRecord
{
    public int Id { get; set; }

    // FK to Employee
    public int EmployeeId { get; set; }

    public DateTime PunchTime { get; set; }

    // Local path to saved image (on device). Nullable when photo not captured.
    public string? ImagePath { get; set; }

    // Offline-first: mark true after successful server sync
    public bool IsSynced { get; set; } = false;
    public string? PersonalId { get; set; }

    // Navigation property for EF Core
    public Employee? Employee { get; set; }

    public DateTime? SyncedAt { get; set; }

    // ✅ Visual-only +4h display helper
    public DateTime PunchTimePlus4 => PunchTime.AddHours(4);
}

