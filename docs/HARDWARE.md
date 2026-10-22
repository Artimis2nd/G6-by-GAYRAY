# ATTACK SHARK G6 — what the mouse sends to Windows

Notes measured on an ATTACK SHARK G6 Tri-mode Gaming Mouse (wired + 2.4G + Bluetooth 5.2) while writing G6 by GAYRAY.
Useful if you want to build your own tool for this mouse.

## How the mouse shows up, per connection mode

| Mode | Device | HID collections |
|---|---|---|
| USB cable | USB `VID 1D57 / PID 130F`, name "2.4G Wireless Optical Mouse" | interface 0: mouse, consumer control, system control · interface 1: keyboard · no vendor-specific channel |
| 2.4G dongle | USB `VID 3151 / PID 3020` (YICHIP), name "Wireless Device" | interface 0: keyboard · interface 1: mouse (report 1), system (report 2), consumer (report 3), vendor page `0xFF00` usage `0x0E` (in/out report `0xBA`, 32 bytes, no feature reports) |
| Bluetooth LE | name "G6", `VID 0x1235 / PID 0xAA22` | mouse (report 1), keyboard (report 2), consumer (report 3), system (report 4) · Battery Service `0x180F` |

## What each button sends

| Button | Signal |
|---|---|
| Left / Right / Middle, wheel | standard mouse buttons, wheel ±120 |
| Side Backward / Forward | XBUTTON1 / XBUTTON2 |
| Fire | rapid left clicks — indistinguishable from left click |
| Show Desktop | a keyboard burst from the mouse: Left Win down, D, Left Win up (Win+D) |
| Browser (Web) | consumer usage `0x0223` (AC Home) → Windows `APPCOMMAND_BROWSER_HOME`; not visible to low-level hooks, only to Raw Input |
| DPI, RGB | nothing is sent (not even on the vendor channel) — handled by the firmware |

So DPI, lighting, polling rate and the Fire button cannot be changed or read from Windows.

## Battery

- **Bluetooth:** Battery Level characteristic `0x2A19` (Read, Notify). G6 by GAYRAY subscribes to notifications; a direct read can fail with ATT error `0x0A`.
- **2.4G:** no battery report found; the vendor channel would need output report `0xBA` in an unknown format.

## Vendor software

The maker's product page states that this mouse has no driver software and its buttons cannot be programmed — the reason this project exists.
