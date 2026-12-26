# The 25 W rule

Measured on a GAMING A16 CVH with BIOS FB03. BIOS FB06 contains the same tables.

## Cause

The cut comes from temperature tables in the firmware of the embedded controller (EC). The EC sends the limit to the CPU over PECI, a separate line, so ThrottleStop, XTU and the CPU's own limit registers neither show nor remove it.

It cuts to 25 W when either of these is reached:

| Sensor | Limit |
|---|---|
| GPU temperature as the EC sees it | 78 °C in gaming mode, 76 °C with full fans |
| second board sensor, about EST1 + 2 | 64 °C, or 62 °C on the Balance level |

Before that comes a softer step: 45 or 55 W depending on the level. The Silent level cuts to about 20 W.

A real cut shows 25 W, a clock of 2.6 to 3.1 GHz and the "power limit" flag 0x800. Light use can also be 25 W, but above 4 GHz.

## Bypass

Clear bit 3 of EC byte 0xAB. This stops the table engine: the fans keep their last speed and the current step freezes.

- **Timing:** the step is stored and only erased when the EC loads a new fan table, which happens on a real change of mode. On a hot board the table climbs back within about 0.1 s. The bit therefore has to be cleared within 60 ms after the load. 120 ms is too late. `Takeover` in `Engine.cs` uses 25 ms.
- **Before a cut:** clearing the bit early also works without full fans. They stay at their speed, about 3900 rpm at EST1 58.
- **Side effect:** the EC's own 100 °C check of EST1 stops working while the bit is off, so the app watches EST1.

## Power

| All-core load, GPU idle | Clock |
|---|---|
| no limit: 58 W | 4.7 GHz |
| 55 W | 4.6 GHz |
| 30 W | 3.5 GHz |

- The Balance level has its own long-term limit of 50 W after about 90 s.
- With Dynamic Boost on, the GPU drops to 55 W when the CPU is busy. Off, it holds 70 W.
- Full Power held 45 W on the CPU and 70 W on the GPU.

`docs/data/sensor-test-20261225.csv` is the sensor log of several cuts that led to these limits.
