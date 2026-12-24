# Cisco DX80 Touch for Windows

> **New: [Control Center v2.0.0](https://github.com/naniscode/cisco-dx80-windows-touch/releases/tag/v2.0.0)** adds physical backlight brightness, screen-only power toggle and a unified tray controller. [V2 setup and source](v2/README.md). The instructions below are for the original v1 touch-only release.

Use the Android-based Cisco DX80 as a real touchscreen for Windows over HDMI, with a USB data cable. An independent, unofficial community project.

<img width="445" height="315" alt="image" src="https://github.com/user-attachments/assets/4c50afc3-9f50-4ff7-b3c0-502c174a1f6d" />

## Quick start (Windows 10/11)
1. Connect HDMI and USB-A to USB-B (printer-style data cable) from PC to DX80. Select HDMI and make DX80 the only active Windows display.
2. Download the release ZIP, extract everything into a permanent folder, then double-click **Start DX80 Touch.cmd**. Google's official Android Platform Tools download automatically. If the DX80 asks to authorize USB debugging, approve only your trusted PC and run setup again.
3. Test touch. Right-click the tray icon to pause, restart or exit. Optionally run **Enable Startup.cmd** to start at sign-in.

## Requirements and troubleshooting
- Cisco CP-DX80 running Android firmware with USB ADB enabled and HDMI touch-forwarding device (hidg_mtfwd).
- 64-bit Windows 10 or 11, one active display, and exactly one attached USB ADB device.
- If ADB cannot find the monitor, check the USB data cable, USB debugging authorization, and Device Manager for the ADB device. Disconnect other USB debugging devices. Do not replace unrelated USB drivers.
- Windows may warn about unsigned community binaries. Inspect the included source or build it yourself rather than disabling security protections.
- Multiple monitors are intentionally unsupported; make DX80 the only active display.
- The original bridge was verified on one DX80. This portable package has not been independently hardware-tested on another unit.

## Security and privacy
USB debugging grants powerful local access to the DX80. Use it only with a trusted PC. No firmware flashing, root or administrator access is required on the tested configuration. Reads HDMI-forwarder touch events and injects Windows touch locally; coordinates are neither saved nor transmitted over the internet. Setup downloads ADB from Google's official HTTPS endpoint. The bridge refuses other monitor models. No microphone, camera, brightness or power controls included.

## Uninstall
Exit via the tray menu, run **Disable Startup.cmd** if you enabled startup, then delete the extracted folder. Optionally revoke the PC's USB debugging authorization.

## Build
Source and custom tray icon are included. Run **Build.cmd** on 64-bit Windows with .NET Framework 4.x; the build runs the worker's device-free self-test. Android SDK Platform Tools (ADB) are downloaded separately, under Google's own terms: https://developer.android.com/tools/releases/platform-tools

MIT-licensed original project. Not affiliated with Cisco, Google, or Microsoft.
