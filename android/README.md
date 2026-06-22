# ClipSync — Android side

Background clipboard sync between this phone and a Windows laptop, over the
phone's mobile hotspot. No internet, no cloud — pure local TCP socket.

## How it works

- The **phone runs a TCP server** (port `58901`) inside a foreground service.
  The phone is the server because, when it's hosting the hotspot, it has the
  stable/known gateway IP — the laptop just connects to that fixed address.
- An **Accessibility Service** watches the clipboard in the background. This
  is required because Android 10+ blocks clipboard reads from apps that
  aren't the focused app — without it, sync would only work while ClipSync
  itself is on screen.
- When you copy text on the phone, the accessibility service picks it up and
  sends it to the connected laptop. When the laptop sends content back, the
  foreground service writes it into the Android clipboard.
- An "echo guard" prevents infinite loops — a write that came from the
  laptop won't get immediately re-sent back to the laptop.

## One-time setup

1. Build and install the APK (sideload — this isn't going on the Play Store,
   so there's no review process to worry about).
2. Open the app, tap **"Start ClipSync"**. You'll see a persistent
   notification — this is required by Android for any service that keeps
   running in the background.
3. Tap **"Enable background clipboard access"**. This opens
   Settings → Accessibility. Find **ClipSync** in the list and turn it on.
   Android requires this to be a manual step — it can't be enabled silently
   by the app itself.
4. Note the IP address shown on the main screen (e.g. `192.168.43.1:58901`).
   You'll enter this into the Windows tray app.

## Known caveats

- **Hotspot interface naming isn't 100% standardized across OEMs.** The app
  tries to detect the right IP automatically by looking for interfaces named
  `ap*` or `wlan*`, but if that fails it falls back to the common Android
  default `192.168.43.1`. Some Samsung devices use `192.168.137.1` instead.
  If the laptop can't connect, double check the actual IP in your phone's
  hotspot settings.
- **Only one laptop can be connected at a time** — the server replaces the
  old connection if a new client connects.
- This relies on the Accessibility API for background clipboard reads, which
  is the same mechanism legitimate accessibility tools (and, less
  flatteringly, some shady "monitoring" apps) use. That's fine for your own
  sideloaded personal app, but it's why this would face friction if you ever
  tried to publish it to the Play Store.

## Next step

Once this is installed and the accessibility service is enabled, the
Windows tray app (separate project) connects to the IP/port shown here and
handles its side of the sync.
