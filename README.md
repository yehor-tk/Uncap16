# A16 Control

A small tray app for the **GIGABYTE GAMING A16 CVH** (i7-13620H, RTX 5060 Laptop) that stops the CPU from being cut to 25 W under load. It also replaces GiMATE: three modes, sensors, an in-game overlay, a charge limit and GPU switching.

> [!WARNING]
> **Use this app at your own risk.** It changes power limits, fan control and GPU settings, and it switches off part of the laptop's own temperature protection while it is needed. This can cause crashes, lost data, overheating or damaged hardware, and it may affect your warranty. The app comes without any warranty, and the author is not responsible for any damage.
>
> It was made and tested on one laptop model only. On any other laptop, or without admin rights, it is designed to only show sensors and change nothing.
>
> This is an unofficial project, not connected to GIGABYTE, Intel or NVIDIA.

## The problem

In games and long jobs the CPU of this laptop suddenly drops to 25 W. Its clock falls to about 2.6 to 3.1 GHz, although the CPU itself is not too hot.

The cause is a temperature table in the firmware of the laptop's embedded controller (EC), the small chip that runs the fans. It cuts the CPU when either of these gets warm:

- the GPU, at 76 to 78 °C
- a sensor on the mainboard, at 62 to 64 °C

Both are easily reached in a game. The EC sends the limit to the CPU over a separate line, so ThrottleStop and Intel XTU neither show nor remove it. BIOS FB03 and FB06 contain the same tables.

## How the app fixes it

1. It clears one bit in the EC, which pauses the temperature table. If the CPU has already been cut, the app first makes the EC forget the stored cut.
2. While the table is paused, the app watches the CPU, GPU, GPU memory and mainboard temperatures itself. When something gets too warm, it lowers the CPU limit in small steps instead of dropping straight to 25 W. In Full Power the fans run at full speed.
3. If it still gets too hot, a sensor stops answering, the charger is unplugged or the app exits, the laptop's own protection is switched on again. A second process does the same if the app crashes.

In Full Power the test laptop held 45 W on the CPU and 70 W on the GPU together. Full Power keeps the pause on all the time, Balanced only when it is needed, and Power Saving does not use it.

The fix is not permanent: no BIOS or firmware file is changed. Only the [GPU mode](#gpu) is stored by the laptop as a BIOS setting, like in GiMATE. The measurements and details are in [docs/25w-rule.md](docs/25w-rule.md).

## Third-party software

| Component | Used for | Included here | License |
|---|---|---|---|
| [PawnIO](https://pawnio.eu) by namazso | signed driver for access to the CPU limit and the EC | no, install it yourself | [GPL-2.0-or-later with an exception](https://github.com/namazso/PawnIO) |
| [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules) by namazso | `IntelMSR.bin` and `LpcACPIEC.bin`, unmodified signed modules | yes | [LGPL-2.1-or-later](licenses/LGPL-2.1.txt) |
| NVIDIA driver (NVML and NVAPI) | GPU sensors, power and clock | no, comes with the driver | NVIDIA's own |

Everything else uses only what comes with Windows and the laptop's firmware. No GIGABYTE software is needed.

<!-- Support section: add the page address, then remove these comment marks.
## Support

The app is free. If it helped you, you can [support it on Ko-fi](https://ko-fi.com/YOUR_NAME).
-->

## Modes

| Mode | CPU | GPU | Fans |
|---|---|---|---|
| Power Saving | up to 30 W, about 20 W in long jobs on a warm laptop | up to 50 W | quiet |
| Balanced | up to 55 W, about 50 W in long jobs | 40 W while the CPU is busy, otherwise up to 55 W | moderate, full only when it gets hot |
| Full Power | slider, 25 to 55 W | slider, 30 to 70 W, clock +0 to +200 MHz | full |

Full Power needs the charger. On battery it becomes Balanced. Each power source remembers its own mode.

## GPU

In Settings. iGPU is the Intel graphics inside the CPU, dGPU the NVIDIA card:

| GPU mode | What it does |
|---|---|
| Hybrid | The iGPU shows the picture, the dGPU works when needed |
| iGPU only | The dGPU has no power. Takes a few seconds. A screen on the HDMI port goes dark |
| dGPU only | the laptop screen runs on the dGPU directly. Changes at the next restart, also on the way back |

**iGPU only on battery** belongs to Hybrid: it turns the dGPU off while unplugged and on again with the charger. It waits until no external screen is connected to the dGPU, no full-screen game is in front, and the GPU has been below 20 W for 10 seconds.

The dGPU is never turned off while it drives the only screen that is on.

The laptop remembers "off" over a restart. Exit turns the dGPU on again; if the app ever crashed while it was off, start the app and choose Hybrid.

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
- [PawnIO](https://pawnio.eu) installed in its default folder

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
| `src/Control.cs` | when the 25 W rule and the NVIDIA GPU go off and on again |
| `src/Hardware.cs` | firmware, CPU limit, NVIDIA driver, battery |
| `src/Keys.cs` | the laptop's special keys |
| `src/Overlay.cs` | overlay, mode message, screen refresh rate |
| `src/Autostart.cs` | start with Windows |
| `tests/` | simulator of the laptop's cooling tables, key test, window test |
| `docs/25w-rule.md` | what causes the 25 W cut and how the app avoids it |
| `docs/keys.md` | what each special key sends |
| `docs/gpu-modes.md` | how the GPU modes work and what must not be done |

## Not tested yet

- "iGPU only on battery" and "dGPU only"
- Unplugging and running on battery
- Sleep and resume
- The overlay in games with BattlEye
- "100 % once" charging

## License

The code of A16 Control is under the [MIT license](LICENSE). The two PawnIO modules, `IntelMSR.bin` and `LpcACPIEC.bin`, are not part of that: they are copyright namazso and under the [LGPL 2.1 or later](licenses/LGPL-2.1.txt). Their source code is at [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules).
