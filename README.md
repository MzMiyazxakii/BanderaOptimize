# BanderaOptimize

A lightweight Windows 10/11 WPF utility for foreground-game process scheduling and optional Discord priority profiles.

## Build

- .NET 8 SDK
- Windows 10/11 (WPF desktop)
- Build: `dotnet publish BanderaOptimize.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`

GitHub Actions builds a self-contained Windows x64 ZIP on every push to `main`. Download it from the latest successful workflow run's **Artifacts** section.

## What it changes

- Selected game: sets process priority to **High**, never **Realtime**.
- Other non-excluded user processes: sets priority to **Below Normal** and enables Windows EcoQoS where supported.
- Excluded processes: left unchanged.
- Discord: separate presets for Normal, Below Normal, or Idle process priority. The Discord code deliberately does not apply process-wide EcoQoS, because audio/video and screen-capture work can be sensitive to scheduling delays.
- On disable or normal application exit, the tool restores captured process priorities and any EcoQoS state it could query.

The optimizer polls every five seconds. It avoids a protected list of Windows, shell, audio, Bluetooth, security, and device-host processes. Some processes may deny access; those are skipped.

## Important limitations

The displayed Discord percentages are **profile strength presets**, not literal CPU quotas. Windows process priority is a scheduling hint, not a hard CPU cap. Applying a hard cap to an already-running Chromium/Electron process tree can interfere with child processes, audio, video encoding, and screen capture. This version intentionally does not claim to enforce a numeric CPU percentage.

No generic Windows service, Bluetooth service, microphone, audio endpoint, network stack, or driver is disabled. The app does not change registry power plans or global Windows performance settings.

For Discord screen-share troubleshooting, Discord's own guidance recommends testing hardware acceleration off when streams lag and lowering stream resolution/frame rate if necessary. These are user-controlled Discord settings and are not changed silently by this app:
- https://support.discord.com/hc/en-us/articles/33030151293079-Discord-Voice-Video-Streaming-Guide
- https://support.discord.com/hc/en-us/articles/9410427556375--Windows-Capturing-Application-Window-for-Screen-Share-and-Go-Live

## Safety

Use the 25–50% Discord presets while speaking or streaming. The 100% preset maps to Windows Idle priority and can make Discord noticeably unresponsive under load. High priority for a game can also starve lower-priority work if the game is CPU-bound; turn optimization off if input/audio responsiveness worsens.

This is an initial build. Test on your Windows setup before relying on it during competitive play.