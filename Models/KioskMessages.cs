namespace PunchKioskMobile.Models;

public sealed record PunchesSyncedMessage;
public sealed record ServerSettingsChangedMessage;
public sealed record KioskIdleNoteSettingsChangedMessage(KioskSettings Settings);
public sealed record PhotoCapturedMessage(string Path);
