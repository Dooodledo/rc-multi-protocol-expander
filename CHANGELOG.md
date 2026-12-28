# Changelog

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
