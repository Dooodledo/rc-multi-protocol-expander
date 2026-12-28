# Fehlersuche

[English](TROUBLESHOOTING.md) · [Zurück zur Startseite](README.de.md)

Zum Aufklappen auf einen Eintrag klicken. Mit 🔧 markierte Fehler sind beim Bau dieses Projekts wirklich passiert.

> **Vor jeder Messung und jedem Löten:** Akku/BEC und USB ab. Vor jedem Test: Propeller ab.

## Servos und Lötstellen

<details>
<summary><b>🔧 Servo läuft nur manchmal, oder nur wenn man auf den Stecker drückt</b></summary>

Das ist ein Kontaktproblem, kein Softwarefehler. Bei uns lag wahrscheinlich **Flussmittel auf den Stiften**: Es isoliert, und der Servostecker bekommt keinen sicheren Kontakt. Nach dem Reinigen liefen die Servos im Kurztest.

1. Stifte mit Isopropanol und einer Zahnbürste von allen Seiten schrubben, abwischen, trocknen lassen. Fenster auf, keine Flamme, Lötkolben aus.
2. Durchgang messen: eine Spitze an die Lötstelle, die andere **ganz leicht** auf den Stift, dort wo der Stecker sitzt. Wer fest drückt, sticht durch den Belag und bemerkt ihn nicht.
3. Beim Messen am Stift wackeln. Setzt der Ton aus, ist die Lötstelle gerissen oder der Stift locker. Dann die Leiste ersetzen.

**Kein Feuerzeug verwenden.** Es brennt das Flussmittel fest und schmilzt den Kunststoff.

**Vorbeugen:** Stifte nicht umbiegen. Für Plus und Minus je einen durchgehenden Draht auflöten. Beim Löten eine Buchse aufstecken, dann bleiben die Stifte gerade.

</details>

<details>
<summary><b>🔧 Am Stecker sind 5 V messbar, der Servo läuft trotzdem nicht</b></summary>

Ein Messgerät zieht fast keinen Strom, deshalb zeigt auch eine schlechte Lötstelle volle Spannung. Unter Last messen, also während sich ein Servo bewegt.

Ein Servo braucht außerdem ein Signal. Zwischen Signal und Minus sollten etwa 0,25–0,5 V Gleichspannung messbar sein. Fehlt die gemeinsame Masse zwischen Pro Micro und Servos, funktioniert es ebenfalls nicht.

</details>

<details>
<summary><b>🔧 Im Piep-Modus stehen zwischen Plus und Minus Werte wie 1600</b></summary>

Das ist normal. Man misst durch die angeschlossene Elektronik hindurch. Ein **Kurzschluss** wäre ein Dauerton mit einem Wert nahe 0. Dann keinen Strom anlegen.

</details>

<details>
<summary><b>Einige Ausgänge bleiben stumm</b></summary>

- Ab Werk sind nur 5 Ausgänge aktiv. In der App die Anzahl erhöhen und speichern.
- Ab Werk liegen die Kanäle 9–13 auf den Ausgängen, nicht 1–5.
- Ein Ausgang bleibt stumm, bis sein Kanal einmal empfangen wurde. Im Sender müssen genug Kanäle übertragen werden.

</details>

<details>
<summary><b>Alle Servos setzen gleichzeitig kurz aus</b></summary>

Meist bricht die Versorgung ein und der Pro Micro startet neu. BEC, Kabelquerschnitt und Masse prüfen. VCC sollte unter Last bei etwa 4,5 V oder mehr bleiben. Sehr kurze Einbrüche zeigt ein Messgerät nicht an.

Geht **etwa 8 Sekunden lang gar nichts** und danach alles wieder, hat ein Spannungseinbruch den Chip zurückgesetzt und der Bootloader auf ein Update gewartet. Das kann der Watchdog der Firmware nicht verhindern, nur eine bessere Versorgung: stärkeres BEC, kurze dicke Kabel und ein Elko (zum Beispiel 470 µF, 16 V, Polung beachten) zwischen RAW oder VCC und GND direkt am Pro Micro.

</details>

<details>
<summary><b>Servoweg ist nach dem Update kleiner</b></summary>

Seit Firmware 3.2 ergeben ±100 % bei SRXL2 1100–1900 µs statt 1000–2000 µs. Wer Servoweg oder S.BUS im Sketch geändert hatte, stellt das nach dem Update in der App neu ein. Für den alten Weg in der App (ab 3.6) unter **Servoweg** auf **1000–2000 µs** stellen und speichern.

