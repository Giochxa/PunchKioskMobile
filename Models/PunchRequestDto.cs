using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace PunchKioskMobile.Models;

// Payload sent to your server /api/punch (matches your MVC PunchController)
public class PunchRequestDto
{
    [JsonPropertyName("personalId")]
    public string? PersonalId { get; set; }  // Server matches PersonalId exactly

    [JsonPropertyName("photoData")]
    public string? ImageBase64 { get; set; }  // base64 (with or without data: prefix)

    [JsonPropertyName("punchTime")]

    //public DateTime PunchTime { get; set; } = DateTime.UtcNow.AddHours(4); // server defaults to UtcNow if MinValue
    public DateTime PunchTime { get; set; } = DateTime.UtcNow;
}
