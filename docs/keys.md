# Special keys

The laptop's keyboard is USB device 0414:8104. Its special keys send HID report `04 00 00 xx` on usage page FF02, usage 01.

| Keys | Code | Also sends |
|---|---|---|
| GiMATE | 0x91 | key 0x0C, scan code 0x59 |
| Fn + GiMATE | 0x93 | not known |
| Fn + F7 | 0x84 | nothing |
| Fn + F9 | 0x81, twice | Win+Ctrl+F24, the touchpad switch of Windows. Windows reserves it, so an app cannot take it over |
| Fn alone | none | F20 (key 0x83, scan code 0x6B). **Do not bind it**: it comes with every Fn combination |

To record keys, keep a window without admin rights in front. Otherwise Windows hides ordinary key presses from the recorder.
