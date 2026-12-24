<p align="center">
  <img src="assets/gayray.jpg" width="120" alt="G6 by GAYRAY">
</p>

<h1 align="center">G6 by GAYRAY</h1>

<p align="center">
  <b>Button remapping &amp; macro software for the ATTACK SHARK G6 Tri-mode Gaming Mouse</b><br>
  Free · portable · Windows 10/11 · English / ไทย
</p>

<p align="center">
  <a href="https://github.com/Artimis2nd/G6-by-GAYRAY/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/Artimis2nd/G6-by-GAYRAY?label=download&amp;color=2ea44f"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

<p align="center">
  <a href="#english">English</a> · <a href="#ภาษาไทย">ภาษาไทย</a>
</p>

![G6 by GAYRAY main window](docs/screenshots/main-en.png)

---

## English

The **ATTACK SHARK G6** (wired + 2.4G + Bluetooth tri-mode gaming mouse) ships without driver software, so its buttons cannot be reprogrammed out of the box.
**G6 by GAYRAY** fills that gap: pick any of the 9 remappable inputs and give it a shortcut, a macro, a program to open, text to type, media keys and more.
It is a single portable `.exe` — no install into Windows, no internet, settings stay next to the program.

### Download

1. Open **[Releases](https://github.com/Artimis2nd/G6-by-GAYRAY/releases/latest)**
2. Download one of:
   - `G6byGAYRAY-<version>-Setup.exe` — unpacks into a folder you choose (optional desktop shortcut). No uninstaller, nothing registered with Windows.
   - `G6byGAYRAY-<version>-Portable.zip` — unzip anywhere and run `G6Tool.exe`.
3. Run it. If Windows shows *"Windows protected your PC"* (SmartScreen), click **More info → Run anyway** — the file is new and not code-signed yet.

Requirements: Windows 10 or 11 (uses .NET Framework 4.8, already part of Windows).

### Features

| | |
|---|---|
| **Remappable inputs** | Left · Right · Middle click · Side Forward · Side Backward · Wheel up · Wheel down · Browser (Web) button · Show Desktop button |
| **Actions** | Mouse clicks, double click, scroll · shortcut keys (press them, or type `Win+Shift+S`) · **Screenshot (Artimis-Snap)** · **Fix wrong layout / CapsLock & Thai typos (TH ↔ EN, smart segment)** · type text (any language) · open a program / file / website · play/pause, next/previous track, volume · show desktop · open browser · switch keyboard language · next profile · disable a button |
| **Built-in screenshot** | Includes **[Artimis-Snap](https://github.com/Artimis2nd/Artimis-Snap) v1.6** right inside `G6Tool.exe`: region & window capture (`Tab` or right-click to toggle), crosshair & magnifier, shapes, straight lines (`Shift` to snap), arrows, mosaic blur, translucent highlight box, Thai/English text, remembers last save folder across drives, and **middle-click (wheel press)** to copy & close immediately with one hand. Also available from the tray menu. |
| **Macros** | Steps: press keys · hold keys · release keys · type text · wait (ms). Play **once per press** (press again to stop) or **repeat while held** (release to stop, next hold starts from step 1). Held keys are released automatically if a macro stops early. *Stop all macros* from the tray icon. |
| **5 profiles** | Switch with buttons 1–5, from the tray, or with a mouse button set to *Next profile* (on-screen indicator). Copy one profile to others · Export / Import to a file. |
| **Per-program profile** | Profile 5 can change buttons per program, e.g. side buttons do Archicad commands only inside `ARCHICAD.exe`; every other program uses profile 5's defaults. |
| **Live feedback** | Press a button and it lights up on the mouse picture, with the action it ran. |
| **Mouse status** | Connection mode (USB cable / 2.4G / Bluetooth) · battery % over Bluetooth. |
| **Convenience** | Runs in the tray · start with Windows (optional) · one click turns all remapping off · Thai / English UI. |

<p>
  <img src="docs/screenshots/macro-en.png" width="49%" alt="Macro editor">
  <img src="docs/screenshots/per-program-en.png" width="49%" alt="Per-program buttons in profile 5">
</p>

### Good for

- **Design / CAD / graphics** (Archicad, Photoshop …) — put frequent commands on the side buttons, different ones per program.
- **Office work** — copy / paste / undo / screenshot / boilerplate text on one button.
- **Media** — control music and volume from the mouse.
- **Games** — hold-to-repeat macros and a profile per game (see limitations).
- **Several PCs** — carry the folder; settings travel with it.

### Limitations

- Not changeable (handled inside the mouse): DPI, Fire button, RGB lighting, polling rate, buttons 6 / 7 / 10.
- Windows does not say which mouse a click came from, so remapped left / right / middle / side buttons apply to **every** connected mouse.
- If the Show Desktop button is remapped, **Win+D typed on the keyboard** is remapped too; while the G6 by GAYRAY window is active, that button stays Win+D.
- Battery level is available over Bluetooth only (not 2.4G).
- Online games with anti-cheat may ignore synthetic input, and some games forbid macros — check the game's rules.

### Antivirus warnings

To remap buttons the program must watch mouse/keyboard input system-wide and send keys — the same Windows APIs that keyloggers use, so some antivirus products flag it heuristically.
G6 by GAYRAY **does not record what you type, writes no key logs and makes no network connections**. The full source is here to check, and every release lists SHA-256 hashes.
If your antivirus flags a release, please report it as a false positive to that vendor.

### Settings & removal

- Settings: `G6Tool.json` next to `G6Tool.exe` (move the folder = move the settings).
- *Start with Windows* adds an entry to the current user's Run key; untick it to remove.
- Remove: untick *Start with Windows* → tray icon → *Exit* → delete the folder.

### Build from source

Needs Visual Studio 2022 or Build Tools (C# compiler) and, for the setup, [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
powershell -ExecutionPolicy Bypass -File sync_snap.ps1 # pull latest Artimis-Snap.cs from sibling repo
powershell -ExecutionPolicy Bypass -File build.ps1     # bin\G6Tool.exe + self-test
powershell -ExecutionPolicy Bypass -File package.ps1   # dist\ Setup.exe + Portable.zip + SHA-256
```

Hardware notes (what each G6 button sends, per connection mode): [docs/HARDWARE.md](docs/HARDWARE.md)

---

## ภาษาไทย

**G6 by GAYRAY** คือโปรแกรมตั้งปุ่มและมาโครสำหรับเมาส์ **ATTACK SHARK G6 Tri-mode Gaming Mouse** (ต่อได้ทั้งสาย / 2.4G / Bluetooth)
ตัวเมาส์ไม่มีโปรแกรมไดรเวอร์มาให้ จึงเปลี่ยนการทำงานของปุ่มไม่ได้ โปรแกรมนี้ช่วยให้ตั้งปุ่มได้ตามต้องการ
เป็นไฟล์เดียวแบบพกพา ไม่ต้องติดตั้งลงวินโดว์ ไม่ใช้อินเทอร์เน็ต มีทั้งภาษาไทยและอังกฤษ

![หน้าโปรแกรมภาษาไทย](docs/screenshots/main-th.png)

### ดาวน์โหลด
1. เข้า **[Releases](https://github.com/Artimis2nd/G6-by-GAYRAY/releases/latest)**
2. เลือกโหลด `…-Setup.exe` (แตกไฟล์ลงโฟลเดอร์ที่เลือก) หรือ `…-Portable.zip` (แตก zip เอง)
3. ถ้าขึ้น "Windows protected your PC" ให้กด **More info → Run anyway** (ไฟล์ใหม่ ยังไม่มีลายเซ็นดิจิทัล)

### ทำอะไรได้
- **ตั้งได้ 9 ปุ่ม**: คลิกซ้าย / ขวา / กลาง, ปุ่มข้างหน้า-หลัง, หมุนลูกกลิ้งขึ้น-ลง, ปุ่ม Browser (Web), ปุ่ม Show Desktop
- **ให้ปุ่มทำ**: คลิกเมาส์, คีย์ลัด (กดจริงหรือพิมพ์เอง เช่น `Win+Shift+S`), **แคปหน้าจอ (Artimis-Snap)**, **แก้ข้อความพิมพ์ผิดภาษา / CapsLock และคำผิดภาษาไทยพื้นฐาน (แยกแก้เฉพาะช่วงที่ผิดภาษาได้, ปิด CapsLock และสลับภาษาให้ตรงแบบเงียบๆ ไม่มีป้ายบัง)**, พิมพ์ข้อความ (ภาษาไทยได้), เปิดโปรแกรม/ไฟล์/เว็บ, คุมเพลงและเสียง, แสดงเดสก์ท็อป, เปลี่ยนภาษาคีย์บอร์ด, สลับ profile, ปิดปุ่ม
- **แคปหน้าจอและแต่งภาพในตัว (Artimis-Snap v1.6)**: ผูกเข้ากับปุ่มเมาส์หรือเรียกจากถาดมุมขวาล่างได้ทันทีโดยไม่ต้องแยกไฟล์ `.exe` — ลากครอบพื้นที่ / แคปหน้าต่าง (`Tab` หรือคลิกขวาสลับโหมด), วาดกรอบ/เส้นตรง/ลูกศร/เบลอโมเสก/ไฮไลท์โปร่งแสง/พิมพ์ไทย-อังกฤษ, จดจำโฟลเดอร์เซฟล่าสุดข้ามไดร์ฟ และ **กดลูกกลิ้ง (คลิกกลาง)** เพื่อคัดลอกลงคลิปบอร์ดแล้วปิดทันทีด้วยเมาส์มือเดียว
- **มาโคร**: กดคีย์ / กดค้าง / ปล่อย / พิมพ์ข้อความ / รอ · เล่นแบบ **กด 1 ครั้ง** (กดซ้ำเพื่อหยุด) หรือ **กดค้างวนซ้ำ** (ปล่อยแล้วหยุด) · คีย์ที่ค้างอยู่จะถูกปล่อยให้เองเมื่อมาโครหยุด
- **5 Profile**: สลับจากปุ่มในหน้าต่าง ไอคอนในถาด หรือปุ่มบนเมาส์ · คัดลอก / Export / Import ได้
- **Profile 5 ตามโปรแกรม**: เช่น ใน Archicad ปุ่มข้างทำคำสั่งของ Archicad กลับมาโปรแกรมอื่นใช้ค่าปกติ
- **ไฟให้ดูทันที**: กดปุ่มแล้วปุ่มในรูปเมาส์สว่างขึ้น พร้อมบอกว่าทำอะไรไป
- **สถานะเมาส์**: ต่อแบบสาย / 2.4G / Bluetooth และแบต (เฉพาะ Bluetooth)

### เหมาะกับ
งานออกแบบ/CAD/กราฟิก · งานออฟฟิศ · ฟังเพลงดูหนัง · เล่นเกม · คนที่ใช้หลายเครื่อง

### ข้อจำกัด
- ปรับในโปรแกรมไม่ได้: DPI, ปุ่ม Fire, ไฟ RGB, polling rate, ปุ่ม 6 / 7 / 10 (ทำงานในตัวเมาส์)
- ปุ่มเมาส์ทั่วไปที่ตั้งไว้มีผลกับทุกเมาส์ที่ต่ออยู่
- ตั้งปุ่ม Show Desktop แล้ว การกด Win+D จากคีย์บอร์ดจะทำแบบเดียวกันด้วย
- แบตดูได้เฉพาะ Bluetooth
- เกมออนไลน์ที่มีระบบกันโกงอาจไม่รับมาโคร และบางเกมห้ามใช้มาโคร

### โปรแกรมสแกนไวรัสเตือน?
โปรแกรมต้องดักการกดปุ่มและส่งคีย์แทน ซึ่งคล้ายพฤติกรรมที่โปรแกรมสแกนไวรัสเฝ้าระวัง
G6 by GAYRAY **ไม่บันทึกสิ่งที่คุณพิมพ์ ไม่เก็บ log คีย์ และไม่เชื่อมต่ออินเทอร์เน็ต** ตรวจโค้ดได้ทั้งหมดใน repo นี้ และทุก release มีค่า SHA-256 ให้ตรวจไฟล์

### เลิกใช้
เอาติ๊ก "เปิดพร้อม Windows" ออก → คลิกขวาไอคอนในถาด → ออกจากโปรแกรม → ลบโฟลเดอร์ทิ้ง

---

## Credits & license

Made by **GAYRAY** · [MIT License](LICENSE)

*ATTACK SHARK is a trademark of its owner. G6 by GAYRAY is an independent project and is not affiliated with or endorsed by ATTACK SHARK.*
