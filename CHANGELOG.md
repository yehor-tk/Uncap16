# Changelog

## 1.6.2 (2026-12-28)
- "iGPU only on battery" no longer waits for an external screen to be unplugged; that screen goes dark until the charger is back. It still waits for games, and the laptop screen has to be on.
- Settings warns that HDMI does not work while the dGPU is off.
- Ready-made download: each release has a zip with the app, built by GitHub from the source.

## 1.6.1 (2026-12-26)
- The app asks once to accept the risk before it changes anything. Without a yes it only shows sensors.
- README: what to check before using the app.

## 1.6.0 (2026-12-26)
- New name: Uncap16, before A16 Control. Settings, logs and Start with Windows move over, and the two versions refuse to run together.
- Compatibility report in Settings, for owners of other A16 models. It only reads, contains no serial numbers and is not sent anywhere. Other models are still not controlled.

## 1.5.1 (2026-12-26)
- "iGPU only" turns the dGPU off even with an external screen connected; that screen goes dark. "iGPU only on battery" still waits for it.

## 1.5.0 (2026-12-26)
- GPU modes in Settings: Hybrid, iGPU only (dGPU without power) and dGPU only (after a restart).
- "iGPU only on battery" turns the dGPU off while unplugged and back on with the charger. It waits while a game or an external screen uses it.
- Exit turns the dGPU on again.

## 1.4.0 (2026-12-26)
- New window: every limit is a handle on the bar that shows the reading. The charge limit is one handle too, 100 % means no limit.
- Chart in watts or °C, with the values under the mouse. GPU clock in steps of 25 MHz.
- Start with Windows, 60 Hz on battery, keys, logs and Exit moved to a Settings page.
- One status line says what the app is doing and why. Problems stay there until a mode is chosen.
- Fn+F7 shows all three modes. The overlay keeps its numbers in fixed places.
- The tray icon shows the mode and turns red when the CPU is cut. The menu shows power and temperatures.
- Dark or light, like Windows.

## 1.3.1 (2026-12-26)
- The Fn key alone no longer does anything. 1.3.0 had bound it by mistake.
- GiMATE key opens the window, Fn+F7 changes the mode, Fn+GiMATE switches the overlay.

## 1.3.0 (2026-12-26)
- Three modes: Power Saving, Balanced (CPU first, for coding) and Full Power.
- Balanced switches the 25 W rule off by itself when the board gets warm, with moderate fans as long as they are enough.
- The laptop's own keys replace the Ctrl+Shift+Alt shortcuts.
- Compact window, about half the size.

## 1.2.0 (2026-12-26)
- GiMATE's five modes plus Full Power; the 25 W rule became part of Full Power. Sliders locked in the other modes.
- Overlay, charge limit, 60 Hz on battery, GPU clock.
- Switching to Full Power on an already hot laptop clears the cut.

## 1.1.1 (2026-12-25)
- First version that can switch the 25 W rule off.
