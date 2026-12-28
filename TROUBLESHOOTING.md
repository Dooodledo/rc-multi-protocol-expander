# Troubleshooting

[Deutsch](TROUBLESHOOTING.de.md) · [Back to the main page](README.md)

Click an entry to expand it. Problems marked 🔧 really happened while building this project.

> **Before measuring or soldering:** disconnect battery/BEC and USB. Before every test: remove the propeller.

## Servos and solder joints

<details>
<summary><b>🔧 Servo only works sometimes, or only when you press on the plug</b></summary>

This is a contact problem, not a software fault. In our case the likely cause was **flux on the header pins**: it insulates, so the servo plug does not make reliable contact. After cleaning, the servos worked in a short test.

1. Scrub the pins on all sides with isopropyl alcohol and a toothbrush, wipe and let dry. Open a window, no flames, soldering iron off.
2. Check continuity: one probe on the solder joint, the other **very lightly** on the pin where the plug sits. If you press hard, you pierce the film and miss it.
3. Wiggle the pin while measuring. If the tone drops out, the joint is cracked or the pin is loose. Replace the header.

**Do not use a lighter.** It bakes the flux on and melts the plastic.

**Prevention:** do not bend the pins. Solder one continuous wire along the plus row and one along the minus row. Plug a socket onto the pins while soldering to keep them straight.

</details>

<details>
<summary><b>🔧 The plug shows 5 V, but the servo does not move</b></summary>

A multimeter draws almost no current, so even a bad joint shows full voltage. Measure under load, while a servo is moving.

A servo also needs a signal. Expect about 0.25–0.5 V DC between signal and minus. It also fails without a common ground between Pro Micro and servos.

</details>

<details>
<summary><b>🔧 Continuity mode shows values like 1600 between plus and minus</b></summary>

This is normal. You are measuring through the connected electronics. A **short circuit** would be a steady tone with a value close to 0. In that case do not apply power.

</details>

<details>
<summary><b>Some outputs stay silent</b></summary>

- Only 5 outputs are active by default. Raise the number in the app and save.
- The default channels are 9–13, not 1–5.
- An output stays silent until its channel has been received once. The transmitter must send enough channels.

</details>

<details>
<summary><b>All servos cut out briefly at the same time</b></summary>

Usually the supply voltage drops and the Pro Micro restarts. Check BEC, wire gauge and ground. VCC should stay at about 4.5 V or more under load. A multimeter does not show very short dips.

If **everything is dead for about 8 seconds** and then works again, a voltage dip has reset the chip and the bootloader was waiting for an upload. The watchdog in the firmware cannot prevent this, only a better supply can: a stronger BEC, short thick wires, and a capacitor (for example 470 µF, 16 V, mind the polarity) between RAW or VCC and GND close to the Pro Micro.

</details>

<details>
<summary><b>Servo travel is smaller after the update</b></summary>

Since firmware 3.2, ±100 % on SRXL2 gives 1100–1900 µs instead of 1000–2000 µs. If you had changed the travel or S.BUS in the sketch, set it again in the app after the update. For the old travel, choose **1000–2000 µs** under **Servo travel** in the app (3.6 or newer) and save.

</details>

<details>
<summary><b>Is it the servo, the wiring or the receiver?</b></summary>

Use the test in the app (**End points and test**). It moves the servos without a receiver.

- Servo moves in the test: wiring and output are fine. Look at the receiver, the channel and the diode.
- Servo does not move: check BEC power, common ground, the pin and the solder joint.

</details>

<details>
<summary><b>Test cannot be started</b></summary>

- Unplug the receiver signal wire. The test never runs against a receiver.
- Save changed pins first.
- The expander needs firmware 3.4 or newer.

</details>

## Receiver and wiring

<details>
<summary><b>🔧 App stays on "No signal from receiver" (SRXL2)</b></summary>

In our case the **diode was soldered in backwards**. The black band must point to **TX0**, the side without a band to RX1 and the receiver signal.

Also check:
- Signal on RX1, common ground connected
- Correct port: `Bind/Prog/SRXL2` on the AR8360T+, not the 4-pin remote receiver port
- Switch on receiver and expander together

</details>

<details>
<summary><b>🔧 What voltage can the Pro Micro take?</b></summary>

- **VCC:** 5.5 V at most.
- **RAW:** depends on the board. Some USB-C boards have no regulator between RAW and VCC, so 5.5 V is the limit there too.

To check: with all power off, test for continuity between RAW and VCC. If it beeps, do not apply more than 5.5 V to RAW. Servos and receiver always get the full BEC voltage, so they must be rated for it.

</details>

## App and firmware

<details>
<summary><b>🔧 "A device attached to the system is not functioning" while installing</b></summary>

Bug in app 3.4 and older, fixed in **3.5**. The board is not damaged. Unplug the cable, get the new app from the [Releases](https://github.com/Dooodledo/rc-multi-protocol-expander/releases), and plug the board in again.

</details>

<details>
<summary><b>Installation stops or the cable came loose</b></summary>

Unplug USB and plug it in again. The Pro Micro stays in bootloader mode and the app offers to install again.

</details>

<details>
<summary><b>"The bootloader did not appear"</b></summary>

Start again and briefly connect RST to GND twice while the app waits.

</details>

<details>
<summary><b>The app does not find the Pro Micro, or the port is in use</b></summary>

- Use a USB cable with data lines, many charging cables have none.
- Close the serial monitor and the Arduino IDE.
- Choose the port by hand at the top of the app.

</details>

<details>
<summary><b>Windows warns about an unknown publisher</b></summary>

The app is not signed. Choose **More info → Run anyway**. Only use files from the releases of this project.

</details>

<details>
<summary><b>🔧 There is no .exe after downloading</b></summary>

Under Releases, download `RC_Expander_Configurator.exe`, not "Source code". If it is missing on a new release, wait a few minutes and reload.

</details>

## Found a new problem?

[Open an issue](https://github.com/Dooodledo/rc-multi-protocol-expander/issues/new) with your board, receiver, protocol and firmware version. For installation problems, add the text from the log field in the app.

This page grows as new problems turn up. Template to copy:

```html
<details>
<summary><b>Short description of the problem</b></summary>

Cause and solution.

</details>
```
