# Punch Kiosk Mobile

A .NET MAUI employee attendance kiosk for Android and Windows, connected to PunchServer. Employees enter their ID on the on-screen keypad to record attendance, with optional camera photos and personalized success messages.

## Features

- Local SQLite storage for employees and punch records, with background synchronization.
- Employee list with search, active status, birthdays, and active-note indicators.
- Birthday greetings, celebration animation, and birthday audio.
- Employee notes with validity dates, highlighted success messages, and notification audio.
- Configurable idle screen with text, colors, fonts, images, and animated GIFs.
- Cached idle-note settings and local saves when the server cannot accept updates.
- Password-protected flyout menu with automatic relocking.
- Stable kiosk device ID, configurable device name, and server heartbeat.
- Android front, back, and external USB camera selection.
- USB camera rotation, mirroring, offline placeholder, and reconnect recovery.
- Android home/launcher support and animated startup logo.

## Requirements

- .NET 8 SDK. `global.json` selects SDK `8.0.410` with `latestFeature` roll-forward.
- .NET MAUI workloads; Visual Studio with .NET MAUI development support is an option.
- Android SDK 34 and the Android build tools required by the MAUI workload.
- Windows development tools and SDK for the Windows target.
- A reachable PunchServer for synchronization and heartbeat reporting.

The project targets `net8.0-android34.0` and, on a Windows build machine, `net8.0-windows10.0.19041.0`. The configured minimum Android API is 21; the minimum Windows version is build 17763.

Direct USB camera access has additional requirements: Android API 24 or later, a 64-bit app process, USB host/OTG support, and a compatible UVC webcam. Compatibility depends on both the webcam and the device's USB implementation.

## Get Started

```powershell
git clone https://github.com/Giochxa/PunchKioskMobile.git
cd PunchKioskMobile
dotnet workload restore
dotnet restore
```

Open `PunchKioskMobile.sln` in Visual Studio, select the Android or Windows target, and run the app.

In **Sync Settings**, configure:

- **Server URL:** the PunchServer base URL, including its port when needed. Do not append `/api/employees`.
- **Sync Interval:** employee, punch, and idle-note synchronization interval in minutes.
- **Idle Note display inactivity time:** minutes before the idle screen appears; fractional values are supported.
- **Kiosk Device Name:** a friendly name for heartbeat reporting; an empty name falls back to the stable device ID.
- **Punch camera:** Front (selfie), Back, or External (USB) on Android.
- **USB camera rotation** and **Mirror USB camera:** available when External (USB) is selected.
- **Flyout Password** and **Relock Time:** access control for the settings menu.

Tap **Save**, then return to the punch screen to use the camera settings. The initial flyout password is `1234`; change it before deployment.

## PunchServer Integration

Requests use the base URL configured in Sync Settings.

| Endpoint | Purpose |
| --- | --- |
| `GET /api/Employees` | Download employee records. |
| `POST /api/punches` | Upload punch records. |
| `GET /api/kiosk/settings` | Download idle-screen settings. |
| `POST /api/kiosk/heartbeat` | Report kiosk identity, version, current page, and last error. |

Heartbeat reporting starts when the app starts and normally repeats every 30 seconds. The Connected/Offline indicator uses heartbeat results.

Employee records support `birthDate`, `kioskNote`, `kioskNoteValidFrom`, and `kioskNoteValidTo` in addition to identity and active-status fields. See [Employee.cs](Models/Employee.cs) for the current model.

Idle-screen settings support note and subtext content, background and text colors, font families, sizes and attributes, and `idleNoteImageUrl`. Images can use server-relative paths, absolute URLs, or supported base64 data URLs. See [KioskSettings.cs](Models/KioskSettings.cs).

The **Kiosk Note** editor attempts to save settings to the server, with a local-save fallback if server updates fail. A later successful settings sync can replace the local values with server settings. Tapping the idle screen dismisses it and returns to punching.

## USB Camera Setup

1. Connect a UVC webcam through a USB host/OTG connection.
2. Select **External (USB)** in Sync Settings and tap **Save**.
3. Grant camera and USB-device access when Android requests it.
4. Return to the punch screen and adjust rotation or mirroring if needed.

Rotation and mirror settings apply to both the USB preview and captured photos. The app monitors USB device changes while the punch page is active. Disconnecting the webcam shows a camera-offline placeholder; reconnecting starts a new preview. Stale USB frames are not used for punch-photo capture.

Another camera app can take ownership of the webcam. Close that app before using the camera in Punch Kiosk, and review Android's default USB-app selection if another app opens automatically.

The direct UVC preview was verified with a Lenovo USB webcam during development. Physical unplug/replug testing of the reconnect feature is still pending; validate it on the intended deployment hardware.

## Build

Android Debug:

```powershell
dotnet build .\PunchKioskMobile.csproj -f net8.0-android34.0 -c Debug
```

Android Release APK:

```powershell
dotnet build .\PunchKioskMobile.csproj -f net8.0-android34.0 -c Release
```

Android build output is placed under `bin\<Configuration>\net8.0-android34.0\`. Release is configured for APK output; production signing requires your own signing configuration.

Windows, from a Windows development machine:

```powershell
dotnet build .\PunchKioskMobile.csproj -f net8.0-windows10.0.19041.0 -c Release
```

## Private Android Signing

The project optionally imports `Signing.Local.props` from the project root. Keep signing credentials there, not in the tracked project file. For a new signing setup, create that local file with your own values:

```xml
<Project>
  <PropertyGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'android'">
    <AndroidKeyStore>true</AndroidKeyStore>
    <AndroidSigningKeyStore>punchkiosk.keystore</AndroidSigningKeyStore>
    <AndroidSigningKeyAlias>your-key-alias</AndroidSigningKeyAlias>
    <AndroidSigningKeyPass>YOUR_KEY_PASSWORD</AndroidSigningKeyPass>
    <AndroidSigningStorePass>YOUR_STORE_PASSWORD</AndroidSigningStorePass>
  </PropertyGroup>
</Project>
```

`Signing.Local.props`, keystores, build output, and IDE-specific files are excluded by `.gitignore`. Preserve existing signing files and back them up securely: updates to an installed app need its original signing key. Never commit real signing credentials or private keys.

## Project Layout

| Directory | Contents |
| --- | --- |
| `Config` | Saved application settings and API endpoint configuration. |
| `Data` | SQLite database access and repositories. |
| `Models` | Employee, punch, heartbeat, and idle-screen models. |
| `Services` | API access, synchronization, heartbeat, camera, audio, and local settings storage. |
| `ViewModels` | Screen state and commands. |
| `Views` | Kiosk pages and shared controls. |
| `Platforms` | Android, Windows, and other platform-specific files; only Android and Windows are currently targeted. |
| `Resources` | Icons, fonts, images, animations, and sounds. |

## Third-Party Camera Library

The Android USB integration includes the UVCCamera `0.0.13` AAR and its license notices. See [the camera library notes](Platforms/Android/Libraries/README.md), [Apache license](Platforms/Android/Libraries/UvcCamera.LICENSE.txt), and [native component notices](Platforms/Android/Libraries/UvcCamera.Native.NOTICES.txt).
