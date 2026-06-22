# ClipSync

Sync your clipboard between Android and Windows over your local Wi-Fi network. Copy something on your phone, paste it on your PC — and back again.

ClipSync has two parts:
- **Android app** — runs a lightweight TCP server in the background and watches your clipboard.
- **Windows tray app** — a small companion app that sits in your system tray and connects to your phone over LAN.

Both must be running and connected to the **same Wi-Fi network** to work — there's no cloud or internet relay involved, your clipboard data never leaves your local network.

## Download

Grab the latest release from the [Releases page](https://github.com/ugosima/clipsync/releases/latest):

- **Android:** `Clipsync.apk`
- **Windows:** `ClipSyncTray.exe`

## Installation

### Android

1. Download `Clipsync.apk` to your phone.
2. Tap the file to install. Since it's not from the Play Store, you'll need to allow installs from this source — Android will prompt you with a button to do this if it's not already enabled.
3. Open the app and grant any permissions it asks for (clipboard access, local network/Wi-Fi).

### Windows

1. Download `ClipSyncTray.exe`.
2. Run it. Windows SmartScreen will likely show a **"Windows protected your PC"** warning, since this is a small independent app without a paid code-signing certificate. Click **More info → Run anyway** to proceed.
3. The app will appear as an icon in your system tray.

## Connecting the two

The Android app runs the server and displays its own IP address — you'll enter that into the Windows app:

1. On your phone, open ClipSync and either turn on your phone's **Wi-Fi hotspot** (with your PC connected to it) or make sure both devices are on the **same Wi-Fi network**.
2. The Android app will display its local IP address on-screen (something like `192.168.x.x`).
3. On Windows, open the ClipSync tray app and enter that IP address into the connection field.
4. Once connected, copying text on either device should make it available to paste on the other.

> If the connection fails, double-check both devices are on the same network/hotspot and that your firewall isn't blocking local device-to-device traffic.

> **Note:** auto-discovery (so you don't have to type the IP manually) is on the roadmap for a future release.

## Building from source

This repo contains the full source for both apps.

**Android** (`/android`)
- Open the `android` folder in Android Studio.
- Standard Gradle build — `./gradlew assembleRelease` produces a release APK, or just run the app from Android Studio onto a connected device/emulator.

**Windows** (`/windows`)
- Requires the [.NET SDK](https://dotnet.microsoft.com/download).
- Build a self-contained executable:
  ```
  dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
  ```
- Output lands in `bin/Release/net8.0-windows/win-x64/publish/`.

## Notes

- This is an independent, personal project — not affiliated with Microsoft or Google.
- Your clipboard data is transmitted only over your local network between your two devices; nothing is sent externally.
- Issues and pull requests welcome.

## License

MIT — see [LICENSE](LICENSE) for details.