</details>

<details>
<summary><b>Liegt es am Servo, an der Verdrahtung oder am Empfänger?</b></summary>

Nutze den Test in der App (**Endpunkte und Test**). Er bewegt die Servos ohne Empfänger.

- Servo bewegt sich im Test: Verdrahtung und Ausgang sind in Ordnung. Empfänger, Kanal und Diode prüfen.
- Servo bewegt sich nicht: Strom vom BEC, gemeinsame Masse, Pin und Lötstelle prüfen.

</details>

<details>
<summary><b>Test lässt sich nicht starten</b></summary>

- Signalleitung des Empfängers abziehen. Der Test läuft nie gegen einen Empfänger.
- Geänderte Pins zuerst speichern.
- Der Expander braucht Firmware 3.4 oder neuer.

</details>

## Empfänger und Verdrahtung

<details>
<summary><b>🔧 App bleibt auf „Kein Signal vom Empfänger“ (SRXL2)</b></summary>

Bei uns war die **Diode verkehrt herum** eingelötet. Der schwarze Ring muss zu **TX0** zeigen, die Seite ohne Ring zu RX1 und zum Empfängersignal.

Außerdem prüfen:
- Signal an RX1, gemeinsame Masse vorhanden
- Richtiger Anschluss: beim AR8360T+ `Bind/Prog/SRXL2`, nicht der 4-polige Satellitenanschluss
- Empfänger und Expander gleichzeitig einschalten

</details>

<details>
<summary><b>🔧 Welche Spannung verträgt der Pro Micro?</b></summary>

- **VCC:** höchstens 5,5 V.
- **RAW:** hängt vom Board ab. Manche USB-C-Boards haben keinen Regler zwischen RAW und VCC, dann gilt auch dort 5,5 V.

Prüfen: alles stromlos, Durchgang zwischen RAW und VCC messen. Piept es, nicht mehr als 5,5 V an RAW anlegen. Servos und Empfänger bekommen immer die volle BEC-Spannung, sie müssen also dafür freigegeben sein.

</details>

## App und Firmware

<details>
<summary><b>🔧 „Ein an das System angeschlossenes Gerät funktioniert nicht“ beim Aufspielen</b></summary>

Fehler in App 3.4 und älter, behoben in **3.5**. Das Board ist nicht kaputt. Kabel abziehen, neue App aus den [Releases](https://github.com/Dooodledo/rc-multi-protocol-expander/releases) laden, wieder anstecken.

</details>

<details>
<summary><b>Das Aufspielen bricht ab oder das Kabel ist herausgerutscht</b></summary>

USB abziehen und wieder anstecken. Der Pro Micro bleibt im Lademodus, und die App bietet das Aufspielen neu an.

</details>

<details>
<summary><b>„Der Bootloader hat sich nicht gemeldet“</b></summary>

Nochmal starten und dabei RST zweimal kurz mit GND verbinden.

</details>

<details>
<summary><b>Die App findet den Pro Micro nicht oder der Port ist belegt</b></summary>

- Ein USB-Kabel mit Datenleitungen verwenden, viele Ladekabel haben keine.
- Seriellen Monitor und Arduino IDE schließen.
- Port oben in der App von Hand auswählen.

</details>

<details>
<summary><b>Windows warnt vor einem unbekannten Herausgeber</b></summary>

Die App ist nicht signiert. **Weitere Informationen → Trotzdem ausführen**. Nur Dateien aus den Releases dieses Projekts verwenden.

</details>

<details>
<summary><b>🔧 Nach dem Download ist keine .exe da</b></summary>

Unter Releases die Datei `RC_Expander_Configurator.exe` laden, nicht „Source code“. Fehlt sie bei einem neuen Release, ein paar Minuten warten und neu laden.

</details>

## Neuen Fehler gefunden?

[Issue anlegen](https://github.com/Dooodledo/rc-multi-protocol-expander/issues/new) und Board, Empfänger, Protokoll und Firmware-Version dazuschreiben. Beim Aufspielen hilft der Text aus dem Protokollfeld der App.

Diese Seite wird erweitert, wenn etwas Neues auftaucht. Vorlage zum Kopieren:

```html
<details>
<summary><b>Kurze Beschreibung des Problems</b></summary>

Ursache und Lösung.

</details>
```
