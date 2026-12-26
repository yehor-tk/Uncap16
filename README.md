# A16 Control

A small tray app for the **GIGABYTE GAMING A16 CVH** (i7-13620H, RTX 5060 Laptop) that replaces GiMATE: three modes, sensors, an in-game overlay, a charge limit, and no more CPU cut to 25 W under load.

On any other laptop, or without admin rights, it only shows sensors and changes nothing.

## Modes

| Mode | CPU | GPU | Fans |
|---|---|---|---|
| Power Saving | up to 30 W, about 20 W in long jobs on a warm laptop | up to 50 W | quiet |
| Balanced | up to 55 W, about 50 W in long jobs | 40 W while the CPU is busy, otherwise up to 55 W | moderate, full only when it gets hot |
| Full Power | slider, 25 to 55 W | slider, 30 to 70 W, clock +0 to +200 MHz | full |

Full Power needs the charger. On battery it becomes Balanced. Each power source remembers its own mode.

## Keys

| Keys | What they do |
|---|---|
| GiMATE key | opens or hides the window |
| Fn + F7 | next mode |
| Fn + GiMATE | overlay on or off |

They work on the laptop's own keyboard only. Fn + F9 stays the touchpad switch.

## Window

Each bar shows a reading and its limit together: the colored part is what is used now, the handle is the most that may be used. In Power Saving and Balanced a thin mark shows the limit of the mode. The battery handle sets where charging stops; all the way up means no limit.

Amber means too warm, red means the laptop has cut the CPU. The tray icon points to the mode and turns red during a cut. Colors follow the dark or light setting of Windows.

## Requirements

- Windows 11 and the NVIDIA driver
- [PawnIO](https://pawnio.eu) installed in its default folder. It is the signed driver the app uses for the CPU limit and the board sensor.

No GIGABYTE software is needed.

## Build, test, install

```
build.cmd       builds A16Control.exe with the compiler that comes with Windows
test.cmd        runs the simulator, the key test and the window test, changes nothing on the laptop
install.ps1     replaces the copy in C:\Program Files\A16 Control and restarts it (one admin prompt)
```

`install.ps1` updates an existing installation. For the first one, start `A16Control.exe` as administrator and turn on **Start with Windows** in Settings.

The previous version is kept as `A16Control.previous.exe`. Settings and logs are in `C:\ProgramData\A16 Control`.

## Files

| File | Content |
|---|---|
| `src/App.cs` | window with its settings page, program start |
| `src/Look.cs` | colors, fonts and the controls of the window |
| `src/Tray.cs` | tray icon and its menu |
| `src/Engine.cs` | the modes, the main loop, and putting everything back |
| `src/Control.cs` | when the 25 W rule goes off and on again |
| `src/Hardware.cs` | firmware, CPU limit, NVIDIA driver, battery |
| `src/Keys.cs` | the laptop's special keys |
| `src/Overlay.cs` | overlay, mode message, screen refresh rate |
| `src/Autostart.cs` | start with Windows |
| `tests/` | simulator of the laptop's cooling tables, key test, window test |
| `docs/25w-rule.md` | what causes the 25 W cut and how the app avoids it |
| `docs/keys.md` | what each special key sends |

## Safety

The app switches off one bit of the laptop's own temperature control while it is needed, and watches the temperatures itself during that time. It gives control back when it exits, on battery, when a sensor stops answering, or when it gets too hot. A second process puts everything back if the app crashes. Nothing is written permanently: no BIOS or firmware file is changed.

## Not tested yet

- Unplugging and running on battery
- Sleep and resume
- The overlay in games with BattlEye
- "100 % once" charging

## Third-party files

`IntelMSR.bin` and `LpcACPIEC.bin` are unmodified signed modules from [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules), LGPL-2.1-or-later.
