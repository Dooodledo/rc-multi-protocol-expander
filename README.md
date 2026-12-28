<img src="docs/images/logo.png" alt="RC Expander logo" width="112">

# RC Multi-Protocol Expander

[Deutsch](README.de.md) · [Troubleshooting](TROUBLESHOOTING.md)

> **Made with AI.** Firmware, Windows app and documentation were largely written by AI (mainly Claude by Anthropic). I built the hardware and tested it with my own setup. Expect mistakes and check everything yourself before you rely on it.

Turns the serial bus of an RC receiver into 1 to 12 servo PWM outputs, using an Arduino Pro Micro. Output pins, channels and failsafe are set with a Windows app and stored on the board.

![Windows app showing live signals](docs/images/app-en.png)

*App running against a simulated receiver.*

## Features

- Detects the protocol automatically: Spektrum SRXL2, Graupner SUMD, Multiplex SRXL, Jeti EX Bus. Futaba S.BUS / S.BUS2 can be switched on in the app and needs an inverter.
- Up to 12 outputs, each mapped to any of 20 channels
- Outputs stay silent until their channel has been received
- Direction, centre, end points and servo travel adjustable
- Failsafe for every output: hold, centre or a position of your choice
- Test mode: move the servos from the app without a receiver
- Watchdog restarts the chip if the firmware ever hangs
- Windows app in English and German with live display
- The app installs the firmware itself, no Arduino IDE needed

## Safety

> **Status: experimental.** Firmware installation and basic operation of an earlier version (app 3.5, firmware 3.2) were tested on real hardware with a Spektrum receiver (SRXL2). SUMD, Multiplex SRXL, Jeti EX Bus and S.BUS were only tested in simulation. Test everything on the ground, without a propeller, before you fly.

- **Keep the motor controller on the receiver, not on the expander.** "Hold" keeps the last throttle, and 1500 µs is half throttle on most ESCs.
- **Disconnect the red + wire** between receiver/BEC and Pro Micro while USB is connected.
- **Never put more than 5.5 V on VCC.**
- **Check your board before feeding more than 5.5 V to RAW.** Some USB-C boards have no regulator between RAW and VCC. With all power off, there must be no continuity between the two pins.
- **Do not route servo current through the Pro Micro.**
- **Use a 5 V / 16 MHz board.** The firmware does not work on the 3.3 V / 8 MHz version and can make its USB port unusable.

You use this project at your own risk.

## Wiring for SRXL2

![SRXL2 wiring with BAT43 diode](docs/images/wiring-srxl2.png)

The other standard protocols only need signal to RX1 and a common ground. Parts list, pin table, S.BUS inverter and troubleshooting are in the [build guide (PDF)](docs/RC_Multi-Protocol_Expander_Guide_v3.4.pdf).

## Getting started

1. Download `RC_Expander_Configurator.exe` from the [Releases page](https://github.com/Dooodledo/rc-multi-protocol-expander/releases). The firmware is built in, and there is nothing to install. It needs the .NET Framework that comes with Windows 10 and 11.
2. Start the file. Windows may warn about an unknown publisher, because the app is not signed.
3. Disconnect the red + wire, remove the propeller and plug in the Pro Micro.
4. If the firmware is missing or old, the app offers to install it.
5. Set outputs and channels, then click **Save to expander**.

Servo cuts out, no signal, installation fails? See [Troubleshooting](TROUBLESHOOTING.md).

> **Soldering tip:** clean flux off the header pins with isopropyl alcohol. It insulates and causes intermittent contact.

## Testing servos without a receiver

![Test page of the app](docs/images/test-en.png)

1. Remove the propeller. Disconnect the red + wire to the Pro Micro. The servos need power from the BEC and a common ground.
2. Unplug the receiver signal wire from the expander. The test does not run while a receiver signal is present.
3. Open **End points and test** and click **Start test**. A servo moves only after you touch its slider. It goes to its centre first, then slowly to the slider position.
4. With **Min**, **Max** and **FS** you store the current position as an end point or failsafe position. Then click **Save to expander**.

The slider can go beyond the end points, so move it carefully near the mechanical limit. The test stops when you leave the page, or after about 1 second without the app.

## Default settings

| Outputs | Pro Micro pins | Channels |
|---|---|---|
| 1–5 (active) | 2, 3, 4, 5, 6 | 9–13 |
| 6–12 (off) | 7, 8, 9, 10, 14, 15, 16 | 14–20 |

Pins 18–21 (A0–A3) can be used as well.

## Settings in the app

| Setting | Meaning |
|---|---|
| Active outputs, pins, channels | Which receiver channel goes to which pin |
| On signal loss / Failsafe | For all outputs together or per output: hold, centre or a fixed pulse |
| Servo travel (Spektrum) | 1100–1900 µs or 1000–2000 µs at ±100 % |
| Futaba S.BUS | Off by default. Needs the [inverter](docs/RC_Multi-Protocol_Expander_Guide_v3.4.pdf) |
| Direction, centre | Reverse an output, shift its centre by up to ±200 µs |
| Shortest / longest pulse | End points per output. Full stick (±100 %) lands exactly there, nothing goes beyond. "Standard" passes the signal through |
| Arrange pins | Puts the pins in the order they have on the board |

You do not need to edit any code. Developers find the sketch in `Multi_RC_Expander/` and the build notes in [CONTRIBUTING.md](CONTRIBUTING.md).

## Folders

| Path | Content |
|---|---|
| `Multi_RC_Expander/` | Arduino sketch |
| `RC_Expander_Configurator_Win/` | Windows app (C#) |
| `Multi_RC_Expander_v3.4.hex` | Compiled firmware, built into the app |
| `docs/` | Build guide and images |

## Third-party code

`spm_srxl.c` and `spm_srxl.h` come unmodified from [SpektrumRC/SRXL2](https://github.com/SpektrumRC/SRXL2), © Horizon Hobby, LLC, MIT License. The licence text is in both files.

This project is not affiliated with Spektrum, Horizon Hobby, Graupner, Multiplex, Jeti, Futaba or Arduino.
