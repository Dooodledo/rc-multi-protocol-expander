<img src="docs/images/logo.png" alt="RC Expander Logo" width="112">

# RC Multi-Protokoll-Expander

[English](README.md) · [Fehlersuche](TROUBLESHOOTING.de.md)

> **Mit KI erstellt.** Firmware, Windows-App und Dokumentation wurden größtenteils von KI geschrieben (vor allem Claude von Anthropic). Die Hardware habe ich selbst gebaut und mit meinem Aufbau getestet. Rechne mit Fehlern und prüfe alles selbst, bevor du dich darauf verlässt.

Macht aus dem seriellen Bus eines RC-Empfängers 1 bis 12 Servo-Ausgänge (PWM), mit einem Arduino Pro Micro. Pins, Kanäle und Failsafe stellst du in einer Windows-App ein, gespeichert wird auf dem Board.

![Windows-App mit Live-Signalen](docs/images/app-de.png)

*App im Testlauf mit simuliertem Empfänger.*

## Funktionen

- Erkennt das Protokoll selbst: Spektrum SRXL2, Graupner SUMD, Multiplex SRXL, Jeti EX Bus. Futaba S.BUS / S.BUS2 lässt sich in der App einschalten und braucht einen Inverter.
- Bis zu 12 Ausgänge, jeder frei einem von 20 Kanälen zugeordnet
- Ausgänge bleiben stumm, bis ihr Kanal empfangen wurde
- Richtung, Mitte, Endpunkte und Servoweg einstellbar
- Failsafe für jeden Ausgang: halten, Mitte oder eine eigene Position
- Testfunktion: Servos aus der App bewegen, ganz ohne Empfänger
- Watchdog startet den Chip neu, falls die Firmware einmal hängt
- Windows-App auf Deutsch und Englisch mit Live-Anzeige
- Die App spielt die Firmware selbst auf, ohne Arduino IDE

## Sicherheit

> **Status: experimentell.** Aufspielen und Grundfunktion einer früheren Version (App 3.5, Firmware 3.2) wurden auf echter Hardware mit einem Spektrum-Empfänger (SRXL2) getestet. SUMD, Multiplex SRXL, Jeti EX Bus und S.BUS liefen nur in der Simulation. Vor dem ersten Flug alles am Boden und ohne Propeller prüfen.

- **Motorregler am Empfänger lassen, nicht am Expander anschließen.** „Halten“ behält das letzte Gas bei, und 1500 µs sind bei den meisten Reglern Halbgas.
- **Rote Plus-Leitung trennen** (zwischen Empfänger/BEC und Pro Micro), solange USB steckt.
- **Nie mehr als 5,5 V an VCC.**
- **Vor mehr als 5,5 V an RAW das Board prüfen.** Manche USB-C-Boards haben keinen Regler zwischen RAW und VCC. Stromlos darf zwischen beiden Pins kein Durchgang sein.
- **Servostrom nicht über den Pro Micro leiten.**
- **Nur Boards mit 5 V / 16 MHz verwenden.** Auf der Version mit 3,3 V / 8 MHz läuft die Firmware nicht und kann den USB-Anschluss unbrauchbar machen.

Benutzung auf eigene Gefahr.

## Verdrahtung für SRXL2

![SRXL2-Verdrahtung mit BAT43-Diode](docs/images/wiring-srxl2.png)

Der schwarze Ring der Diode zeigt zu TX0. Die anderen Standardprotokolle brauchen nur Signal an RX1 und gemeinsame Masse. Teileliste, Pintabelle, S.BUS-Inverter und Fehlersuche stehen in der [Bauanleitung (PDF, Englisch)](docs/RC_Multi-Protocol_Expander_Guide_v3.4.pdf).

## Loslegen

