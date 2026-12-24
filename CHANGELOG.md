# Changelog

## 1.3.0 — 2026-12-24

- Added **Fix wrong layout / CapsLock** (`แก้ข้อความพิมพ์ผิดภาษา / CapsLock`) button action:
  - Automatically detects and fixes Thai typed in English (`EN → ไทย`), Thai typed in English with CapsLock on (`EN+CapsLock → ไทย`), English typed in Thai (`ไทย → EN`), Thai typed with CapsLock on (`CapsLock → ไทย`), and inverted English CapsLock (`hELLO wORLD → Hello World`)
  - Works on selected text, or selects the entire input field (`Ctrl+A`) automatically if nothing is highlighted
  - Automatically turns off CapsLock if left on and switches the keyboard layout to match the fixed text, with a brief on-screen toast summary

## 1.2.0 — 2026-12-24

- Upgraded built-in **Artimis-Snap** to **v1.6**:
  - Added **Line** tool (`เส้นตรง`) — draws straight lines in the selected color/stroke width (hold `Shift` to snap to 0°/45°/90°)
  - Added **Highlight** tool (`ไฮไลท์กรอบโปร่งแสง`) — draws a semi-transparent colored rectangle overlay to emphasize areas while keeping content underneath visible
  - Remembers the last save folder across sessions and drives (`%LocalAppData%\Artimis-Snap\last_save_dir.txt`), and **Open Captures folder** in the tray menu opens that folder as well
- Fixed bug where launching at Windows startup (`--tray`) could leave the main window off-screen when opened later (visible on the taskbar but not on the monitor)

## 1.1.0 — 2026-12-07

- Built-in **Artimis-Snap v1.5** screenshot & annotation tool inside `G6Tool.exe` — assign **Screenshot (Artimis-Snap)** directly to any mouse button without a separate `.exe`
- Automatically pauses G6 mouse remapping while the capture overlay is open so left-drag, right-click mode toggle, and middle-click quick copy work normally
- Added **Screenshot (Artimis-Snap)** and **Open Captures folder** shortcuts to the System Tray menu
- Added `sync_snap.ps1` to pull future Artimis-Snap updates directly into G6

## 1.0.0 — 2026-10-22
First public release.

- Remap 9 inputs of the ATTACK SHARK G6: left / right / middle click, side forward / backward, wheel up / down, Browser (Web) button, Show Desktop button
- Actions: clicks, scroll, shortcut keys (captured or typed), type text, open program / file / website, media and volume keys, show desktop, browser, keyboard language, next profile, disable
- Macros: press / hold / release keys, type text, wait · once per press or repeat while held · held keys released on stop · stop all from the tray
- 5 profiles · copy, export, import · profile 5 can change buttons per program
- Connection mode and Bluetooth battery level
- Thai / English user interface
- Portable: single exe, settings next to it · optional setup that only unpacks files
