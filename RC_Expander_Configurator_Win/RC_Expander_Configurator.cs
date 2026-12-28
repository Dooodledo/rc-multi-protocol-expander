// RC Expander Configurator v3.8 (enthaelt Firmware v3.4)
// Laeuft mit .NET Framework 4.x und dem in Windows enthaltenen C#-Compiler (C# 5).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Ports;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace RCExpanderConfigurator
{
    // ======================================================================
    // Farben
    // ======================================================================
    static class Theme
    {
        public static readonly Color Back    = Color.FromArgb(20, 24, 31);
        public static readonly Color Panel   = Color.FromArgb(29, 35, 45);
        public static readonly Color Input   = Color.FromArgb(41, 49, 63);
        public static readonly Color Line    = Color.FromArgb(58, 68, 86);
        public static readonly Color Text    = Color.FromArgb(234, 239, 247);
        public static readonly Color Muted   = Color.FromArgb(150, 163, 184);
        public static readonly Color Dim     = Color.FromArgb(92, 104, 124);
        public static readonly Color Blue    = Color.FromArgb(37, 99, 215);
        public static readonly Color BlueBar = Color.FromArgb(77, 148, 255);
        public static readonly Color Green   = Color.FromArgb(63, 190, 115);
        public static readonly Color Amber   = Color.FromArgb(240, 177, 66);
        public static readonly Color Red     = Color.FromArgb(240, 98, 98);
    }

    // ======================================================================
    // Sprache. Im Code stehen die deutschen Texte, die Tabelle uebersetzt sie.
    // Fehlt ein Eintrag, erscheint der deutsche Text.
    // ======================================================================
    static class L
    {
        const string Key = @"Software\RCExpanderConfigurator";
        static volatile bool english;
        static readonly Dictionary<Control, string> bound = new Dictionary<Control, string>();

        public static bool English { get { return english; } }

        public static string T(string german)
        {
            string s;
            return english && Table.TryGetValue(german, out s) ? s : german;
        }

        public static string F(string german, params object[] args) { return string.Format(T(german), args); }

        // Text eines Bedienelements, der beim Umschalten mitwechselt
        public static void Bind(Control c, string german)
        {
            bound[c] = german;
            c.Text = T(german);
        }

        // Beim ersten Start gilt die Windows-Sprache, danach die gespeicherte Wahl.
        public static void Load()
        {
            string s = null;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key))
                    if (k != null) s = k.GetValue("Language") as string;
            }
            catch (Exception) { }
            if (s == null) s = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            english = s != "de";
        }

        public static void Set(bool useEnglish)
        {
            english = useEnglish;
            foreach (KeyValuePair<Control, string> b in bound) b.Key.Text = T(b.Value);
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue("Language", useEnglish ? "en" : "de");
            }
            catch (Exception) { }
        }

        static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            { "Die Firmware-Datei ist beschädigt.",
              "The firmware file is damaged." },
            { "Die Firmware ist zu groß für den Pro Micro.",
              "The firmware is too large for the Pro Micro." },
            { "Die Firmware-Datei ist unvollständig.",
              "The firmware file is incomplete." },
            { "Auf {0} antwortet kein Pro-Micro-Bootloader. Es wurde nichts verändert.",
              "No Pro Micro bootloader answers on {0}. Nothing was changed." },
            { "Das Board hat keinen ATmega32U4. Es wurde nichts verändert.",
              "This board has no ATmega32U4. Nothing was changed." },
            { "Unbekannte Bootloader-Version. Es wurde nichts verändert.",
              "Unknown bootloader version. Nothing was changed." },
            { "Schreibe {0} Byte …",
              "Writing {0} bytes …" },
            { "Prüfe …",
              "Verifying …" },
            { "keine Antwort vom Bootloader",
              "no answer from the bootloader" },
            { "Der Bootloader hat einen Befehl abgelehnt.",
              "The bootloader rejected a command." },
            { "Prüfung fehlgeschlagen bei Adresse {0}.",
              "Verification failed at address {0}." },
            { "Automatisch",
              "Automatic" },
            { "Die Firmware wird gerade aufgespielt. Bitte warten, bis das fertig ist.",
              "The firmware is being installed. Please wait until it has finished." },
            { "Die Änderungen sind noch nicht auf dem Expander gespeichert. Trotzdem beenden?",
              "Your changes have not been saved to the expander. Quit anyway?" },
            { "Ausgänge",
              "Outputs" },
            { "Firmware",
              "Firmware" },
            { "Port",
              "Port" },
            { "Aktive Ausgänge",
              "Active outputs" },
            { "Bei Signalverlust",
              "On signal loss" },
            { "Letzte Position halten",
              "Hold last position" },
            { "Auf Mitte fahren (1500 µs)",
              "Move to centre (1500 µs)" },
            { "Servoweg (Spektrum)",
              "Servo travel (Spektrum)" },
            { "1100–1900 µs (Standard)",
              "1100–1900 µs (standard)" },
            { "1000–2000 µs",
              "1000–2000 µs" },
            { "Futaba S.BUS",
              "Futaba S.BUS" },
            { "Aus",
              "Off" },
            { "An (Inverter nötig)",
              "On (inverter required)" },
            { "Richtung",
              "Direction" },
            { "Mitte",
              "Centre" },
            { "Normal",
              "Normal" },
            { "Umgekehrt",
              "Reversed" },
            { "Kanal",
              "Channel" },
            { "Signal vom Empfänger",
              "Signal from receiver" },
            { "Einige Einstellungen und der Test brauchen Firmware 3.4. Sie gibt es unter „Firmware“.",
              "Some settings and the test need firmware 3.4, available under “Firmware”." },
            { "Die Firmware auf dem Expander ist älter und kennt nicht alle Einstellungen aus dieser Datei. Diese wurden weggelassen. Bitte „Bei Signalverlust“ prüfen.",
              "The firmware on the expander is older and does not support all settings in this file. These were left out. Please check “On signal loss”." },
            { "Auf diesem Expander sind andere Einstellungen gespeichert, als die App gerade zeigt.\n\nVom Expander laden?\n\nJa: Deine ungespeicherten Eingaben werden verworfen.\nNein: Deine Eingaben bleiben stehen. Erst beim Speichern ersetzen sie die Einstellungen auf dem Expander.",
              "This expander has different settings stored than the app currently shows.\n\nLoad from the expander?\n\nYes: your unsaved entries are discarded.\nNo: your entries stay. They replace the settings on the expander only when you save." },
            { "Die Firmware auf diesem Expander ist älter und kann nicht alle Einstellungen speichern. Was sie nicht kennt, wurde zurückgesetzt. Bitte zuerst Firmware 3.4 aufspielen.",
              "The firmware on this expander is older and cannot store all settings. What it does not support was reset. Please install firmware 3.4 first." },
            { "\n\nWer im Sketch S.BUS oder einen anderen Servoweg eingestellt hatte, stellt das danach in der App wieder ein.",
              "\n\nIf you had enabled S.BUS or changed the servo travel in the sketch, set it again in the app afterwards." },
            { "Je Ausgang verschieden",
              "Different per output" },
            { "Endpunkte und Test",
              "End points and test" },
            { "Kleinster Impuls",
              "Shortest pulse" },
            { "Größter Impuls",
              "Longest pulse" },
            { "Test (langsam)",
              "Test (slow)" },
            { "Übernehmen als",
              "Use as" },
            { "Standard",
              "Standard" },
            { "Halten",
              "Hold" },
            { "Failsafe",
              "Failsafe" },
            { "Test starten",
              "Start test" },
            { "Test stoppen",
              "Stop test" },
            { "Alle auf Mitte",
              "All to centre" },
            { "Alle langsam bewegen",
              "Move all slowly" },
            { "Bewegung anhalten",
              "Stop moving" },
            { "Zum Testen den Expander per USB anschließen.",
              "Connect the expander by USB to test." },
            { "Der Test braucht Firmware 3.4. Sie gibt es unter „Firmware“.",
              "The test needs firmware 3.4, available under “Firmware”." },
            { "Der Empfänger sendet gerade. Zum Testen seine Signalleitung vom Expander abziehen.",
              "The receiver is sending. To test, unplug its signal wire from the expander." },
            { "Pins oder Anzahl sind geändert. Erst speichern, dann testen.",
              "Pins or output count have changed. Save first, then test." },
            { "Bewegt die Servos ohne Empfänger. Vorher den Propeller abnehmen.",
              "Moves the servos without a receiver. Remove the propeller first." },
            { "Test läuft. Regler ziehen, der Servo fährt langsam hin.",
              "Test running. Drag a slider, the servo follows slowly." },
            { "Test läuft",
              "Test running" },
            { "Signalverlust, Failsafe ist aktiv",
              "Signal lost, failsafe is active" },
            { "Der Test wurde beendet, weil ein Empfängersignal da ist.",
              "The test was stopped because a receiver signal is present." },
            { "Der Test konnte nicht laufen: {0}",
              "The test could not run: {0}" },
            { "Die Servos bewegen sich gleich ohne Sender.\n\nVorher prüfen:\n•  Propeller abgenommen\n•  Motorregler steckt am Empfänger, nicht am Expander\n•  Rote Plus-Leitung zum Pro Micro getrennt, Masse verbunden\n•  Servos haben Strom vom BEC\n\nEin Servo bewegt sich erst, wenn du seinen Regler anfasst. Er fährt dann zuerst auf die Mitte.",
              "The servos are about to move without the transmitter.\n\nCheck first:\n•  Propeller is removed\n•  Motor controller is on the receiver, not on the expander\n•  Red + wire to the Pro Micro is disconnected, ground is connected\n•  Servos are powered by the BEC\n\nA servo only moves once you touch its slider. It goes to its centre first." },
            { "Min muss unter und Max über der Mitte des Ausgangs liegen.",
              "Min must be below and Max above the centre of the output." },
            { "Pins ordnen …",
              "Arrange pins …" },
            { "Seite mit Pin 2 zuerst: 2 bis 9, dann 10, 16, 14, 15",
              "Side with pin 2 first: 2 to 9, then 10, 16, 14, 15" },
            { "Seite mit Pin 10 zuerst: 10, 16, 14, 15, dann 2 bis 9",
              "Side with pin 10 first: 10, 16, 14, 15, then 2 to 9" },
            { "Nach Nummer: 2 bis 10, dann 14, 15, 16",
              "By number: 2 to 10, then 14, 15, 16" },
            { "Neu laden",
              "Reload" },
            { "Werkseinstellung",
              "Factory settings" },
            { "Auf Expander speichern",
              "Save to expander" },
            { "Ausgang",
              "Output" },
            { "Pin am Pro Micro",
              "Pro Micro pin" },
            { "Aus Datei laden",
              "Load from file" },
            { "In Datei sichern",
              "Save to file" },
            { "Auswählen",
              "Browse" },
            { "Expander-Firmware 3.4 aufspielen",
              "Install expander firmware 3.4" },
            { "Ist in der App enthalten, die Arduino IDE wird nicht gebraucht. Die gespeicherte Belegung bleibt erhalten.",
              "Included in this app, no Arduino IDE needed. Your saved configuration is kept." },
            { "Jetzt aufspielen",
              "Install now" },
            { "Andere .hex-Datei …",
              "Other .hex file …" },
            { "Eigenen Sketch kompilieren und aufspielen (über arduino-cli)",
              "Compile and install your own sketch (using arduino-cli)" },
            { "Sketch-Ordner",
              "Sketch folder" },
            { "Kompilieren und aufspielen",
              "Compile and install" },
            { "Vorher die rote Plus-Leitung zum Pro Micro trennen und den Propeller abnehmen.",
              "First disconnect the red + wire to the Pro Micro and remove the propeller." },
            { "Ein Pin ist doppelt belegt. Jeder aktive Ausgang braucht einen eigenen Pin.",
              "A pin is used twice. Every active output needs its own pin." },
            { "Geändert, aber noch nicht auf dem Expander gespeichert.",
              "Changed, but not yet saved to the expander." },
            { "Auf dem Expander läuft eine andere Firmware ({0}). Version 3.4 gibt es unter „Firmware“.",
              "The expander runs a different firmware ({0}). Version 3.4 is available under “Firmware”." },
            { "Verbinden",
              "Connect" },
            { "Trennen",
              "Disconnect" },
            { "Suche stoppen",
              "Stop search" },
            { "Getrennt",
              "Disconnected" },
            { "Warte auf {0} …",
              "Waiting for {0} …" },
            { "Suche Expander …",
              "Searching for expander …" },
            { "{0} ist belegt (Seriellen Monitor schließen)",
              "{0} is in use (close the serial monitor)" },
            { "{0}: keine Expander-Firmware",
              "{0}: no expander firmware" },
            { "{0}: Pro Micro ohne Programm",
              "{0}: Pro Micro without a program" },
            { "Verbunden mit {0}",
              "Connected to {0}" },
            { "Firmware wird aufgespielt …",
              "Installing firmware …" },
            { "Kein Expander verbunden",
              "No expander connected" },
            { "Lese Signal …",
              "Reading signal …" },
            { "Kein Signal vom Empfänger",
              "No signal from receiver" },
            { "Empfänger: {0}",
              "Receiver: {0}" },
            { "Der Expander hat eine unlesbare Konfiguration geschickt:\n{0}",
              "The expander sent an unreadable configuration:\n{0}" },
            { "Ungespeicherte Änderungen verwerfen und vom Expander neu laden?",
              "Discard unsaved changes and reload from the expander?" },
            { "Auf Werkseinstellung zurücksetzen?\n\n5 Ausgänge, Pin 2–6 auf Kanal 9–13, letzte Position halten. Alles andere auf Standard.\nDas gilt sofort auf dem Expander.",
              "Reset to factory settings?\n\n5 outputs, pins 2–6 on channels 9–13, hold last position. Everything else to standard.\nThis takes effect on the expander immediately." },
            { "Zurücksetzen hat nicht geklappt: {0}",
              "Reset failed: {0}" },
            { "Gespeichert. Die Belegung ist sofort aktiv.",
              "Saved. The configuration is active immediately." },
            { "Speichern hat nicht geklappt: {0}",
              "Saving failed: {0}" },
            { "Der Expander hat nicht geantwortet.",
              "The expander did not answer." },
            { "Expander-Konfiguration",
              "Expander configuration" },
            { "Modell",
              "Model" },
            { "Die Datei konnte nicht gespeichert werden:\n{0}",
              "The file could not be saved:\n{0}" },
            { "Die Datei konnte nicht gelesen werden:\n{0}",
              "The file could not be read:\n{0}" },
            { "Das ist keine gültige Expander-Konfiguration.",
              "This is not a valid expander configuration." },
            { "Vorher prüfen:\n•  Pro Micro in der Version 5 V / 16 MHz (nicht 3,3 V)\n•  Rote Plus-Leitung zum Pro Micro getrennt\n•  Propeller abgenommen",
              "Check first:\n•  Pro Micro is the 5 V / 16 MHz version (not 3.3 V)\n•  Red + wire to the Pro Micro is disconnected\n•  Propeller is removed" },
            { "Auf {0} steckt ein Pro Micro ohne Programm.\n\nExpander-Firmware 3.4 jetzt aufspielen?",
              "There is a Pro Micro without a program on {0}.\n\nInstall expander firmware 3.4 now?" },
            { "Auf {0} steckt ein Arduino (ATmega32U4), auf dem die Expander-Firmware nicht läuft.\n\nExpander-Firmware 3.4 jetzt aufspielen? Das Programm, das dort jetzt läuft, wird überschrieben.",
              "The Arduino (ATmega32U4) on {0} is not running the expander firmware.\n\nInstall expander firmware 3.4 now? The program running there will be overwritten." },
            { "Auf dem Expander an {0} läuft eine ältere Firmware.\n\nAuf Version 3.4 aktualisieren? Die Belegung bleibt erhalten.",
              "The expander on {0} runs an older firmware.\n\nUpdate to version 3.4? Your configuration is kept." },
            { "\n\nBei Spektrum sind ±100 % danach 1100–1900 µs statt 1000–2000 µs. Das lässt sich in der App unter „Servoweg“ umstellen.",
              "\n\nWith Spektrum, ±100 % is then 1100–1900 µs instead of 1000–2000 µs. You can change this in the app under “Servo travel”." },
            { "Das Gerät an {0} ist nicht mehr angesteckt.",
              "The device on {0} is no longer plugged in." },
            { "Kein eindeutiger Pro Micro gefunden. Bitte anstecken oder oben den Port auswählen.",
              "No single Pro Micro found. Plug it in or choose the port at the top." },
            { "{0} auf {1} aufspielen? Das vorhandene Programm wird überschrieben.\n\n{2}",
              "Install {0} on {1}? The existing program will be overwritten.\n\n{2}" },
            { "Expander-Firmware 3.4",
              "expander firmware 3.4" },
            { "In dieser App fehlt die Firmware. Bitte mit Build_EXE.bat neu erstellen.",
              "The firmware is missing from this app. Please rebuild it with Build_EXE.bat." },
            { "Der Bootloader hat sich nicht gemeldet, es wurde nichts verändert. Nochmal starten und dabei RST zweimal kurz mit GND verbinden.",
              "The bootloader did not appear, nothing was changed. Start again and briefly connect RST to GND twice while it waits." },
            { "Bootloader gefunden auf {0}",
              "Bootloader found on {0}" },
            { "Verbindung abgebrochen ({0}). USB-Kabel abziehen und wieder anstecken, die App bietet das Aufspielen dann neu an.",
              "Connection lost ({0}). Unplug the USB cable and plug it in again, the app will then offer to install once more." },
            { "Bitte den Sketch-Ordner „Multi_RC_Expander“ auswählen.",
              "Please choose the sketch folder “Multi_RC_Expander”." },
            { "arduino-cli.exe wurde nicht gefunden. Es wird mit der Arduino IDE 2.x installiert.",
              "arduino-cli.exe was not found. It is installed with Arduino IDE 2.x." },
            { "Sketch auf {0} aufspielen? Das vorhandene Programm wird überschrieben.\n\n{1}",
              "Install the sketch on {0}? The existing program will be overwritten.\n\n{1}" },
            { "Hinweis: Der Port wurde nicht rechtzeitig freigegeben.",
              "Note: the port was not released in time." },
            { "Fertig. Die Firmware ist aufgespielt.",
              "Done. The firmware is installed." },
            { "FEHLER: {0}",
              "ERROR: {0}" },
            { "Das Aufspielen hat nicht geklappt.\n\n{0}",
              "Installing failed.\n\n{0}" },
            { "Starte Bootloader über {0} …",
              "Starting bootloader via {0} …" },
            { "{0} ist von einem anderen Programm belegt. Bitte den Seriellen Monitor schließen.",
              "{0} is in use by another program. Please close the serial monitor." },
            { "arduino-cli hat abgebrochen (Code {0}). Einzelheiten stehen im Protokoll.",
              "arduino-cli failed (code {0}). See the log for details." },
            { "Alle Dateien",
              "All files" },
            { "RC Expander Konfigurator",
              "RC Expander Configurator" },
            { "1 Ausgang",
              "1 output" },
        };

        static L()
        {
            for (int i = 1; i <= 20; i++)
            {
                Table["Kanal " + i] = "Channel " + i;
                if (i > 1) Table[i + " Ausgänge"] = i + " outputs";
            }
        }
    }

    // ======================================================================
    // Verbindung zum Expander. Ein eigener Thread macht die gesamte serielle
    // Arbeit, damit die Oberflaeche auch bei gezogenem Kabel nie haengt.
    // ======================================================================
    enum LinkState { Off, Searching, PortBusy, NoReply, Bootloader, Connected }

    class DeviceLink
    {
        const int LivePeriodMs = 50;
        const int IdlePingMs = 700;
        const int MaxTimeouts = 3;
        const int SilentTries = 2;      // so oft anklopfen, dann das Geraet in Ruhe lassen
        const int BootloaderMs = 2500;  // so lange muss der Bootloader schon warten

        class Request
        {
            public string Command;
            public string[] Accept;
            public Action<string> Done;
        }

        readonly Control ui;
        readonly Thread thread;
        readonly Queue<Request> requests = new Queue<Request>();
        readonly ManualResetEvent idle = new ManualResetEvent(false);
        readonly Dictionary<string, int> silent = new Dictionary<string, int>();
        readonly Stopwatch bootSeen = new Stopwatch();
        string bootPort;
        SerialPort port;
        string portName;
        string lastGoodPort;
        LinkState state = LinkState.Off;
        string statePort = "";
        volatile bool stop;
        volatile bool retry;
        bool testSent;                          // Expander ist im Testbetrieb

        public volatile bool Enabled = true;    // soll verbunden sein
        public volatile bool Paused;            // Port wird zum Flashen gebraucht
        public volatile bool LiveWanted = true;
        public volatile string WantedPort;      // null = automatisch suchen

        public event Action<LinkState, string, string> StateChanged; // Zustand, Port, Firmware
        public volatile string TestCommand;     // wird laufend geschickt, solange der Test laeuft

        public event Action<string, int[], int> LiveReceived;        // Protokoll, 20 Werte, 1 = Failsafe
        public event Action<string> TestRefused;                     // Antwort des Expanders
        public event Action<string, bool> FirmwareMissing;           // Port, true = gar kein Programm

        public DeviceLink(Control ui)
        {
            this.ui = ui;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Name = "DeviceLink";
        }

        public string LastPort { get { return lastGoodPort; } }
        public void Start() { thread.Start(); }
        public void Retry() { retry = true; }   // auch Geraete ohne Antwort nochmal ansprechen

        public void Stop()
        {
            stop = true;
            thread.Join(1500);
        }

        // Wartet, bis der Port wirklich freigegeben ist.
        public bool PauseAndWait(int ms)
        {
            idle.Reset();
            Paused = true;
            return idle.WaitOne(ms);
        }

        // done laeuft im UI-Thread; Antwort ist null, wenn keine kam.
        public void Send(string command, Action<string> done, params string[] accept)
        {
            Request r = new Request();
            r.Command = command;
            r.Accept = accept;
            r.Done = done;
            lock (requests) requests.Enqueue(r);
        }

        void Post(Action a)
        {
            try
            {
                if (!stop && ui.IsHandleCreated && !ui.IsDisposed) ui.BeginInvoke(a);
            }
            catch (InvalidOperationException) { }
        }

        void SetState(LinkState s, string p, string firmware)
        {
            if (s == state && p == statePort) return;
            state = s;
            statePort = p;
            Post(delegate { if (StateChanged != null) StateChanged(s, p, firmware); });
        }

        void Run()
        {
            int timeouts = 0;
            Stopwatch sinceTraffic = Stopwatch.StartNew();
            while (!stop)
            {
                try
                {
                    if (!Enabled || Paused)
                    {
                        ClosePort();
                        SetState(LinkState.Off, "", "");
                        FailRequests();
                        silent.Clear();
                        bootPort = null;
                        if (Paused) idle.Set();
                        Thread.Sleep(60);
                        continue;
                    }

                    if (port == null)
                    {
                        FailRequests();
                        timeouts = 0;
                        if (!TryConnect()) WaitUnlessStopped(700);
                        continue;
                    }

                    if (WantedPort != null && WantedPort != portName)
                    {
                        ClosePort();
                        continue;
                    }

                    Request r = null;
                    lock (requests) if (requests.Count > 0) r = requests.Dequeue();
                    if (r != null)
                    {
                        string answer = null;
                        try { answer = Transact(r.Command, 1500, r.Accept); }
                        finally { Finish(r, answer); }
                        sinceTraffic.Restart();
                        if (answer == null && ++timeouts >= MaxTimeouts) Lost();
                        continue;
                    }

                    string test = TestCommand;
                    if (test != null || testSent)
                    {
                        if (test != null && sinceTraffic.ElapsedMilliseconds < LivePeriodMs) { Thread.Sleep(5); continue; }
                        sinceTraffic.Restart();
                        testSent = test != null;
                        string ok = Transact(test ?? "TEST|OFF", 300, "OK|TEST", "ERR|");
                        if (ok == null)
                        {
                            if (++timeouts >= MaxTimeouts) Lost();
                            continue;
                        }
                        timeouts = 0;
                        if (test != null && !ok.StartsWith("OK"))
                        {
                            testSent = false;
                            TestCommand = null;
                            Post(delegate { if (TestRefused != null) TestRefused(ok); });
                        }
                        continue;
                    }

                    bool live = LiveWanted;
                    if (sinceTraffic.ElapsedMilliseconds < (live ? LivePeriodMs : IdlePingMs))
                    {
                        Thread.Sleep(5);
                        continue;
                    }
                    sinceTraffic.Restart();
                    string reply = live ? Transact("GET_LIVE", 300, "LIVE|") : Transact("PING", 300, "PONG");
                    if (reply == null)
                    {
                        if (++timeouts >= MaxTimeouts) Lost();
                        continue;
                    }
                    timeouts = 0;
                    if (live) ParseLive(reply);
                }
                catch (Exception)
                {
                    // Kabel gezogen: je nach Treiber IOException, InvalidOperation,
                    // UnauthorizedAccess ... Alles bedeutet "Verbindung weg".
                    Lost();
                }
            }
            ClosePort();
        }

        void WaitUnlessStopped(int ms)
        {
            for (int t = 0; t < ms && !stop && !Paused && Enabled; t += 50) Thread.Sleep(50);
        }

        void Lost()
        {
            ClosePort();
            FailRequests();
            SetState(LinkState.Searching, "", "");
        }

        void Finish(Request r, string answer)
        {
            if (r.Done != null) Post(delegate { r.Done(answer); });
        }

        void FailRequests()
        {
            while (true)
            {
                Request r;
                lock (requests)
                {
                    if (requests.Count == 0) return;
                    r = requests.Dequeue();
                }
                Finish(r, null);
            }
        }

        bool TryConnect()
        {
            string wanted = WantedPort;
            List<string> present = new List<string>(Ports.List());
            List<string> apps, boots;
            Ports.Scan(present, out apps, out boots);

            // Abgezogene Geraete vergessen, damit sie beim Anstecken neu geprueft werden
            if (retry) { silent.Clear(); retry = false; }
            foreach (string s in new List<string>(silent.Keys)) if (!present.Contains(s)) silent.Remove(s);

            List<string> candidates = new List<string>();
            if (wanted != null)
            {
                if (present.Contains(wanted) && !boots.Contains(wanted)) candidates.Add(wanted);
            }
            else
            {
                candidates = new List<string>(apps);
                if (lastGoodPort != null && present.Contains(lastGoodPort) && !boots.Contains(lastGoodPort))
                {
                    candidates.Remove(lastGoodPort);
                    candidates.Insert(0, lastGoodPort);
                }
            }

            LinkState result = LinkState.Searching;
            string resultPort = "";
            foreach (string name in candidates)
            {
                if (stop || Paused || !Enabled) return false;
                int tries;
                silent.TryGetValue(name, out tries);
                if (tries >= SilentTries) { result = LinkState.NoReply; resultPort = name; continue; }
                try
                {
                    OpenPort(name);
                    string pong = null;
                    for (int i = 0; i < 3 && pong == null; i++) pong = Transact("PING", 300, "PONG");
                    if (pong != null)
                    {
                        silent.Remove(name);
                        portName = lastGoodPort = name;
                        int bar = pong.IndexOf('|');
                        SetState(LinkState.Connected, name, bar >= 0 ? pong.Substring(bar + 1) : "?");
                        return true;
                    }
                    silent[name] = ++tries;
                    if (tries >= SilentTries)
                    {
                        result = LinkState.NoReply;
                        resultPort = name;
                        if (apps.Contains(name)) ReportMissing(name, false);
                    }
                }
                catch (UnauthorizedAccessException) { result = LinkState.PortBusy; resultPort = name; }
                catch (Exception) { }
                ClosePort();
            }

            // Ein Pro Micro ohne Programm bleibt dauerhaft im Bootloader.
            string boot = boots.Count > 0 ? boots[0] : null;
            if (boot != bootPort)
            {
                bootPort = boot;
                bootSeen.Restart();
            }
            else if (boot != null && bootSeen.ElapsedMilliseconds >= BootloaderMs)
            {
                result = LinkState.Bootloader;
                resultPort = boot;
                ReportMissing(boot, true);
            }
            SetState(result, resultPort, "");
            return false;
        }

        void ReportMissing(string name, bool blank)
        {
            Post(delegate { if (FirmwareMissing != null) FirmwareMissing(name, blank); });
        }

        void OpenPort(string name)
        {
            port = new SerialPort(name, 115200, Parity.None, 8, StopBits.One);
            port.NewLine = "\n";
            port.Encoding = Encoding.ASCII;
            port.WriteTimeout = 500;
            port.ReadTimeout = 300;
            port.DtrEnable = true;               // sonst sendet der Pro Micro nichts
            port.RtsEnable = true;
            port.Open();
            // .NET-Eigenheit: Der Finalizer des Streams kann das Programm beenden,
            // wenn das USB-Kabel bei offenem Port gezogen wurde.
            GC.SuppressFinalize(port.BaseStream);
            Thread.Sleep(120);
        }

        void ClosePort()
        {
            SerialPort p = port;
            port = null;
            portName = null;
            if (p == null) return;
            if (testSent)
            {
                // Sonst liefe der Test noch eine Sekunde weiter
                testSent = false;
                try { p.Write("TEST|OFF\n"); Thread.Sleep(30); } catch (Exception) { }
            }
            try { p.Close(); } catch (Exception) { }
            try { p.Dispose(); } catch (Exception) { }
        }

        // Sendet einen Befehl und wartet auf eine passende Zeile. Zeilen von
        // frueheren, verspaeteten Antworten werden uebersprungen.
        string Transact(string command, int timeoutMs, params string[] accept)
        {
            port.DiscardInBuffer();
            port.Write(command + "\n");
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                port.ReadTimeout = Math.Max(20, timeoutMs - (int)sw.ElapsedMilliseconds);
                string line;
                try { line = port.ReadLine().Trim(); }
                catch (TimeoutException) { return null; }
                foreach (string a in accept) if (line.StartsWith(a, StringComparison.Ordinal)) return line;
            }
            return null;
        }

        void ParseLive(string line)
        {
            string[] parts = line.Split('|');
            if (parts.Length < 3) return;
            string[] v = parts[2].Split(',');
            if (v.Length < 20) return;
            int[] us = new int[20];
            for (int i = 0; i < 20; i++) if (!int.TryParse(v[i], out us[i])) return;
            string proto = parts[1];
            int state = parts.Length > 3 && parts[3] == "1" ? 1 : 0;
            Post(delegate { if (LiveReceived != null) LiveReceived(proto, us, state); });
        }
    }

    // ======================================================================
    // COM-Ports
    // ======================================================================
    static class Ports
    {
        // USB-Kennungen von 5-V/16-MHz-Boards mit ATmega32U4. Die 3,3-V-Version des
        // Pro Micro (VID_1B4F, PID_9203/9204) fehlt absichtlich: Die Firmware ist fuer
        // 16 MHz gebaut, danach waere das Board per USB nicht mehr erreichbar.
        static readonly string[] AppIds =
        {
            "VID_2341&PID_8036", "VID_2341&PID_8037", "VID_2341&PID_8237",
            "VID_2A03&PID_8036", "VID_2A03&PID_8037", "VID_1B4F&PID_9206"
        };
        static readonly string[] BootIds =
        {
            "VID_2341&PID_0036", "VID_2341&PID_0037", "VID_2341&PID_0237",
            "VID_2A03&PID_0036", "VID_2A03&PID_0037", "VID_1B4F&PID_9205"
        };

        public static string[] List()
        {
            string[] p;
            try { p = SerialPort.GetPortNames(); } catch (Exception) { p = new string[0]; }
            List<string> unique = new List<string>();
            foreach (string s in p) if (!unique.Contains(s)) unique.Add(s);
            unique.Sort(delegate(string a, string b)
            {
                return a.Length != b.Length ? a.Length - b.Length : string.CompareOrdinal(a, b);
            });
            return unique.ToArray();
        }

        // Sucht unter den vorhandenen Ports die, hinter denen laut Windows gerade ein
        // passendes Board steckt. Fremde Geraete werden so nie angesprochen.
        public static void Scan(List<string> present, out List<string> apps, out List<string> boots)
        {
            apps = new List<string>();
            boots = new List<string>();
            try
            {
                // Liste der Geraete, die der USB-Seriell-Treiber gerade bedient
                using (RegistryKey live = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\usbser\Enum"))
                {
                    if (live == null) return;
                    foreach (string n in live.GetValueNames())
                    {
                        string instance = live.GetValue(n) as string; // USB\VID_2341&PID_8036&MI_00\...
                        if (instance == null) continue;
                        bool app = Matches(instance, AppIds), boot = Matches(instance, BootIds);
                        if (!app && !boot) continue;
                        using (RegistryKey par = Registry.LocalMachine.OpenSubKey(
                            @"SYSTEM\CurrentControlSet\Enum\" + instance + @"\Device Parameters"))
                        {
                            string port = par == null ? null : par.GetValue("PortName") as string;
                            if (port == null || !present.Contains(port)) continue;
                            List<string> list = app ? apps : boots;
                            if (!list.Contains(port)) list.Add(port);
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        static bool Matches(string instance, string[] ids)
        {
            foreach (string id in ids)
                if (instance.StartsWith(@"USB\" + id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    // ======================================================================
    // Firmware uebertragen: spricht direkt mit dem Bootloader des Pro Micro
    // (Caterina, Protokoll AVR109). Weder Arduino IDE noch avrdude noetig.
    // ======================================================================
    class FlashException : Exception
    {
        public FlashException(string message) : base(message) { }
    }

    // Port zum Bootloader ueber die Windows-Schnittstelle. .NET-SerialPort geht hier
    // nicht: Beim Oeffnen setzt es DTR/RTS, dieser Bootloader lehnt das ab, und
    // .NET bricht ab ("Ein an das System angeschlossenes Geraet funktioniert nicht").
    sealed class BootPort : IDisposable
    {
        const uint GenericReadWrite = 0xC0000000, OpenExisting = 3;

        [StructLayout(LayoutKind.Sequential)]
        struct Dcb
        {
            public uint Length, BaudRate, Flags;
            public ushort Reserved, XonLimit, XoffLimit;
            public byte ByteSize, Parity, StopBits, XonChar, XoffChar, ErrorChar, EofChar, EvtChar;
            public ushort Reserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct CommTimeouts
        {
            public uint ReadInterval, ReadMultiplier, ReadConstant, WriteMultiplier, WriteConstant;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security,
            uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetCommState(SafeFileHandle port, ref Dcb dcb);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetCommTimeouts(SafeFileHandle port, ref CommTimeouts timeouts);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(SafeFileHandle port, byte[] buffer, int length, out int done, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteFile(SafeFileHandle port, byte[] buffer, int length, out int done, IntPtr overlapped);

        readonly SafeFileHandle handle;

        BootPort(SafeFileHandle handle) { this.handle = handle; }

        public static BootPort Open(string port)
        {
            // Direkt nach dem Anmelden ist der Port unter Windows kurz noch gesperrt.
            for (int i = 0; ; i++)
            {
                SafeFileHandle h = CreateFile(@"\\.\" + port, GenericReadWrite, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                int error = Marshal.GetLastWin32Error();
                if (!h.IsInvalid)
                {
                    CommTimeouts t = new CommTimeouts();
                    t.ReadConstant = 2000;
                    t.WriteConstant = 2000;
                    if (SetCommTimeouts(h, ref t))
                    {
                        Dcb d = new Dcb();
                        d.Length = (uint)Marshal.SizeOf(typeof(Dcb));
                        d.BaudRate = 57600;
                        d.Flags = 1;         // nur fBinary; DTR und RTS bleiben unberuehrt
                        d.ByteSize = 8;
                        // Fehler ist hier egal: Ueber USB hat die Baudrate keine Wirkung,
                        // und ob der Bootloader antwortet, prueft der erste Befehl.
                        SetCommState(h, ref d);
                        return new BootPort(h);
                    }
                    error = Marshal.GetLastWin32Error();
                }
                h.Dispose();
                if (i >= 15) throw new Win32Exception(error);
                Thread.Sleep(150);
            }
        }

        public void Write(byte[] data)
        {
            int done;
            if (!WriteFile(handle, data, data.Length, out done, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (done != data.Length) throw new IOException(L.T("keine Antwort vom Bootloader"));
        }

        // Wartet hoechstens 2 s; leer = nichts gekommen.
        public byte[] Read(int length)
        {
            byte[] buffer = new byte[length];
            int done;
            if (!ReadFile(handle, buffer, length, out done, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
            Array.Resize(ref buffer, done);
            return buffer;
        }

        public void Dispose() { handle.Dispose(); }
    }

    static class Flasher
    {
        public const int AppSize = 0x7000; // darueber liegt der Bootloader
        const int Page = 128;

        // Liest eine Intel-HEX-Datei und prueft jede Zeile.
        public static byte[] ParseHex(TextReader reader)
        {
            byte[] image = new byte[AppSize];
            for (int i = 0; i < image.Length; i++) image[i] = 0xFF;
            int end = 0, baseAddress = 0;
            bool complete = false;
            string line;
            while (!complete && (line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0) continue;
                if (line[0] != ':' || line.Length < 11 || line.Length % 2 == 0) throw new FlashException(L.T("Die Firmware-Datei ist beschädigt."));
                byte[] b = new byte[(line.Length - 1) / 2];
                int sum = 0;
                for (int i = 0; i < b.Length; i++)
                {
                    if (!byte.TryParse(line.Substring(1 + 2 * i, 2), System.Globalization.NumberStyles.AllowHexSpecifier,
                        System.Globalization.CultureInfo.InvariantCulture, out b[i])) throw new FlashException(L.T("Die Firmware-Datei ist beschädigt."));
                    sum += b[i];
                }
                if ((sum & 0xFF) != 0 || b.Length != b[0] + 5) throw new FlashException(L.T("Die Firmware-Datei ist beschädigt."));
                int address = baseAddress + (b[1] << 8 | b[2]);
                switch (b[3])
                {
                    case 0:
                        if (address + b[0] > AppSize) throw new FlashException(L.T("Die Firmware ist zu groß für den Pro Micro."));
                        Array.Copy(b, 4, image, address, b[0]);
                        end = Math.Max(end, address + b[0]);
                        break;
                    case 1: complete = true; break;
                    case 2: baseAddress = (b[4] << 8 | b[5]) << 4; break;
                    case 4: baseAddress = (b[4] << 8 | b[5]) << 16; break;
                }
            }
            if (!complete || end < 256 || (image[0] == 0xFF && image[1] == 0xFF)) throw new FlashException(L.T("Die Firmware-Datei ist unvollständig."));
            byte[] result = new byte[(end + Page - 1) / Page * Page];
            Array.Copy(image, result, result.Length);
            return result;
        }

        // Die erste Seite wird zuerst geloescht und zuletzt geschrieben. Bricht etwas
        // ab, bleibt der Pro Micro dadurch im Bootloader und kann neu bespielt werden.
        public static void Write(string port, byte[] image, Action<string> log, Action<int> progress)
        {
            using (BootPort p = BootPort.Open(port))
            {
                if (Encoding.ASCII.GetString(Ask(p, 7, (byte)'S')) != "CATERIN")
                    throw new FlashException(L.F("Auf {0} antwortet kein Pro-Micro-Bootloader. Es wurde nichts verändert.", port));
                byte[] sig = Ask(p, 3, (byte)'s');
                if (sig[0] != 0x87 || sig[1] != 0x95 || sig[2] != 0x1E)
                    throw new FlashException(L.T("Das Board hat keinen ATmega32U4. Es wurde nichts verändert."));
                byte[] block = Ask(p, 3, (byte)'b');
                if (block[0] != 'Y' || (block[1] << 8 | block[2]) != Page)
                    throw new FlashException(L.T("Unbekannte Bootloader-Version. Es wurde nichts verändert."));
                Command(p, (byte)'P');

                int pages = image.Length / Page, step = 0;
                log(L.F("Schreibe {0} Byte …", image.Length));
                byte[] blank = new byte[Page];
                for (int i = 0; i < Page; i++) blank[i] = 0xFF;
                WritePage(p, 0, blank, 0);
                for (int n = 1; n < pages; n++)
                {
                    WritePage(p, n * Page, image, n * Page);
                    progress(++step * 100 / (2 * pages));
                }
                log(L.T("Prüfe …"));
                for (int n = 1; n < pages; n++)
                {
                    VerifyPage(p, n * Page, image);
                    progress(++step * 100 / (2 * pages));
                }
                WritePage(p, 0, image, 0);
                VerifyPage(p, 0, image);
                progress(100);
                Command(p, (byte)'L');
                Command(p, (byte)'E'); // startet das neue Programm
            }
        }

        // Der Bootloader nimmt immer nur einen Befehl pro Paket an, deshalb wird
        // jede Antwort abgewartet, bevor der naechste folgt.
        static byte[] Ask(BootPort p, int replyLength, params byte[] command)
        {
            p.Write(command);
            byte[] reply = new byte[replyLength];
            int got = 0;
            while (got < replyLength)
            {
                byte[] part = p.Read(replyLength - got);
                if (part.Length == 0) throw new IOException(L.T("keine Antwort vom Bootloader"));
                Array.Copy(part, 0, reply, got, part.Length);
                got += part.Length;
            }
            return reply;
        }

        static void Command(BootPort p, params byte[] command)
        {
            if (Ask(p, 1, command)[0] != 13) throw new FlashException(L.T("Der Bootloader hat einen Befehl abgelehnt."));
        }

        static void SetAddress(BootPort p, int address)
        {
            Command(p, (byte)'A', (byte)(address >> 9), (byte)(address >> 1));
        }

        static void WritePage(BootPort p, int address, byte[] data, int offset)
        {
            SetAddress(p, address);
            byte[] c = new byte[4 + Page];
            c[0] = (byte)'B';
            c[1] = 0;
            c[2] = Page;
            c[3] = (byte)'F';
            Array.Copy(data, offset, c, 4, Page);
            Command(p, c);
        }

        static void VerifyPage(BootPort p, int address, byte[] image)
        {
            SetAddress(p, address);
            byte[] back = Ask(p, Page, (byte)'g', 0, Page, (byte)'F');
            for (int i = 0; i < Page; i++)
                if (back[i] != image[address + i]) throw new FlashException(L.F("Prüfung fehlgeschlagen bei Adresse {0}.", address + i));
        }
    }

    // ======================================================================
    // Bedienelemente
    // ======================================================================

    // Ersetzt den Windows-Fortschrittsbalken. Der animiert steigende Werte
    // langsam und springt bei fallenden sofort.
    class LiveBar : Control
    {
        public const int MinUs = 850, MaxUs = 2150;
        int us;
        bool signal, active = true;

        public LiveBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public void Set(int newUs, bool hasSignal, bool isActive)
        {
            if (newUs == us && hasSignal == signal && isActive == active) return;
            us = newUs;
            signal = hasSignal;
            active = isActive;
            Invalidate();
        }

        float X(int v) { return (Width - 1) * (v - MinUs) / (float)(MaxUs - MinUs); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent.BackColor);
            int h = Math.Max(6, Height / 2);
            int y = (Height - h) / 2;
            using (SolidBrush b = new SolidBrush(active ? Theme.Input : Color.FromArgb(33, 39, 50)))
                g.FillRectangle(b, 0, y, Width, h);
            if (us > 0)
            {
                int v = Math.Max(MinUs, Math.Min(MaxUs, us));
                float mid = X(1500), x = X(v);
                Color c = !signal || !active ? Theme.Dim : Theme.BlueBar;
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillRectangle(b, Math.Min(mid, x), y, Math.Abs(x - mid), h);
                    float w = Math.Max(3f, Height / 6f);
                    g.FillRectangle(b, Math.Max(0, Math.Min(Width - w, x - w / 2)), 1, w, Height - 2);
                }
            }
            using (Pen p = new Pen(Theme.Line))
                foreach (int t in new int[] { 1000, 1500, 2000 })
                    g.DrawLine(p, X(t), y, X(t), y + h);
        }
    }

    // Regler fuer den Test. Value ist das Ziel, Current der gerade gesendete Impuls.
    class TestSlider : Control
    {
        public const int Step = 5;
        int target, current, low = LiveBar.MinUs, high = LiveBar.MaxUs;
        public event EventHandler Moved;    // nur bei Bedienung durch den Nutzer

        public TestSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public int Value { get { return target; } set { if (target != value) { target = value; Invalidate(); } } }
        public int Current { get { return current; } set { if (current != value) { current = value; Invalidate(); } } }

        public void SetRange(int lo, int hi)
        {
            if (lo == low && hi == high) return;
            low = lo;
            high = hi;
            Invalidate();
        }

        float X(int v) { return 6 + (Width - 13) * (v - LiveBar.MinUs) / (float)(LiveBar.MaxUs - LiveBar.MinUs); }

        void Pick(int v)
        {
            v = Math.Max(LiveBar.MinUs, Math.Min(LiveBar.MaxUs, v));
            Value = v;
            if (Moved != null) Moved(this, EventArgs.Empty);
        }

        void PickAt(int x)
        {
            float us = LiveBar.MinUs + (x - 6) * (LiveBar.MaxUs - LiveBar.MinUs) / (float)Math.Max(1, Width - 13);
            Pick((int)Math.Round(us / Step) * Step);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            PickAt(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left && Focused && Capture) PickAt(e.X);
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Pick((target > 0 ? target : 1500) - Step);
            if (e.KeyCode == Keys.Right) Pick((target > 0 ? target : 1500) + Step);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent.BackColor);
            int h = Math.Max(6, Height / 3), y = (Height - h) / 2;
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.Input : Color.FromArgb(33, 39, 50))) g.FillRectangle(b, 6, y, Width - 12, h);
            // Bereich zwischen den Endpunkten
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.Line : Theme.Input)) g.FillRectangle(b, X(low), y, X(high) - X(low), h);
            using (Pen p = new Pen(Theme.Dim)) g.DrawLine(p, X(1500), y - 2, X(1500), y + h + 1);
            if (current > 0)
                using (SolidBrush b = new SolidBrush(Theme.BlueBar))
                    g.FillRectangle(b, Math.Min(X(1500), X(current)), y, Math.Abs(X(current) - X(1500)), h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Height / 2f - 2, x = X(target > 0 ? target : 1500);
            x = Math.Max(r, Math.Min(Width - 1 - r, x));
            using (SolidBrush b = new SolidBrush(!Enabled ? Theme.Dim : target > 0 ? Color.White : Theme.Muted))
                g.FillEllipse(b, x - r + 1, Height / 2f - r + 1, 2 * r - 2, 2 * r - 2);
            if (Focused)
                using (Pen p = new Pen(Theme.BlueBar, 1.6f)) g.DrawEllipse(p, x - r, Height / 2f - r, 2 * r, 2 * r);
        }
    }

    class DarkCombo : ComboBox
    {
        bool warn;
        public bool Warn { get { return warn; } set { if (warn != value) { warn = value; Invalidate(); } } }

        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Input;
            ForeColor = Theme.Text;
            ItemHeight = 20;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush b = new SolidBrush(sel ? Theme.Blue : Theme.Input)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, L.T(GetItemText(Items[e.Index])), Font, e.Bounds, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        // Mausrad ueber einer geschlossenen Liste wuerde die Belegung unbemerkt aendern.
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            HandledMouseEventArgs h = e as HandledMouseEventArgs;
            if (!DroppedDown && h != null) { h.Handled = true; return; }
            base.OnMouseWheel(e);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x000F) return; // WM_PAINT: geschlossenen Zustand selbst zeichnen
            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                Rectangle r = new Rectangle(0, 0, Width, Height);
                Color text = Enabled ? Theme.Text : Theme.Dim;
                using (SolidBrush b = new SolidBrush(Enabled ? Theme.Input : Theme.Panel)) g.FillRectangle(b, r);
                using (Pen p = new Pen(warn ? Theme.Red : (Focused ? Theme.BlueBar : Theme.Line)))
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                int a = Math.Max(4, Height / 6), cx = Width - Height / 2, cy = Height / 2;
                Rectangle t = new Rectangle(6, 0, Width - Height - 6, Height);
                TextRenderer.DrawText(g, SelectedItem == null ? "" : L.T(GetItemText(SelectedItem)), Font, t, text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen p = new Pen(text, 1.6f))
                    g.DrawLines(p, new Point[] { new Point(cx - a, cy - a / 2), new Point(cx, cy + a / 2), new Point(cx + a, cy - a / 2) });
            }
        }
    }

    // Windows zeichnet deaktivierte Knoepfe auf dunklem Grund kaum lesbar.
    class FlatButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled) { base.OnPaint(e); return; }
            e.Graphics.Clear(Theme.Input);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Theme.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // Schmaler Knopf: Windows laesst den Text sonst weg, wenn der Rand zu breit ist.
    class SmallButton : FlatButton
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Enabled) { base.OnPaint(e); return; }
            bool hover = ClientRectangle.Contains(PointToClient(MousePosition));
            e.Graphics.Clear(hover ? FlatAppearance.MouseOverBackColor : BackColor);
            if (Focused) using (Pen p = new Pen(Theme.BlueBar)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    class ProgressLine : Control
    {
        int percent;
        public ProgressLine()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            TabStop = false;
        }
        public int Percent { get { return percent; } set { percent = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Input);
            using (SolidBrush b = new SolidBrush(percent == 100 ? Theme.Green : Theme.BlueBar))
                e.Graphics.FillRectangle(b, 0, 0, Width * percent / 100, Height);
        }
    }

    class StatusDot : Control
    {
        public StatusDot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            TabStop = false;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(ForeColor)) e.Graphics.FillEllipse(b, 1, 1, Width - 3, Height - 3);
        }
    }

    // Eintrag fuer Auswahllisten: Anzeigetext + Zahl
    class Option
    {
        public readonly int Value;
        readonly string text;
        public Option(int value, string text) { Value = value; this.text = text; }
        public override string ToString() { return L.T(text); }
    }

    // ======================================================================
    // Hauptfenster
    // ======================================================================
    public class MainForm : Form
    {
        const int Rows = 12;
        const string AutoPort = "Automatisch";
        const string CurrentFirmware = "RCE_V3.4";
        const string FirmwareV30 = "RCE_V2"; // so melden sich alle Staende bis v3.0
        const string FirmwareV32 = "RCE_V3.2";
        const string FirmwareV33 = "RCE_V3.3";
        static readonly int[] DefaultPins = { 2, 3, 4, 5, 6, 7, 8, 9, 10, 14, 15, 16 };

        readonly DeviceLink link;
        readonly System.Windows.Forms.Timer portTimer = new System.Windows.Forms.Timer();

        StatusDot dot;
        Label lblStatus, lblSignal, lblHint;
        DarkCombo cmbPort, cmbCount, cmbFailsafe, cmbTravel, cmbSbus;
        Button btnConnect, btnNavOut, btnNavTest, btnNavFw, btnSave, btnReload, btnDefaults;
        Panel pageOut, pageTest, pageFw, pageFoot;
        readonly Panel[] rowPanel = new Panel[Rows];
        readonly Label[] rowName = new Label[Rows], rowUs = new Label[Rows];
        readonly DarkCombo[] rowPin = new DarkCombo[Rows], rowCh = new DarkCombo[Rows];
        readonly DarkCombo[] rowDir = new DarkCombo[Rows], rowTrim = new DarkCombo[Rows];
        readonly LiveBar[] rowBar = new LiveBar[Rows];
        // Seite "Endpunkte und Test"
        readonly Label[] testName = new Label[Rows], testUs = new Label[Rows];
        readonly DarkCombo[] rowMin = new DarkCombo[Rows], rowMax = new DarkCombo[Rows], rowFs = new DarkCombo[Rows];
        readonly TestSlider[] slider = new TestSlider[Rows];
        readonly Button[] useMin = new Button[Rows], useMax = new Button[Rows], useFs = new Button[Rows];
        readonly System.Windows.Forms.Timer testTimer = new System.Windows.Forms.Timer();
        Button btnTest, btnCentre, btnSweep;
        Label lblTest;
        bool testing, sweeping, testConfirmed;
        double sweepPhase;
        TextBox txtSketch, txtCli, txtLog;
        Button btnFlash, btnFlashFile, btnFlashSketch;
        ProgressLine progress;
        Label lblProgress;
        readonly List<string> asked = new List<string>(); // Ports, zu denen schon gefragt wurde

        LinkState linkState = LinkState.Off;
        string firmware = "", linkPort = "";
        // Was der Expander kennt: 0 = nur Belegung (bis 3.2), 1 = dazu Servoweg, S.BUS,
        // Richtung und Mitte (3.3), 2 = dazu Endpunkte, Failsafe je Ausgang und Test (3.4)
        int level = 2;
        string boardConfig;   // zuletzt vom Expander gelesene oder dort gespeicherte Konfiguration
        bool recheck;         // Vergleich nachholen, sobald die offene Frage beantwortet ist
        bool loading, dirty, flashing, asking, portListUpdating;
        int[] live = new int[20];
        string proto = "";
        bool failsafe;

        public MainForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            L.Load();
            L.Bind(this, "RC Expander Konfigurator");
            LoadIcon();
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            ClientSize = new Size(900, 690);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            loading = true;
            BuildHeader();
            BuildOutputsPage();
            BuildTestPage();
            BuildFooter();
            BuildFirmwarePage();
            loading = false;
            ShowPage(0);
            RefreshPortList();
            FindTools();
            UpdateRows();

            link = new DeviceLink(this);
            link.StateChanged += OnLinkState;
            link.LiveReceived += OnLive;
            link.FirmwareMissing += OnFirmwareMissing;
            link.TestRefused += OnTestRefused;
            testTimer.Interval = 50;
            testTimer.Tick += delegate { TestTick(); };
            portTimer.Interval = 1000;
            portTimer.Tick += delegate { RefreshPortList(); };
        }

        // Symbol fuer Fenster und Taskleiste; ohne Symbol laeuft die App trotzdem
        void LoadIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    if (s != null) Icon = new Icon(s);
            }
            catch (Exception) { }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Kleine Bildschirme mit hoher Skalierung: Fenster einpassen, Rest scrollt
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Height > area.Height || Width > area.Width)
            {
                AutoScroll = true;
                Bounds = new Rectangle(area.Left, area.Top, Math.Min(Width + 20, area.Width), Math.Min(Height, area.Height));
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            OnLinkState(LinkState.Searching, "", "");
            link.Start();
            portTimer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (flashing)
            {
                MessageBox.Show(this, L.T("Die Firmware wird gerade aufgespielt. Bitte warten, bis das fertig ist."), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
            else if (dirty && linkState == LinkState.Connected &&
                     MessageBox.Show(this, L.T("Die Änderungen sind noch nicht auf dem Expander gespeichert. Trotzdem beenden?"), Text,
                         MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                e.Cancel = true;
            }
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                StopTest();
                portTimer.Stop();
                link.Stop();
            }
        }

        // ---- Aufbau --------------------------------------------------------
        static Label MakeLabel(Control parent, string text, int x, int y, int w, int h, Color color)
        {
            Label l = new Label();
            L.Bind(l, text);
            l.SetBounds(x, y, w, h);
            l.ForeColor = color;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.AutoEllipsis = true;
            parent.Controls.Add(l);
            return l;
        }

        static Button MakeButton(Control parent, string text, int x, int y, int w, int h, Color back, EventHandler click)
        {
            Button b = w < 60 ? new SmallButton() : new FlatButton();
            L.Bind(b, text);
            b.SetBounds(x, y, w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
            b.BackColor = back;
            b.ForeColor = Color.White;
            b.UseVisualStyleBackColor = false;
            b.Click += click;
            parent.Controls.Add(b);
            return b;
        }

        static DarkCombo MakeCombo(Control parent, int x, int y, int w)
        {
            DarkCombo c = new DarkCombo();
            c.SetBounds(x, y, w, 26);
            parent.Controls.Add(c);
            return c;
        }

        static Panel MakePanel(Control parent, int x, int y, int w, int h, Color back)
        {
            Panel p = new Panel();
            p.SetBounds(x, y, w, h);
            p.BackColor = back;
            parent.Controls.Add(p);
            return p;
        }

        void BuildHeader()
        {
            Panel head = MakePanel(this, 0, 0, 900, 60, Theme.Panel);
            dot = new StatusDot();
            dot.SetBounds(20, 23, 14, 14);
            head.Controls.Add(dot);
            lblStatus = MakeLabel(head, "", 42, 10, 520, 22, Theme.Text);
            lblStatus.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lblSignal = MakeLabel(head, "", 42, 32, 520, 20, Theme.Muted);
            MakeLabel(head, "Port", 574, 17, 36, 26, Theme.Muted);
            cmbPort = MakeCombo(head, 612, 17, 130);
            cmbPort.SelectedIndexChanged += delegate
            {
                if (portListUpdating || link == null) return;
                string p = cmbPort.SelectedItem as string;
                link.WantedPort = p == AutoPort ? null : p;
                SetConnectWanted(true);
            };
            btnConnect = MakeButton(head, "Suche stoppen", 754, 15, 126, 30, Theme.Input,
                delegate { SetConnectWanted(!link.Enabled); });

            btnNavOut = MakeButton(this, "Ausgänge", 20, 72, 120, 32, Theme.Input, delegate { ShowPage(0); });
            btnNavTest = MakeButton(this, "Endpunkte und Test", 146, 72, 160, 32, Theme.Input, delegate { ShowPage(1); });
            btnNavFw = MakeButton(this, "Firmware", 312, 72, 120, 32, Theme.Input, delegate { ShowPage(2); });
            DarkCombo lang = MakeCombo(this, 770, 75, 110);
            lang.Items.Add("Deutsch");
            lang.Items.Add("English");
            lang.SelectedIndex = L.English ? 1 : 0;
            lang.SelectedIndexChanged += delegate { SetLanguage(lang.SelectedIndex == 1); };
            pageOut = MakePanel(this, 0, 110, 900, 512, Theme.Back);
            pageTest = MakePanel(this, 0, 110, 900, 512, Theme.Back);
            pageFoot = MakePanel(this, 0, 622, 900, 68, Theme.Back);
            pageFw = MakePanel(this, 0, 110, 900, 580, Theme.Back);
        }

        // 0 = Ausgaenge, 1 = Endpunkte und Test, 2 = Firmware
        void ShowPage(int page)
        {
            if (page != 1) StopTest();
            pageOut.Visible = page == 0;
            pageTest.Visible = page == 1;
            pageFw.Visible = page == 2;
            pageFoot.Visible = page != 2;
            Button[] nav = { btnNavOut, btnNavTest, btnNavFw };
            for (int i = 0; i < nav.Length; i++)
            {
                nav[i].BackColor = i == page ? Theme.Blue : Theme.Input;
                nav[i].FlatAppearance.MouseOverBackColor = nav[i].BackColor;
            }
            if (link != null) link.LiveWanted = page != 2;
        }

        void BuildOutputsPage()
        {
            Panel top = MakePanel(pageOut, 20, 0, 860, 66, Theme.Panel);
            MakeLabel(top, "Aktive Ausgänge", 14, 6, 130, 20, Theme.Muted);
            cmbCount = MakeCombo(top, 14, 29, 130);
            for (int i = 1; i <= Rows; i++) cmbCount.Items.Add(new Option(i, i == 1 ? "1 Ausgang" : i + " Ausgänge"));
            cmbCount.SelectedIndex = 4;
            MakeLabel(top, "Bei Signalverlust", 160, 6, 220, 20, Theme.Muted);
            cmbFailsafe = MakeCombo(top, 160, 29, 220);
            cmbFailsafe.Items.Add(new Option(1, "Letzte Position halten"));
            cmbFailsafe.Items.Add(new Option(0, "Auf Mitte fahren (1500 µs)"));
            cmbFailsafe.Items.Add(new Option(PerOutput, "Je Ausgang verschieden"));
            cmbFailsafe.SelectedIndex = 0;
            MakeLabel(top, "Servoweg (Spektrum)", 396, 6, 210, 20, Theme.Muted);
            cmbTravel = MakeCombo(top, 396, 29, 210);
            cmbTravel.Items.Add(new Option(400, "1100–1900 µs (Standard)"));
            cmbTravel.Items.Add(new Option(500, "1000–2000 µs"));
            cmbTravel.SelectedIndex = 0;
            MakeLabel(top, "Futaba S.BUS", 622, 6, 224, 20, Theme.Muted);
            cmbSbus = MakeCombo(top, 622, 29, 224);
            cmbSbus.Items.Add(new Option(0, "Aus"));
            cmbSbus.Items.Add(new Option(1, "An (Inverter nötig)"));
            cmbSbus.SelectedIndex = 0;
            foreach (DarkCombo c in new DarkCombo[] { cmbCount, cmbTravel, cmbSbus })
                c.SelectedIndexChanged += delegate { Edited(); };
            cmbFailsafe.SelectedIndexChanged += delegate { FailsafeForAll(); };

            string[] heads = { "Ausgang", "Pin am Pro Micro", "Kanal", "Richtung", "Mitte", "Signal vom Empfänger" };
            int[] hx = { 34, 118, 272, 380, 496, 606 }, hw = { 80, 146, 100, 108, 96, 200 };
            for (int i = 0; i < heads.Length; i++) MakeLabel(pageOut, heads[i], hx[i], 70, hw[i], 22, Theme.Muted);

            Option[] pins =
            {
                new Option(2, "Pin 2"), new Option(3, "Pin 3"), new Option(4, "Pin 4"), new Option(5, "Pin 5"),
                new Option(6, "Pin 6"), new Option(7, "Pin 7"), new Option(8, "Pin 8"), new Option(9, "Pin 9"),
                new Option(10, "Pin 10"), new Option(14, "Pin 14 (MISO)"), new Option(15, "Pin 15 (SCLK)"),
                new Option(16, "Pin 16 (MOSI)"), new Option(18, "Pin 18 (A0)"), new Option(19, "Pin 19 (A1)"),
                new Option(20, "Pin 20 (A2)"), new Option(21, "Pin 21 (A3)")
            };
            for (int i = 0; i < Rows; i++)
            {
                Panel p = rowPanel[i] = MakePanel(pageOut, 20, 94 + i * 35, 860, 32, Theme.Panel);
                rowName[i] = MakeLabel(p, "Servo " + (i + 1), 14, 3, 80, 26, Theme.Text);
                rowName[i].Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                rowPin[i] = MakeCombo(p, 98, 3, 146);
                rowPin[i].Items.AddRange(pins);
                Select(rowPin[i], DefaultPins[i]);
                rowCh[i] = MakeCombo(p, 252, 3, 100);
                for (int c = 1; c <= 20; c++) rowCh[i].Items.Add(new Option(c, "Kanal " + c));
                Select(rowCh[i], 9 + i);
                rowDir[i] = MakeCombo(p, 360, 3, 108);
                rowDir[i].Items.Add(new Option(0, "Normal"));
                rowDir[i].Items.Add(new Option(1, "Umgekehrt"));
                rowDir[i].SelectedIndex = 0;
                rowTrim[i] = MakeCombo(p, 476, 3, 96);
                for (int t = TrimMax; t >= -TrimMax; t -= 5) rowTrim[i].Items.Add(TrimOption(t));
                Select(rowTrim[i], 0);
                foreach (DarkCombo c in new DarkCombo[] { rowPin[i], rowCh[i], rowDir[i], rowTrim[i] })
                    c.SelectedIndexChanged += delegate { Edited(); };
                rowBar[i] = new LiveBar();
                rowBar[i].SetBounds(586, 6, 186, 20);
                p.Controls.Add(rowBar[i]);
                rowUs[i] = MakeLabel(p, "–", 778, 3, 72, 26, Theme.Text);
                rowUs[i].TextAlign = ContentAlignment.MiddleRight;
            }

        }

        void BuildFooter()
        {
            lblHint = MakeLabel(pageFoot, "", 20, 2, 860, 24, Theme.Muted);
            MakeButton(pageFoot, "Aus Datei laden", 20, 30, 126, 30, Theme.Input, delegate { ImportFile(); });
            MakeButton(pageFoot, "In Datei sichern", 154, 30, 126, 30, Theme.Input, delegate { ExportFile(); });
            Button order = null;
            order = MakeButton(pageFoot, "Pins ordnen …", 288, 30, 126, 30, Theme.Input, delegate { PinMenu(order); });
            btnReload = MakeButton(pageFoot, "Neu laden", 440, 30, 100, 30, Theme.Input, delegate { ReloadClicked(); });
            btnDefaults = MakeButton(pageFoot, "Werkseinstellung", 548, 30, 140, 30, Theme.Input, delegate { DefaultsClicked(); });
            btnSave = MakeButton(pageFoot, "Auf Expander speichern", 696, 30, 184, 30, Theme.Blue, delegate { SaveClicked(); });
        }

        static Option[] PulseOptions(int from, int to, params Option[] first)
        {
            List<Option> l = new List<Option>(first);
            for (int us = from; us <= to; us += TestSlider.Step) l.Add(PulseOption(us));
            return l.ToArray();
        }

        static Option PulseOption(int us) { return new Option(us, us + " µs"); }

        void BuildTestPage()
        {
            Panel top = MakePanel(pageTest, 20, 0, 860, 66, Theme.Panel);
            btnTest = MakeButton(top, "Test starten", 14, 17, 130, 32, Theme.Blue, delegate { if (testing) StopTest(); else StartTest(); });
            btnCentre = MakeButton(top, "Alle auf Mitte", 152, 17, 120, 32, Theme.Input, delegate { CentreAll(); });
            btnSweep = MakeButton(top, "Alle langsam bewegen", 280, 17, 170, 32, Theme.Input, delegate { ToggleSweep(); });
            lblTest = MakeLabel(top, "", 466, 6, 384, 54, Theme.Muted);

            string[] heads = { "Ausgang", "Kleinster Impuls", "Größter Impuls", "Failsafe", "Test (langsam)", "Übernehmen als" };
            int[] hx = { 34, 118, 230, 342, 462, 748 }, hw = { 80, 110, 110, 110, 200, 132 };
            for (int i = 0; i < heads.Length; i++) MakeLabel(pageTest, heads[i], hx[i], 70, hw[i], 22, Theme.Muted);
            for (int n = 0; n < Rows; n++)
            {
                int i = n; // eigene Variable je Zeile fuer die Klick-Funktionen
                Panel p = MakePanel(pageTest, 20, 94 + i * 35, 860, 32, Theme.Panel);
                testName[i] = MakeLabel(p, "Servo " + (i + 1), 14, 3, 80, 26, Theme.Text);
                testName[i].Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                rowMin[i] = MakeCombo(p, 98, 3, 104);
                rowMin[i].Items.AddRange(PulseOptions(LiveBar.MinUs, 1500, new Option(0, "Standard")));
                rowMax[i] = MakeCombo(p, 210, 3, 104);
                rowMax[i].Items.AddRange(PulseOptions(1500, LiveBar.MaxUs, new Option(0, "Standard")));
                rowFs[i] = MakeCombo(p, 322, 3, 104);
                rowFs[i].Items.AddRange(PulseOptions(LiveBar.MinUs, LiveBar.MaxUs, new Option(FsHold, "Halten"), new Option(FsCentre, "Mitte")));
                foreach (DarkCombo c in new DarkCombo[] { rowMin[i], rowMax[i], rowFs[i] })
                {
                    c.SelectedIndex = 0;
                    c.DropDownHeight = 240;
                    c.SelectedIndexChanged += delegate { if (!loading) { SyncFailsafe(); Edited(); } };
                }
                slider[i] = new TestSlider();
                slider[i].SetBounds(440, 5, 206, 22);
                slider[i].Moved += delegate { sweeping = false; ShowTest(); };
                p.Controls.Add(slider[i]);
                testUs[i] = MakeLabel(p, "–", 650, 3, 68, 26, Theme.Text);
                testUs[i].TextAlign = ContentAlignment.MiddleRight;
                useMin[i] = MakeButton(p, "Min", 728, 4, 38, 24, Theme.Input, delegate { UsePosition(i, rowMin[i]); });
                useMax[i] = MakeButton(p, "Max", 769, 4, 38, 24, Theme.Input, delegate { UsePosition(i, rowMax[i]); });
                useFs[i] = MakeButton(p, "FS", 810, 4, 38, 24, Theme.Input, delegate { UsePosition(i, rowFs[i]); });
            }
        }

        const int PerOutput = 2;              // Eintrag "Je Ausgang verschieden"
        const int FsHold = 0, FsCentre = 1;   // wie in der Firmware, sonst Impuls in µs
        const int TrimMax = 200;

        static Option TrimOption(int us)
        {
            return new Option(us, (us > 0 ? "+" + us : us < 0 ? "−" + (-us) : "0") + " µs");
        }

        TextBox MakePathRow(Control parent, string label, int y, EventHandler browse)
        {
            MakeLabel(parent, label, 14, y, 110, 26, Theme.Muted);
            TextBox t = new TextBox();
            t.SetBounds(128, y + 1, 606, 24);
            t.BackColor = Theme.Input;
            t.ForeColor = Theme.Text;
            t.BorderStyle = BorderStyle.FixedSingle;
            parent.Controls.Add(t);
            MakeButton(parent, "Auswählen", 744, y - 1, 102, 28, Theme.Input, browse);
            return t;
        }

        void BuildFirmwarePage()
        {
            Panel a = MakePanel(pageFw, 20, 0, 860, 142, Theme.Panel);
            MakeLabel(a, "Expander-Firmware 3.4 aufspielen", 14, 6, 700, 24, Theme.Text).Font =
                new Font("Segoe UI", 10f, FontStyle.Bold);
            MakeLabel(a, "Ist in der App enthalten, die Arduino IDE wird nicht gebraucht. Die gespeicherte Belegung bleibt erhalten.",
                14, 32, 832, 24, Theme.Muted);
            btnFlash = MakeButton(a, "Jetzt aufspielen", 14, 64, 180, 32, Theme.Blue, delegate { FlashClicked(null); });
            btnFlashFile = MakeButton(a, "Andere .hex-Datei …", 204, 64, 180, 32, Theme.Input, delegate { FlashFileClicked(); });
            progress = new ProgressLine();
            progress.SetBounds(14, 114, 700, 8);
            a.Controls.Add(progress);
            lblProgress = MakeLabel(a, "", 726, 106, 120, 24, Theme.Muted);

            Panel b = MakePanel(pageFw, 20, 152, 860, 142, Theme.Panel);
            MakeLabel(b, "Eigenen Sketch kompilieren und aufspielen (über arduino-cli)", 14, 6, 700, 24, Theme.Text).Font =
                new Font("Segoe UI", 10f, FontStyle.Bold);
            txtSketch = MakePathRow(b, "Sketch-Ordner", 36, delegate { BrowseFolder(txtSketch); });
            txtCli = MakePathRow(b, "arduino-cli.exe", 68, delegate { BrowseFile(txtCli, "arduino-cli.exe|arduino-cli.exe"); });
            btnFlashSketch = MakeButton(b, "Kompilieren und aufspielen", 128, 102, 200, 30, Theme.Input, delegate { FlashSketch(); });

            MakeLabel(pageFw, "Vorher die rote Plus-Leitung zum Pro Micro trennen und den Propeller abnehmen.",
                20, 300, 860, 24, Theme.Amber);
            txtLog = new TextBox();
            txtLog.SetBounds(20, 328, 860, 238);
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = Color.FromArgb(14, 17, 22);
            txtLog.ForeColor = Theme.Text;
            txtLog.BorderStyle = BorderStyle.FixedSingle;
            txtLog.Font = new Font("Consolas", 9f);
            pageFw.Controls.Add(txtLog);
        }

        // ---- Auswahllisten -------------------------------------------------
        static void Select(DarkCombo c, int value)
        {
            for (int i = 0; i < c.Items.Count; i++)
                if (((Option)c.Items[i]).Value == value) { c.SelectedIndex = i; return; }
        }

        // Auch Zwischenwerte, die nicht in der Liste stehen, z. B. per Seriellem Monitor gesetzt
        static void SelectPulse(DarkCombo c, int value)
        {
            Select(c, value);
            if (Value(c) == value) return;
            c.Items.Add(PulseOption(value));
            Select(c, value);
        }

        static int Value(DarkCombo c) { return ((Option)c.SelectedItem).Value; }

        void Edited()
        {
            if (loading) return;
            dirty = true;
            UpdateRows();
        }

        // ---- Failsafe: eine Auswahl fuer alle oder je Ausgang ---------------
        void FailsafeForAll()
        {
            if (loading) return;
            int v = Value(cmbFailsafe);
            if (v == PerOutput)
            {
                SyncFailsafe();                // nur anzeigen, was wirklich eingestellt ist
                if (level >= 2) ShowPage(1);
                return;
            }
            SetAllFailsafe(v == 1 ? FsHold : FsCentre);
            Edited();
        }

        void SetAllFailsafe(int value)
        {
            bool before = loading;
            loading = true;
            for (int i = 0; i < Rows; i++) Select(rowFs[i], value);
            loading = before;
            SyncFailsafe();
        }

        bool AllFailsafe(int value)
        {
            for (int i = 0; i < Rows; i++) if (Value(rowFs[i]) != value) return false;
            return true;
        }

        void SyncFailsafe()
        {
            bool before = loading;
            loading = true;
            Select(cmbFailsafe, AllFailsafe(FsHold) ? 1 : AllFailsafe(FsCentre) ? 0 : PerOutput);
            loading = before;
        }

        int Centre(int i) { return 1500 + Value(rowTrim[i]); }

        bool HasBadLimits()
        {
            bool any = false;
            for (int i = 0; i < Rows; i++)
            {
                int lo = Value(rowMin[i]), hi = Value(rowMax[i]);
                rowMin[i].Warn = lo > 0 && lo > Centre(i);
                rowMax[i].Warn = hi > 0 && hi < Centre(i);
                any |= rowMin[i].Warn || rowMax[i].Warn;
            }
            return any;
        }

        // Reihenfolge der Pins, wie sie am Pro Micro nebeneinander liegen
        void PinMenu(Control at)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Seite mit Pin 2 zuerst: 2 bis 9, dann 10, 16, 14, 15"), null,
                delegate { SetPins(2, 3, 4, 5, 6, 7, 8, 9, 10, 16, 14, 15); });
            menu.Items.Add(L.T("Seite mit Pin 10 zuerst: 10, 16, 14, 15, dann 2 bis 9"), null,
                delegate { SetPins(10, 16, 14, 15, 2, 3, 4, 5, 6, 7, 8, 9); });
            menu.Items.Add(L.T("Nach Nummer: 2 bis 10, dann 14, 15, 16"), null, delegate { SetPins(DefaultPins); });
            menu.Show(at, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        void SetPins(params int[] pins)
        {
            loading = true;
            for (int i = 0; i < Rows; i++) Select(rowPin[i], pins[i]);
            loading = false;
            Edited();
        }

        // ---- Test ohne Empfaenger ------------------------------------------
        const int SlewUs = 40;                 // je 50 ms, voller Weg in gut 1,5 s

        bool PinsSaved()
        {
            if (boardConfig == null) return false;
            string[] board = boardConfig.Split('|'), mine = BuildConfig(0).Split('|');
            if (board[0] != mine[0]) return false;
            string[] a = board[2].Split(','), b = mine[2].Split(',');
            for (int i = 0; i < Value(cmbCount); i++)
                if (a[i].Split(':')[0] != b[i].Split(':')[0]) return false;
            return true;
        }

        bool ReceiverActive { get { return proto != "" && proto != "SCANNING"; } }

        bool CanTest()
        {
            return linkState == LinkState.Connected && !flashing && level >= 2 && !ReceiverActive && PinsSaved();
        }

        void StartTest()
        {
            if (!CanTest()) return;
            if (!testConfirmed && !Ask(L.T("Die Servos bewegen sich gleich ohne Sender.\n\nVorher prüfen:\n•  Propeller abgenommen\n•  Motorregler steckt am Empfänger, nicht am Expander\n•  Rote Plus-Leitung zum Pro Micro getrennt, Masse verbunden\n•  Servos haben Strom vom BEC\n\nEin Servo bewegt sich erst, wenn du seinen Regler anfasst. Er fährt dann zuerst auf die Mitte."))) return;
            if (!CanTest() || !pageTest.Visible) { ShowTest(); return; } // waehrend der Frage abgezogen?
            testConfirmed = true;
            testing = true;
            sweeping = false;
            for (int i = 0; i < Rows; i++) slider[i].Value = slider[i].Current = 0;
            TestTick();
            testTimer.Start();
            ShowLive();
        }

        void StopTest()
        {
            if (!testing) return;
            testing = sweeping = false;
            testTimer.Stop();
            link.TestCommand = null;
            for (int i = 0; i < Rows; i++) slider[i].Value = slider[i].Current = 0;
            ShowLive();
        }

        void OnTestRefused(string answer)
        {
            if (!testing) return;
            StopTest();
            Error(answer == "ERR|SIGNAL" ? L.T("Der Test wurde beendet, weil ein Empfängersignal da ist.")
                                         : L.F("Der Test konnte nicht laufen: {0}", answer));
        }

        void CentreAll()
        {
            sweeping = false;
            for (int i = 0; i < Value(cmbCount); i++) slider[i].Value = Centre(i);
            ShowTest();
        }

        void ToggleSweep()
        {
            sweeping = !sweeping;
            sweepPhase = 0;
            ShowTest();
        }

        // Faehrt jeden Ausgang schrittweise zum Ziel und haelt den Test am Leben.
        void TestTick()
        {
            if (!testing) return;
            StringBuilder sb = new StringBuilder("TEST|");
            int n = Value(cmbCount);
            if (sweeping) sweepPhase += 2 * Math.PI * testTimer.Interval / 6000.0;
            for (int i = 0; i < Rows; i++)
            {
                TestSlider t = slider[i];
                if (sweeping && i < n)
                {
                    int c = Centre(i), lo = Value(rowMin[i]), hi = Value(rowMax[i]);
                    if (lo == 0) lo = Math.Max(LiveBar.MinUs, c - 400);
                    if (hi == 0) hi = Math.Min(LiveBar.MaxUs, c + 400);
                    double wave = Math.Sin(sweepPhase);
                    t.Value = c + (int)(wave * (wave < 0 ? c - lo : hi - c));
                }
                int us = t.Current;
                if (i < n && t.Value > 0)
                    us = us == 0 ? Centre(i) : us + Math.Max(-SlewUs, Math.Min(SlewUs, t.Value - us));
                t.Current = us;
                if (i > 0) sb.Append(',');
                sb.Append(us);
            }
            link.TestCommand = sb.ToString();
            ShowTest();
        }

        void UsePosition(int i, DarkCombo c)
        {
            if (!testing || slider[i].Value == 0) return;
            int us = (int)Math.Round(slider[i].Value / (double)TestSlider.Step) * TestSlider.Step;
            if ((c == rowMin[i] && us > Centre(i)) || (c == rowMax[i] && us < Centre(i)))
            {
                Hint(L.T("Min muss unter und Max über der Mitte des Ausgangs liegen."), Theme.Red);
                return;
            }
            SelectPulse(c, us);
        }

        void ShowTest()
        {
            int n = Value(cmbCount);
            for (int i = 0; i < Rows; i++)
            {
                bool on = testing && i < n;
                slider[i].Enabled = on;
                int lo = Value(rowMin[i]), hi = Value(rowMax[i]);
                slider[i].SetRange(lo == 0 ? LiveBar.MinUs : lo, hi == 0 ? LiveBar.MaxUs : hi);
                string t = on && slider[i].Current > 0 ? slider[i].Current + " µs" : "–";
                if (testUs[i].Text != t) testUs[i].Text = t;
                testUs[i].ForeColor = on ? Theme.Text : Theme.Dim;
                useMin[i].Enabled = useMax[i].Enabled = useFs[i].Enabled = on && slider[i].Value > 0;
            }
            btnTest.Enabled = testing || CanTest();
            btnTest.BackColor = testing ? Theme.Input : Theme.Blue;
            SetText(btnTest, L.T(testing ? "Test stoppen" : "Test starten"));
            btnCentre.Enabled = btnSweep.Enabled = testing;
            SetText(btnSweep, L.T(sweeping ? "Bewegung anhalten" : "Alle langsam bewegen"));

            string s;
            Color c = Theme.Amber;
            if (testing) { s = "Test läuft. Regler ziehen, der Servo fährt langsam hin."; c = Theme.Green; }
            else if (linkState != LinkState.Connected || flashing) { s = "Zum Testen den Expander per USB anschließen."; c = Theme.Muted; }
            else if (level < 2) s = "Der Test braucht Firmware 3.4. Sie gibt es unter „Firmware“.";
            else if (ReceiverActive) s = "Der Empfänger sendet gerade. Zum Testen seine Signalleitung vom Expander abziehen.";
            else if (!PinsSaved()) s = "Pins oder Anzahl sind geändert. Erst speichern, dann testen.";
            else { s = "Bewegt die Servos ohne Empfänger. Vorher den Propeller abnehmen."; c = Theme.Muted; }
            SetText(lblTest, L.T(s));
            lblTest.ForeColor = c;
        }

        static void SetText(Control c, string text) { if (c.Text != text) c.Text = text; }

        bool HasDuplicatePins()
        {
            bool any = false;
            int n = Value(cmbCount);
            for (int i = 0; i < Rows; i++)
            {
                bool dup = false;
                for (int j = 0; j < n && i < n; j++)
                    if (i != j && Value(rowPin[i]) == Value(rowPin[j])) dup = true;
                rowPin[i].Warn = dup;
                any |= dup;
            }
            return any;
        }

        void UpdateRows()
        {
            int n = Value(cmbCount);
            for (int i = 0; i < Rows; i++)
            {
                bool on = i < n;
                rowPin[i].Enabled = on;
                rowCh[i].Enabled = on;
                rowDir[i].Enabled = on && level >= 1;
                rowTrim[i].Enabled = on && level >= 1;
                rowMin[i].Enabled = rowMax[i].Enabled = rowFs[i].Enabled = on && level >= 2;
                rowName[i].ForeColor = testName[i].ForeColor = on ? Theme.Text : Theme.Dim;
            }
            cmbTravel.Enabled = cmbSbus.Enabled = level >= 1;
            bool dup = HasDuplicatePins(), bad = HasBadLimits();
            bool connected = linkState == LinkState.Connected && !flashing;
            btnSave.Enabled = connected && dirty && !dup && !bad;
            btnSave.BackColor = btnSave.Enabled ? Theme.Blue : Theme.Input;
            btnReload.Enabled = connected;
            btnDefaults.Enabled = connected;

            if (dup) Hint(L.T("Ein Pin ist doppelt belegt. Jeder aktive Ausgang braucht einen eigenen Pin."), Theme.Red);
            else if (bad) Hint(L.T("Min muss unter und Max über der Mitte des Ausgangs liegen."), Theme.Red);
            else if (dirty && connected) Hint(L.T("Geändert, aber noch nicht auf dem Expander gespeichert."), Theme.Amber);
            else if (connected && level < 2)
                Hint(L.T("Einige Einstellungen und der Test brauchen Firmware 3.4. Sie gibt es unter „Firmware“."), Theme.Amber);
            else if (connected && firmware != CurrentFirmware)
                Hint(L.F("Auf dem Expander läuft eine andere Firmware ({0}). Version 3.4 gibt es unter „Firmware“.", firmware), Theme.Amber);
            else Hint("", Theme.Muted);
            if (testing && !PinsSaved()) StopTest(); // Pins muessen zu den Reglern passen
            ShowLive();
        }

        void Hint(string text, Color c)
        {
            lblHint.ForeColor = c;
            lblHint.Text = text;
        }

        // ---- Verbindung ----------------------------------------------------
        void SetConnectWanted(bool on)
        {
            link.Enabled = on;
            if (on) link.Retry();
            UpdateConnectButton();
        }

        void UpdateConnectButton()
        {
            if (link == null) return;
            btnConnect.Text = !link.Enabled ? L.T("Verbinden") : linkState == LinkState.Connected ? L.T("Trennen") : L.T("Suche stoppen");
            btnConnect.BackColor = link.Enabled ? Theme.Input : Theme.Blue;
        }

        void RefreshPortList()
        {
            // Nach dem Abziehen darf beim naechsten Anstecken wieder gefragt werden
            List<string> present = new List<string>(Ports.List());
            if (!flashing) asked.RemoveAll(delegate(string p) { return !present.Contains(p); });
            if (cmbPort.DroppedDown) return;
            List<string> want = new List<string>();
            want.Add(AutoPort);
            want.AddRange(present);
            string selected = cmbPort.SelectedItem as string ?? AutoPort;
            if (!want.Contains(selected)) want.Add(selected); // abgezogenen Port merken
            bool same = want.Count == cmbPort.Items.Count;
            for (int i = 0; same && i < want.Count; i++) same = want[i] == (string)cmbPort.Items[i];
            if (same) return;
            portListUpdating = true;
            cmbPort.BeginUpdate();
            cmbPort.Items.Clear();
            cmbPort.Items.AddRange(want.ToArray());
            cmbPort.SelectedItem = selected;
            cmbPort.EndUpdate();
            portListUpdating = false;
        }

        void OnLinkState(LinkState s, string port, string fw)
        {
            linkState = s;
            linkPort = port;
            firmware = fw;
            proto = "";
            failsafe = false;
            StopTest();
            ShowStatus();
            if (s != LinkState.Connected) Array.Clear(live, 0, live.Length);
            // Nach einem Wackler sollen ungespeicherte Eingaben nicht verloren gehen.
            if (s == LinkState.Connected) ReadConfig(dirty);
            else level = 2;
            UpdateRows();
            if (s == LinkState.Connected && (fw == FirmwareV30 || fw == FirmwareV32 || fw == FirmwareV33)) OfferUpdate(port, fw);
        }

        void ShowStatus()
        {
            string port = linkPort;
            Color c = Theme.Dim;
            string text = L.T("Getrennt");
            switch (linkState)
            {
                case LinkState.Searching:
                    c = Theme.Amber;
                    text = cmbPort.SelectedIndex > 0 ? L.F("Warte auf {0} …", cmbPort.SelectedItem) : L.T("Suche Expander …");
                    break;
                case LinkState.PortBusy:
                    c = Theme.Red;
                    text = L.F("{0} ist belegt (Seriellen Monitor schließen)", port);
                    break;
                case LinkState.NoReply:
                    c = Theme.Red;
                    text = L.F("{0}: keine Expander-Firmware", port);
                    break;
                case LinkState.Bootloader:
                    c = Theme.Amber;
                    text = L.F("{0}: Pro Micro ohne Programm", port);
                    break;
                case LinkState.Connected:
                    c = Theme.Green;
                    text = L.F("Verbunden mit {0}", port);
                    break;
            }
            if (flashing) { c = Theme.Amber; text = L.T("Firmware wird aufgespielt …"); }
            dot.ForeColor = c;
            dot.Invalidate();
            lblStatus.Text = text;
            UpdateConnectButton();
        }

        static void Redraw(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                c.Invalidate();
                Redraw(c);
            }
        }

        void SetLanguage(bool english)
        {
            L.Set(english);
            Redraw(this);    // Auswahllisten uebersetzen ihren Text beim Zeichnen
            ShowStatus();
            UpdateRows();
        }

        void OnLive(string newProto, int[] us, int state)
        {
            if (linkState != LinkState.Connected) return;
            proto = newProto;
            failsafe = state == 1;
            live = us;
            ShowLive();
        }

        void ShowLive()
        {
            bool connected = linkState == LinkState.Connected;
            bool signal = connected && ReceiverActive && !failsafe;
            string s;
            Color sc = Theme.Muted;
            if (!connected) s = L.T("Kein Expander verbunden");
            else if (testing) { s = L.T("Test läuft"); sc = Theme.Green; }
            else if (failsafe) { s = L.T("Signalverlust, Failsafe ist aktiv"); sc = Theme.Amber; }
            else if (proto == "") s = L.T("Lese Signal …");
            else if (!signal) { s = L.T("Kein Signal vom Empfänger"); sc = Theme.Amber; }
            else s = L.F("Empfänger: {0}", ProtocolName(proto));
            if (lblSignal.Text != s) lblSignal.Text = s;
            lblSignal.ForeColor = sc;

            int n = Value(cmbCount);
            for (int i = 0; i < Rows; i++)
            {
                int us = live[Value(rowCh[i]) - 1];
                rowBar[i].Set(us, signal, i < n);
                string t = us > 0 ? us + " µs" : "–";
                if (rowUs[i].Text != t) rowUs[i].Text = t;
                rowUs[i].ForeColor = signal && i < n ? Theme.Text : Theme.Dim;
            }
            ShowTest();
        }

        static string ProtocolName(string p)
        {
            switch (p)
            {
                case "SRXL2": return "Spektrum SRXL2";
                case "JETI_EXBUS": return "Jeti EX Bus";
                case "GRAUPNER_SUMD": return "Graupner SUMD";
                case "MPX_SRXL": return "Multiplex SRXL";
                case "FUTABA_SBUS": return "Futaba S.BUS";
                default: return p;
            }
        }

        // ---- Konfiguration -------------------------------------------------
        // Aufbau wie SET_CFG der Firmware, mit so vielen Feldern, wie sie bei diesem
        // Stand (siehe level) kennt.
        string BuildConfig(int level)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Value(cmbCount)).Append('|').Append(AllFailsafe(FsHold) ? 1 : 0).Append('|');
            for (int i = 0; i < Rows; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Value(rowPin[i])).Append(':').Append(Value(rowCh[i]));
            }
            if (level < 1) return sb.ToString();
            sb.Append('|').Append(Value(cmbTravel)).Append('|').Append(Value(cmbSbus)).Append('|');
            for (int i = 0; i < Rows; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Value(rowDir[i])).Append(':').Append(Value(rowTrim[i]));
            }
            if (level < 2) return sb.ToString();
            sb.Append('|');
            for (int i = 0; i < Rows; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Value(rowMin[i])).Append(':').Append(Value(rowMax[i])).Append(':').Append(Value(rowFs[i]));
            }
            return sb.ToString();
        }

        static bool IsPulse(int us, int lo, int hi) { return us >= lo && us <= hi; }

        // Prueft alles, bevor etwas uebernommen wird.
        // extra: Servoweg, S.BUS, Richtung:Mitte je Ausgang. null = Standardwerte.
        // limits: Min:Max:Failsafe je Ausgang. null = Standard, Failsafe nach hold.
        bool ShowConfig(string count, string hold, string map, string[] extra, string limits)
        {
            int n, h, travel = 400, sbus = 0;
            int[] dir = new int[Rows], trim = new int[Rows];
            string[] pairs = map.Split(',');
            if (!int.TryParse(count, out n) || !int.TryParse(hold, out h) || n < 1 || n > Rows || pairs.Length != Rows) return false;
            int[] pin = new int[Rows], ch = new int[Rows];
            for (int i = 0; i < Rows; i++)
            {
                string[] kv = pairs[i].Split(':');
                if (kv.Length != 2 || !int.TryParse(kv[0], out pin[i]) || !int.TryParse(kv[1], out ch[i])) return false;
                bool known = false;
                foreach (object o in rowPin[i].Items) if (((Option)o).Value == pin[i]) known = true;
                if (!known || ch[i] < 1 || ch[i] > 20) return false;
            }
            if (extra != null)
            {
                string[] more = extra[2].Split(',');
                if (!int.TryParse(extra[0], out travel) || (travel != 400 && travel != 500) ||
                    !int.TryParse(extra[1], out sbus) || sbus < 0 || sbus > 1 || more.Length != Rows) return false;
                for (int i = 0; i < Rows; i++)
                {
                    string[] kv = more[i].Split(':');
                    if (kv.Length != 2 || !int.TryParse(kv[0], out dir[i]) || !int.TryParse(kv[1], out trim[i]) ||
                        dir[i] < 0 || dir[i] > 1 || Math.Abs((long)trim[i]) > TrimMax) return false;
                }
            }
            int[] lo = new int[Rows], hi = new int[Rows], fs = new int[Rows];
            for (int i = 0; i < Rows; i++) fs[i] = h != 0 ? FsHold : FsCentre;
            if (limits != null)
            {
                string[] more = limits.Split(',');
                if (more.Length != Rows) return false;
                for (int i = 0; i < Rows; i++)
                {
                    string[] v = more[i].Split(':');
                    if (v.Length != 3 || !int.TryParse(v[0], out lo[i]) || !int.TryParse(v[1], out hi[i]) || !int.TryParse(v[2], out fs[i])) return false;
                    if (lo[i] != 0 && !IsPulse(lo[i], LiveBar.MinUs, 1500 + trim[i])) return false;
                    if (hi[i] != 0 && !IsPulse(hi[i], 1500 + trim[i], LiveBar.MaxUs)) return false;
                    if (fs[i] != FsHold && fs[i] != FsCentre && !IsPulse(fs[i], LiveBar.MinUs, LiveBar.MaxUs)) return false;
                }
            }
            loading = true;
            Select(cmbTravel, travel);
            Select(cmbSbus, sbus);
            Select(cmbCount, n);
            for (int i = 0; i < Rows; i++)
            {
                Select(rowPin[i], pin[i]);
                Select(rowCh[i], ch[i]);
                Select(rowDir[i], dir[i]);
                Select(rowTrim[i], trim[i]);
                if (Value(rowTrim[i]) != trim[i]) // Zwischenwert, z. B. per Seriellem Monitor gesetzt
                {
                    rowTrim[i].Items.Add(TrimOption(trim[i]));
                    Select(rowTrim[i], trim[i]);
                }
                SelectPulse(rowMin[i], lo[i]);
                SelectPulse(rowMax[i], hi[i]);
                SelectPulse(rowFs[i], fs[i]);
            }
            SyncFailsafe();
            loading = false;
            return true;
        }

        // keepEdits: Es gibt ungespeicherte Eingaben. Sie bleiben nur ohne Rueckfrage,
        // wenn auf dem Expander noch steht, was die App zuletzt dort gesehen hat.
        void ReadConfig(bool keepEdits)
        {
            link.Send("GET_CFG", delegate(string r)
            {
                if (r == null) return; // Verbindungsstatus zeigt die Ursache
                string[] p = r.Split('|');
                int has = p.Length >= 9 ? 2 : p.Length >= 8 ? 1 : 0;
                string[] extra = has >= 1 ? new string[] { p[5], p[6], p[7] } : null;
                string limits = has >= 2 ? p[8] : null;
                if (p.Length >= 5 && keepEdits && dirty)
                {
                    if (asking) { recheck = true; return; } // immer nur eine Frage auf einmal
                    string stored = p[1] + "|" + p[2] + "|" + p[4] + (has >= 1 ? "|" + string.Join("|", extra) : "") + (has >= 2 ? "|" + limits : "");
                    if (stored != boardConfig && stored != BuildConfig(has))
                    {
                        asking = true;
                        bool load = MessageBox.Show(this, L.T("Auf diesem Expander sind andere Einstellungen gespeichert, als die App gerade zeigt.\n\nVom Expander laden?\n\nJa: Deine ungespeicherten Eingaben werden verworfen.\nNein: Deine Eingaben bleiben stehen. Erst beim Speichern ersetzen sie die Einstellungen auf dem Expander."), Text, MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question) == DialogResult.Yes;
                        asking = false;
                        if (linkState != LinkState.Connected) return; // beim naechsten Verbinden neu fragen
                        if (load) keepEdits = false;
                    }
                    if (keepEdits)
                    {
                        boardConfig = stored;
                        level = has;
                        bool dropped = DropUnsupported();
                        dirty = BuildConfig(has) != stored;
                        UpdateRows();
                        if (dropped) Error(L.T("Die Firmware auf diesem Expander ist älter und kann nicht alle Einstellungen speichern. Was sie nicht kennt, wurde zurückgesetzt. Bitte zuerst Firmware 3.4 aufspielen."));
                        return;
                    }
                }
                if (p.Length >= 5 && ShowConfig(p[1], p[2], p[4], extra, limits))
                {
                    level = has;
                    dirty = false;
                    boardConfig = BuildConfig(has);
                }
                else Error(L.F("Der Expander hat eine unlesbare Konfiguration geschickt:\n{0}", r));
                UpdateRows();
            }, "CFG|");
        }

        // Setzt zurueck, was die Firmware auf dem Expander nicht speichern kann.
        bool DropUnsupported()
        {
            bool any = false;
            loading = true;
            if (level < 1)
            {
                any |= Value(cmbTravel) != 400 || Value(cmbSbus) != 0;
                Select(cmbTravel, 400);
                Select(cmbSbus, 0);
            }
            bool mixed = level < 2 && !AllFailsafe(FsHold) && !AllFailsafe(FsCentre);
            any |= mixed;
            for (int i = 0; i < Rows; i++)
            {
                if (level < 1)
                {
                    any |= Value(rowDir[i]) != 0 || Value(rowTrim[i]) != 0;
                    Select(rowDir[i], 0);
                    Select(rowTrim[i], 0);
                }
                if (level < 2)
                {
                    any |= Value(rowMin[i]) != 0 || Value(rowMax[i]) != 0;
                    Select(rowMin[i], 0);
                    Select(rowMax[i], 0);
                    if (mixed) Select(rowFs[i], FsHold);
                }
            }
            SyncFailsafe();
            loading = false;
            return any;
        }

        void ReloadClicked()
        {
            if (dirty && !Ask(L.T("Ungespeicherte Änderungen verwerfen und vom Expander neu laden?"))) return;
            ReadConfig(false);
        }

        void DefaultsClicked()
        {
            if (!Ask(L.T("Auf Werkseinstellung zurücksetzen?\n\n5 Ausgänge, Pin 2–6 auf Kanal 9–13, letzte Position halten. Alles andere auf Standard.\nDas gilt sofort auf dem Expander."))) return;
            link.Send("RESET_DEF", delegate(string r)
            {
                if (r != null && r.StartsWith("OK")) { dirty = false; ReadConfig(false); }
                else Error(L.F("Zurücksetzen hat nicht geklappt: {0}", ErrorText(r)));
            }, "OK|", "ERR|");
        }

        void SaveClicked()
        {
            if (HasDuplicatePins() || HasBadLimits()) return;
            string sent = BuildConfig(level);
            btnSave.Enabled = false;
            link.Send("SET_CFG|" + sent, delegate(string r)
            {
                if (r != null && r.StartsWith("OK"))
                {
                    boardConfig = sent;
                    dirty = BuildConfig(level) != sent; // zwischenzeitlich weitergeklickt?
                    UpdateRows();
                    if (!dirty) Hint(L.T("Gespeichert. Die Belegung ist sofort aktiv."), Theme.Green);
                }
                else
                {
                    UpdateRows();
                    Error(L.F("Speichern hat nicht geklappt: {0}", ErrorText(r)));
                }
            }, "OK|", "ERR|");
        }

        static string ErrorText(string r)
        {
            return r == null ? L.T("Der Expander hat nicht geantwortet.") : r;
        }

        void ExportFile()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = L.T("Expander-Konfiguration") + " (*.rce)|*.rce";
                d.FileName = L.T("Modell") + ".rce";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, "RCE_CONFIG_3\r\n" + BuildConfig(2) + "\r\n", Encoding.ASCII); }
                catch (Exception ex) { Error(L.F("Die Datei konnte nicht gespeichert werden:\n{0}", ex.Message)); }
            }
        }

        void ImportFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = L.T("Expander-Konfiguration") + " (*.rce)|*.rce";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string[] lines = File.ReadAllLines(d.FileName);
                    string head = lines.Length > 1 ? lines[0].Trim() : "";
                    string[] p = lines.Length > 1 ? lines[1].Trim().Split('|') : new string[0];
                    int v = head == "RCE_CONFIG_1" && p.Length == 3 ? 1 : head == "RCE_CONFIG_2" && p.Length == 6 ? 2 :
                            head == "RCE_CONFIG_3" && p.Length == 7 ? 3 : 0;
                    // Aeltere Dateien enthalten nicht alle Werte: Die fehlenden bleiben, wie sie sind.
                    string[] now = BuildConfig(2).Split('|');
                    string limits = v == 3 ? p[6] : null;
                    if (v == 1 || v == 2)
                    {
                        string[] keep = now[6].Split(',');
                        for (int i = 0; i < Rows; i++)
                            keep[i] = keep[i].Substring(0, keep[i].LastIndexOf(':') + 1) + (p[1] == "1" ? FsHold : FsCentre);
                        limits = string.Join(",", keep);
                    }
                    string[] extra = v == 1 ? new string[] { now[3], now[4], now[5] } : v > 1 ? new string[] { p[3], p[4], p[5] } : null;
                    // Passen die vorhandenen Endpunkte nicht zur Mitte aus einer aelteren Datei, gilt Standard
                    if (v == 0 || !(ShowConfig(p[0], p[1], p[2], extra, limits) || (v < 3 && ShowConfig(p[0], p[1], p[2], extra, null))))
                    {
                        Error(L.T("Das ist keine gültige Expander-Konfiguration."));
                        return;
                    }
                    // Aeltere Firmware kann nicht alles speichern: weglassen und Bescheid sagen
                    bool dropped = linkState == LinkState.Connected && DropUnsupported();
                    dirty = true;
                    UpdateRows();
                    if (dropped) Error(L.T("Die Firmware auf dem Expander ist älter und kennt nicht alle Einstellungen aus dieser Datei. Diese wurden weggelassen. Bitte „Bei Signalverlust“ prüfen."));
                }
                catch (Exception ex) { Error(L.F("Die Datei konnte nicht gelesen werden:\n{0}", ex.Message)); }
            }
        }

        // ---- Firmware ------------------------------------------------------
        static string FlashChecklist
        {
            get
            {
                return L.T("Vorher prüfen:\n•  Pro Micro in der Version 5 V / 16 MHz (nicht 3,3 V)\n•  Rote Plus-Leitung zum Pro Micro getrennt\n•  Propeller abgenommen");
            }
        }

        void OnFirmwareMissing(string port, bool blank)
        {
            string text = blank
                ? L.F("Auf {0} steckt ein Pro Micro ohne Programm.\n\nExpander-Firmware 3.4 jetzt aufspielen?", port)
                : L.F("Auf {0} steckt ein Arduino (ATmega32U4), auf dem die Expander-Firmware nicht läuft.\n\nExpander-Firmware 3.4 jetzt aufspielen? Das Programm, das dort jetzt läuft, wird überschrieben.", port);
            Offer(port, text);
        }

        void OfferUpdate(string port, string old)
        {
            Offer(port, L.F("Auf dem Expander an {0} läuft eine ältere Firmware.\n\nAuf Version 3.4 aktualisieren? Die Belegung bleibt erhalten.", port) +
                (old == FirmwareV30 ? L.T("\n\nBei Spektrum sind ±100 % danach 1100–1900 µs statt 1000–2000 µs. Das lässt sich in der App unter „Servoweg“ umstellen.") : old != FirmwareV32 ? "" : L.T("\n\nWer im Sketch S.BUS oder einen anderen Servoweg eingestellt hatte, stellt das danach in der App wieder ein.")));
        }

        // Fragt pro Gerät nur einmal, bis es abgezogen wird.
        void Offer(string port, string text)
        {
            if (flashing || asking || asked.Contains(port)) return;
            asked.Add(port);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            asking = true;
            DialogResult answer = MessageBox.Show(this, text + "\n\n" + FlashChecklist, Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            asking = false;
            if (answer != DialogResult.Yes)
            {
                if (recheck && linkState == LinkState.Connected) ReadConfig(true);
                recheck = false;
                return;
            }
            recheck = false;
            if (Array.IndexOf(Ports.List(), port) < 0) { Error(L.F("Das Gerät an {0} ist nicht mehr angesteckt.", port)); return; }
            ShowPage(2);
            FlashImage(port, null);
        }

        void FindTools()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            DirectoryInfo up = Directory.GetParent(dir.TrimEnd('\\', '/'));
            string sketch = Path.Combine(up != null ? up.FullName : dir, "Multi_RC_Expander");
            if (Directory.Exists(sketch)) txtSketch.Text = sketch;

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string ide = @"Arduino IDE\resources\app\lib\backend\resources\arduino-cli.exe";
            foreach (string c in new string[]
            {
                Path.Combine(dir, "arduino-cli.exe"),
                Path.Combine(Path.Combine(local, "Programs"), ide),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ide)
            })
                if (txtCli.Text == "" && File.Exists(c)) txtCli.Text = c;
        }

        // Port, auf dem geflasht wird: bewusst gewaehlter, sonst der verbundene,
        // sonst das einzige passende Board.
        string FlashPort()
        {
            string p = cmbPort.SelectedItem as string;
            List<string> present = new List<string>(Ports.List());
            if (p != null && p != AutoPort) return present.Contains(p) ? p : null;
            if (linkState == LinkState.Connected) return link.LastPort;
            List<string> apps, boots;
            Ports.Scan(present, out apps, out boots);
            apps.AddRange(boots);
            return apps.Count == 1 ? apps[0] : null;
        }

        void FlashClicked(string hexFile)
        {
            string port = FlashPort();
            if (port == null) { Error(L.T("Kein eindeutiger Pro Micro gefunden. Bitte anstecken oder oben den Port auswählen.")); return; }
            string what = hexFile == null ? L.T("Expander-Firmware 3.4") : "\"" + Path.GetFileName(hexFile) + "\"";
            if (Ask(L.F("{0} auf {1} aufspielen? Das vorhandene Programm wird überschrieben.\n\n{2}", what, port, FlashChecklist)))
                FlashImage(port, hexFile);
        }

        void FlashFileClicked()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Firmware (*.hex)|*.hex";
                if (d.ShowDialog(this) == DialogResult.OK) FlashClicked(d.FileName);
            }
        }

        static byte[] LoadImage(string hexFile)
        {
            if (hexFile != null)
                using (StreamReader r = new StreamReader(hexFile)) return Flasher.ParseHex(r);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("firmware.hex"))
            {
                if (s == null) throw new FlashException(L.T("In dieser App fehlt die Firmware. Bitte mit Build_EXE.bat neu erstellen."));
                using (StreamReader r = new StreamReader(s)) return Flasher.ParseHex(r);
            }
        }

        void FlashImage(string port, string hexFile)
        {
            byte[] image;
            try { image = LoadImage(hexFile); } // erst pruefen, dann das Board anfassen
            catch (Exception ex) { Error(ex.Message); return; }
            RunFlash(port, delegate
            {
                string boot = null;
                for (int i = 0; i < 2 && boot == null; i++) boot = EnterBootloader(port);
                if (boot == null)
                    throw new FlashException(L.T("Der Bootloader hat sich nicht gemeldet, es wurde nichts verändert. Nochmal starten und dabei RST zweimal kurz mit GND verbinden."));
                Log(L.F("Bootloader gefunden auf {0}", boot));
                try { Flasher.Write(boot, image, Log, SetProgress); }
                catch (FlashException) { throw; }
                catch (Exception ex)
                {
                    throw new FlashException(L.F("Verbindung abgebrochen ({0}). USB-Kabel abziehen und wieder anstecken, die App bietet das Aufspielen dann neu an.", ex.Message));
                }
            });
        }

        void FlashSketch()
        {
            string dir = txtSketch.Text.Trim().TrimEnd('\\'), exe = txtCli.Text.Trim();
            if (!Directory.Exists(dir)) { Error(L.T("Bitte den Sketch-Ordner „Multi_RC_Expander“ auswählen.")); return; }
            if (!File.Exists(exe)) { Error(L.T("arduino-cli.exe wurde nicht gefunden. Es wird mit der Arduino IDE 2.x installiert.")); return; }
            string port = FlashPort();
            if (port == null) { Error(L.T("Kein eindeutiger Pro Micro gefunden. Bitte anstecken oder oben den Port auswählen.")); return; }
            if (!Ask(L.F("Sketch auf {0} aufspielen? Das vorhandene Programm wird überschrieben.\n\n{1}", port, FlashChecklist))) return;
            RunFlash(port, delegate
            {
                RunTool(exe, "compile --fqbn arduino:avr:leonardo --upload --port " + port + " \"" + dir + "\"");
            });
        }

        void SetProgress(int percent)
        {
            RunInUi(delegate
            {
                progress.Percent = percent;
                lblProgress.Text = percent + " %";
            });
        }

        // Gibt den Port frei, macht die Arbeit im Hintergrund und verbindet danach neu.
        void RunFlash(string port, Action work)
        {
            flashing = true;
            SetFlashControls(false);
            txtLog.Clear();
            progress.Percent = 0;
            lblProgress.Text = "";
            OnLinkState(LinkState.Off, "", "");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                try
                {
                    if (!link.PauseAndWait(3000)) Log(L.T("Hinweis: Der Port wurde nicht rechtzeitig freigegeben."));
                    work();
                    Log(L.T("Fertig. Die Firmware ist aufgespielt."));
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log(L.F("FEHLER: {0}", error));
                }
                Thread.Sleep(1500); // Pro Micro startet neu und meldet sich wieder an
                RunInUi(delegate
                {
                    flashing = false;
                    asked.Clear();
                    if (error != null) asked.AddRange(Ports.List()); // nicht sofort wieder fragen
                    SetFlashControls(true);
                    SetConnectWanted(true);
                    link.Paused = false;
                    OnLinkState(LinkState.Searching, "", "");
                    if (error != null) Error(L.F("Das Aufspielen hat nicht geklappt.\n\n{0}", error));
                    else ShowPage(0);
                });
            });
        }

        void SetFlashControls(bool on)
        {
            btnFlash.Enabled = btnFlashFile.Enabled = btnFlashSketch.Enabled = btnConnect.Enabled = cmbPort.Enabled = on;
        }

        // Oeffnen mit 1200 Baud startet den Bootloader. Er meldet sich als neuer
        // Port oder als derselbe, der kurz verschwunden war.
        string EnterBootloader(string port)
        {
            List<string> before = new List<string>(Ports.List()), apps, boots;
            Ports.Scan(before, out apps, out boots);
            if (boots.Contains(port)) return port;
            List<string> otherBoots = boots; // gehoert zu einem anderen Board: nicht anfassen

            Log(L.F("Starte Bootloader über {0} …", port));
            try
            {
                using (SerialPort touch = new SerialPort(port, 1200))
                {
                    touch.DtrEnable = true;
                    touch.Open();
                    Thread.Sleep(150);
                    touch.DtrEnable = false;
                    touch.Close();
                }
            }
            catch (UnauthorizedAccessException)
            {
                throw new FlashException(L.F("{0} ist von einem anderen Programm belegt. Bitte den Seriellen Monitor schließen.", port));
            }
            catch (Exception) { } // Port verschwindet beim Reset sofort: normal

            bool vanished = false;
            for (int i = 0; i < 100; i++)
            {
                Thread.Sleep(100);
                List<string> now = new List<string>(Ports.List());
                Ports.Scan(now, out apps, out boots);
                foreach (string b in boots) if (!otherBoots.Contains(b)) return b;
                if (!now.Contains(port)) vanished = true;
                foreach (string p in now)
                    if (!apps.Contains(p) && (!before.Contains(p) || (p == port && vanished))) return p;
            }
            return null;
        }

        void RunTool(string exe, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            using (Process p = new Process())
            {
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new FlashException(L.F("arduino-cli hat abgebrochen (Code {0}). Einzelheiten stehen im Protokoll.", p.ExitCode));
            }
        }

        // ---- Kleinkram -----------------------------------------------------
        void RunInUi(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }

        void Log(string line) { RunInUi(delegate { txtLog.AppendText(line + "\r\n"); }); }

        void Error(string text) { MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        bool Ask(string text)
        {
            return MessageBox.Show(this, text, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
        }

        void BrowseFile(TextBox t, string filter)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = filter + "|" + L.T("Alle Dateien") + " (*.*)|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) t.Text = d.FileName;
            }
        }

        void BrowseFolder(TextBox t)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
                if (d.ShowDialog(this) == DialogResult.OK) t.Text = d.SelectedPath;
        }

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main()
        {
            try { SetProcessDPIAware(); } catch (Exception) { } // scharfe Schrift bei Skalierung
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