1. `RC_Expander_Configurator.exe` unter [Releases](https://github.com/Dooodledo/rc-multi-protocol-expander/releases) herunterladen. Die Firmware ist eingebaut, installieren musst du nichts. Nötig ist nur das .NET Framework, das in Windows 10 und 11 enthalten ist.
2. Die Datei starten. Windows warnt eventuell vor einem unbekannten Herausgeber, weil die App nicht signiert ist.
3. Rote Plus-Leitung trennen, Propeller abnehmen, Pro Micro anstecken.
4. Fehlt die Firmware oder ist sie alt, bietet die App das Aufspielen an.
5. Ausgänge und Kanäle einstellen und auf **Auf Expander speichern** klicken.

Servo setzt aus, kein Signal, Aufspielen klappt nicht? Siehe [Fehlersuche](TROUBLESHOOTING.de.md).

> **Löt-Tipp:** Flussmittel mit Isopropanol von den Stiften entfernen. Es isoliert und verursacht Wackelkontakte.

## Servos ohne Empfänger testen

![Testseite der App](docs/images/test-de.png)

1. Propeller abnehmen. Rote Plus-Leitung zum Pro Micro trennen. Die Servos brauchen Strom vom BEC und gemeinsame Masse.
2. Signalleitung des Empfängers vom Expander abziehen. Solange ein Empfängersignal da ist, läuft der Test nicht.
3. **Endpunkte und Test** öffnen und **Test starten** klicken. Ein Servo bewegt sich erst, wenn du seinen Regler anfasst. Er fährt zuerst auf die Mitte, dann langsam zum Regler.
4. Mit **Min**, **Max** und **FS** übernimmst du die Position als Endpunkt oder Failsafe. Danach **Auf Expander speichern**.

Der Regler kann über die Endpunkte hinaus, also am mechanischen Anschlag vorsichtig sein. Der Test stoppt, wenn du die Seite verlässt, oder etwa 1 Sekunde nachdem die App weg ist.

## Werkseinstellung

| Ausgänge | Pins am Pro Micro | Kanäle |
|---|---|---|
| 1–5 (aktiv) | 2, 3, 4, 5, 6 | 9–13 |
| 6–12 (aus) | 7, 8, 9, 10, 14, 15, 16 | 14–20 |

Die Pins 18–21 (A0–A3) sind ebenfalls nutzbar.

## Einstellungen in der App

| Einstellung | Bedeutung |
|---|---|
| Aktive Ausgänge, Pins, Kanäle | Welcher Empfängerkanal auf welchem Pin liegt |
| Bei Signalverlust / Failsafe | Für alle gemeinsam oder je Ausgang: halten, Mitte oder fester Impuls |
| Servoweg (Spektrum) | 1100–1900 µs oder 1000–2000 µs bei ±100 % |
| Futaba S.BUS | Ab Werk aus. Braucht den [Inverter](docs/RC_Multi-Protocol_Expander_Guide_v3.4.pdf) |
| Richtung, Mitte | Ausgang umkehren, Mitte um bis zu ±200 µs verschieben |
| Kleinster / größter Impuls | Endpunkte je Ausgang. Vollausschlag (±100 %) landet genau dort, weiter geht es nicht. „Standard“ gibt das Signal unverändert weiter |
| Pins ordnen | Legt die Pins so, wie sie auf dem Board nebeneinanderliegen |

Am Code musst du nichts ändern. Entwickler finden den Sketch in `Multi_RC_Expander/` und Hinweise zum Bauen in [CONTRIBUTING.md](CONTRIBUTING.md).

## Fremder Code

`spm_srxl.c` und `spm_srxl.h` stammen unverändert aus [SpektrumRC/SRXL2](https://github.com/SpektrumRC/SRXL2), © Horizon Hobby, LLC, MIT-Lizenz. Der Lizenztext steht in beiden Dateien.

Das Projekt steht in keiner Verbindung zu Spektrum, Horizon Hobby, Graupner, Multiplex, Jeti, Futaba oder Arduino.
