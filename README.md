# Uncap16

A small tray app for the **GIGABYTE GAMING A16 CVH** (i7-13620H, RTX 5060 Laptop) that stops the CPU from being cut to 25 W under load. It also replaces GiMATE: three modes, sensors, an in-game overlay, a charge limit and GPU switching.

> [!WARNING]
> **Use this app at your own risk.** It changes power limits, fan control and GPU settings, and it switches off part of the laptop's own temperature protection while it is needed. This can cause crashes, lost data, overheating or damaged hardware, and it may affect your warranty. You decide whether to use it, and you alone are responsible for your laptop and your data. The app comes without any warranty, and as far as the law allows, the author is not liable for any damage.
>
> The limits were tested on one laptop. Yours may run hotter, even if it is the same model.
>
> This is an unofficial project, not connected to GIGABYTE, Intel or NVIDIA.

## Before you use it

The app lets the laptop work harder for longer, so its cooling has to be in good condition:

- Clean the fans and vents, and do not block the vents.
- Back up your data.
- Start with Balanced and watch the temperatures. If they get high quickly, or the laptop crashes, stop using the app.
- Recommended, above all for an older or hot laptop: have the thermal paste, pads and putty checked and renewed by a repair shop. Opening the laptop can damage it and may affect the warranty, and pads of the wrong thickness make cooling worse. Fresh paste does not make the app risk-free.

At the first start the app asks you to accept the risk. Until you do, it only shows sensors.

## The problem and the fix

In games and long jobs the CPU suddenly drops to 25 W and about 2.6 to 3.1 GHz, although it is not too hot itself. The laptop's embedded controller (EC) does this when the GPU reaches 76 to 78 °C or a mainboard sensor 62 to 64 °C. ThrottleStop and Intel XTU neither show nor remove this limit.

The app pauses that rule and watches the temperatures itself. When something gets too warm, it lowers the CPU limit in small steps. If that is not enough, a sensor fails, the charger is unplugged or the app exits or crashes, the laptop's own protection goes back on.

The test laptop then held 45 W on the CPU and 70 W on the GPU together. No BIOS or firmware file is changed. Details and measurements: [docs/25w-rule.md](docs/25w-rule.md).

## Install

You need Windows 11, the NVIDIA driver and [PawnIO](https://pawnio.eu) in its default folder.

1. Run `build.cmd`. It uses the compiler that comes with Windows.
2. Start `Uncap16.exe` as administrator, with the two `.bin` files next to it.
3. Turn on **Start with Windows** in Settings.

To update an installed copy, also one that is still called A16 Control, run `build.cmd`, then `install.ps1`. `test.cmd` runs the tests and changes nothing on the laptop. Settings and logs are in `C:\ProgramData\Uncap16`.

## Modes

| Mode | CPU | GPU | Fans |
|---|---|---|---|
| Power Saving | up to 30 W | up to 50 W | quiet |
| Balanced | up to 55 W | 40 W while the CPU is busy, otherwise up to 55 W | moderate, full only when it gets hot |
| Full Power | 25 to 55 W, you choose | 30 to 70 W, clock +0 to +200 MHz, you choose | full |

Full Power needs the charger; on battery it becomes Balanced. Each power source remembers its own mode.

| Keys | What they do |
|---|---|
| GiMATE key | opens or hides the window |
| Fn + F7 | next mode |
| Fn + GiMATE | overlay on or off |

## GPU

The iGPU is the Intel graphics inside the CPU, the dGPU the NVIDIA card. Choose in Settings:

| GPU mode | What it does |
|---|---|
| Hybrid | The dGPU works when needed |
| iGPU only | The dGPU has no power. A screen on the HDMI port goes dark |
| dGPU only | The laptop screen runs on the dGPU. Changes at the next restart, also on the way back |

**iGPU only on battery** turns the dGPU off in Hybrid while unplugged. It waits until the dGPU is idle and no external screen uses it.

"Off" survives a restart, and Exit turns the dGPU on again. If the app crashed while it was off, start the app and choose Hybrid.

## Other A16 models

Any other laptop only gets sensors; the app changes nothing there. If you have another GAMING A16, you can help: start the app as administrator, press **Report** in Settings, read the file and attach it to an [issue](https://github.com/yehor-tk/Uncap16/issues).

The report only reads. It contains no serial numbers, user name or computer name, and nothing is sent by itself. If the window does not start, use `Uncap16.exe --report C:\report.txt`.

## Not tested yet

- "iGPU only on battery" and "dGPU only"
- Unplugging and running on battery, sleep and resume
- The overlay in games with BattlEye
- "100 % once" charging
- The report on other laptops

## Support

The app is free. If it helped you, you can [support me on Donatello](https://donatello.to/YehorTK).

## License

The code is under the [MIT license](LICENSE). `IntelMSR.bin` and `LpcACPIEC.bin` are not part of that: they are unmodified modules from [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules), copyright namazso, under the [LGPL 2.1 or later](licenses/LGPL-2.1.txt). The [PawnIO](https://github.com/namazso/PawnIO) driver is not included.
