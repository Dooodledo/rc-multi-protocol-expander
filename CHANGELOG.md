# Changelog

## 3.7 (app), firmware 3.3

- New logo, also used as the icon of the app file, window and taskbar
- No functional changes, firmware unchanged

## 3.6 (app), firmware 3.3

- Servo travel (Spektrum) and Futaba S.BUS are set in the app, no code changes needed
- New for every output: direction and centre (±200 µs)
- Fixed: saving could leave an output pin at a steady 5 V or send one overlong pulse
- App asks before unsaved entries replace different settings on another expander
- Pins, channels and failsafe of firmware 3.0 to 3.2 are taken over during the update. If you had enabled S.BUS or changed the travel in the sketch, set it again in the app
- Going back to an older firmware resets the board to factory settings
- Configuration files contain the new settings, older files can still be loaded

## 3.5 (app), firmware 3.2

- App: fixed "A device attached to the system is not functioning" when installing the firmware. The bootloader port is now opened without DTR/RTS.

## 3.4 (app), firmware 3.2

- App: German and English, choice is remembered
- App: detects a Pro Micro without the expander firmware and installs it without the Arduino IDE
- App: reconnects by itself, live bars without delay, warning for duplicate pins, configuration files
- Firmware: outputs stay silent until their channel is received
- Firmware: failsafe "1500 µs" really moves to 1500 µs, also on signal loss
- Firmware: SRXL2 replies to telemetry requests, travel changed to 1100–1900 µs at ±100 %
- Firmware: corrected scaling for Multiplex SRXL and S.BUS, S.BUS built in as an option

## 3.0

- Earlier version with separate S.BUS patch
