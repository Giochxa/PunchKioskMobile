namespace PunchKioskMobile.Models;

public class KioskSettings
{
    public const string DefaultIdleNote = "კეთილი იყოს თქვენი მობრძანება!";
    public const double DefaultIdleNoteFontSize = 45;
    public const double DefaultIdleSubTextFontSize = 25;
    public const string DefaultIdleNoteFontAttributes = "Bold,Italic";

    public string? IdleNote { get; set; } = DefaultIdleNote;
    public string? IdleSubText { get; set; }
    public string? BackgroundColor { get; set; }
    public string? TextColor { get; set; }
    public string? SubTextColor { get; set; }
    public string? IdleNoteFontFamily { get; set; }
    public double? IdleNoteFontSize { get; set; }
    public string? IdleNoteTextStyle { get; set; }
    public string? IdleNoteFontAttributes { get; set; }
    public string? IdleSubTextFontFamily { get; set; }
    public double? IdleSubTextFontSize { get; set; }
    public string? IdleSubTextTextStyle { get; set; }
    public string? IdleSubTextFontAttributes { get; set; }
    public string? IdleNoteImageUrl { get; set; }
}
