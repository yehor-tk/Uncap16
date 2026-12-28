# GPU modes

Read from GiMATE's service (GBT_NbSrv 26.09.07.01) and the ACPI tables of BIOS FB03.

Tested on the laptop on 2026-12-26 with 1.5.1: "iGPU only" with an external screen on the HDMI port, and back to Hybrid. "dGPU only" works too, after the restart it needs (confirmed on 2026-12-28 with 1.6.1). "iGPU only on battery" with an external screen works with 1.6.2: off when unplugged, on again with the charger (2026-12-28).

## Commands

| Command (ACPI-WMI) | Name | Values |
|---|---|---|
| Get 235 | getAiPowerCtlCapability | 2 = supported, also over a restart |
| Get / Set 230 | GetPEG2orSG2 / SetPEG2orSG2 | 0 = hybrid, 1 = NVIDIA only, 2 = MS hybrid. CMOS byte 208, used at the next start |
| Set 81 | SetNvPowerConfig | 3 = NVIDIA off, 4 = NVIDIA on. CMOS byte 215: 1 = off |

Set 81 with 3 asks Windows to eject the GPU, and the ACPI method `_EJ0` then cuts its power. While CMOS byte 215 is 1, the firmware also cuts the power at every start.

## Rules

- **Never off without another screen.** The HDMI port hangs on NVIDIA, and with "dGPU only" the laptop screen too. "iGPU only" and "iGPU only on battery" may turn an external screen dark, but only while the laptop screen is on and runs on Intel.
- **Never "on" for a running GPU.** The ACPI method `_ON` clears the PCI command register, which could crash Windows. GiMATE does not do it either.
- **Never "dGPU only" while "off" is stored.** The laptop would start with a dark screen. Byte 215 cannot be read, so the app keeps the file `gpu-off.txt` in its data folder.
- **12 seconds between two switches**, as in GiMATE.
- **Close NVML and NVAPI and stop `NVDisplay.ContainerLocalSystem` first**, otherwise Windows may refuse the eject. After "on" the driver needs about 7 seconds.
