# ClipSync — Windows tray app

The Windows half of ClipSync. Sits quietly in the system tray, connects to
your phone over the hotspot, and keeps the Windows clipboard in sync.

## How it works

- **The phone is the TCP server**, since it has the stable, known hotspot
  gateway IP. This app is the **client** — it connects out to the phone.
- A hidden native window hooks `WM_CLIPBOARDUPDATE`, the Windows message
  that fires the instant the clipboard changes, from any app. No polling.
- When your Windows clipboard changes, the content is sent to the phone.
  When the phone sends content back, it's written into the Windows
  clipboard.
- An echo guard (mirroring the same logic on the Android side) prevents
  infinite loops — a write that came from the phone won't get immediately
  re-sent back to the phone.
- Auto-reconnects every 3 seconds if the phone isn't reachable, so it
  recovers automatically whether you start the laptop app before or after
  connecting to the hotspot.

## Requirements

- Windows 10/11
- .NET 8 Desktop Runtime (or build with the .NET 8 SDK installed — Visual
  Studio 2022 17.8+ handles this automatically)

## Building

Open `ClipSyncTray.csproj` in Visual Studio (2022, 17.8 or later — needs
.NET 8 SDK support) and build, or from a command prompt with the .NET SDK
installed:

```
dotnet build -c Release
```

To produce a single self-contained .exe that doesn't require the .NET
runtime to be pre-installed on the target machine:

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## First run

1. Launch `ClipSyncTray.exe`. It has no main window — look for the icon in
   your system tray (you may need to click the "show hidden icons" arrow).
2. Right-click the tray icon -> Settings... and enter the phone's IP
   address and port shown in the ClipSync Android app (default
   192.168.43.1:58901).
3. Connect your laptop's Wi-Fi to the phone's hotspot.
4. The tray icon tooltip will show "Connected" once the link is up. You'll
   also get a brief notification balloon.
5. Copy something on either device — it should now show up on the other.

## Tray menu

- Status — shows current connection state (read-only).
- Reconnect now — force a fresh connection attempt (useful if the
  phone's IP changed, or after toggling the hotspot).
- Settings... — change the phone's IP/port. Saved to
  %APPDATA%\ClipSyncTray\settings.json and reused on next launch.
- Start with Windows — toggle to launch ClipSync automatically when you
  log in. Uses the standard per-user Run registry key, no admin rights
  needed. If you move the app to a different folder, untick and re-tick
  this to refresh the stored path.
- Open log file — opens the debug log for troubleshooting.
- Exit — fully quits the app and closes the connection.

## Known caveats

- Only plain text is synced — no images, files, or rich formatting.
  That's intentional scope for v1; the Android app only sends plain text
  too.
- One phone at a time. If you want to pair with a different phone,
  just update the IP in Settings.
- If the hotspot's IP changes (some routers/phones reassign IPs across
  sessions), you'll need to update it in Settings and hit Reconnect. The
  Android app's main screen always shows its current IP.
