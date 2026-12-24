# Cisco DX80 Control Center | v2.0.0

An independent MIT-licensed project to reuse an Android-based Cisco DX80 over HDMI and USB.

## What's new
- Native Windows multi-touch bridge via USB/ADB.
- Actual LED backlight brightness from Windows (10–100%), not a software tint.
- Short physical power press toggles only the display; long press retains native shutdown.
- Unified tray icon for brightness, touch pause/restart, screen on/off and optional startup.
- Original volume and microphone buttons remain unchanged.

## Quick start
1. Connect HDMI and a USB-A-to-USB-B data cable. Make the DX80 your only active Windows display.
2. Exit v1/older helpers. Extract the v2 release ZIP and double-click **Start DX80 Control Center.cmd**. Authorize USB debugging for your trusted PC if prompted.
3. Test touch; open the tray brightness slider and use **Re-arm link** if needed. This briefly opens Android's brightness dialog then returns to HDMI. Test the short power press.
4. Optionally run **Enable Startup.cmd** after testing. Disable v1 startup first.

## Notes
- Windows 10/11 x64, Android CP-DX80, exactly one authorized USB ADB device and one active display. No firmware flashing or root required on the tested device.
- The original working features were verified on one DX80; this portable v2 package was built and tested offline and has not been tested on a second unit.
- If a brightness change fails to verify, the previous setting is restored. Re-arm after an Android reboot or if the native brightness dialog was closed.
- Webcam/mic support is not included. USB debugging grants local access; use only your own trusted PC.
- Rollback: exit the tray controller (restores panel if off), run **Disable Startup.cmd** and return to v1 if desired. The v1 release remains available.
- Build from source on x64 Windows using **Build.cmd**, which runs device-free self-tests. Platform Tools download separately from Google.

[Releases and downloads](https://github.com/naniscode/cisco-dx80-windows-touch/releases)
