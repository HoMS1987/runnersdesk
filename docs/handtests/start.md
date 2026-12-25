# Handtests: Start und Symbol

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: vor jedem Release neu prüfen.

Gilt für das Paket für Windows. Die Freigabe der Firewall gilt für einen Ordner. Wer St-02 bis St-05 wiederholen will, entpackt das Paket in einen neuen Ordner.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| St-01 **R** | `start.cmd` doppelt anklicken, „Ohne Geräte starten“ wählen | Kein schwarzes Fenster bleibt, das Symbol erscheint neben der Uhr, der Browser öffnet sich | offen |
| St-02 **R** | Neu entpackt starten, „Weiter“ wählen, der Frage von Windows zustimmen | Ein Handy im selben WLAN erreicht die Seite über den QR-Code, ohne weitere Frage von Windows | offen |
| St-03 | Wie St-02, aber die Frage von Windows ablehnen | RunnersDesk läuft, die Seite „Zeitnahme“ zeigt „Geräte zulassen“ statt des QR-Codes | offen |
| St-04 | Nach St-03 auf der Seite „Geräte zulassen“ wählen und zustimmen | Der QR-Code erscheint, das Handy verbindet sich, ohne Neustart | offen |
| St-05 | Wie St-02 mit einem Windows-Benutzer ohne Administratorrechte | Windows fragt nach dem Passwort eines Administrators. Mit Passwort wie St-02, ohne wie St-03 | offen |
| St-06 | Laptop als Hotspot, Handy darin, nach St-02 | Das Handy erreicht die Seite | offen |
| St-07 **R** | `start.cmd` noch einmal anklicken, während RunnersDesk läuft | Nur die Oberfläche öffnet sich, es bleibt bei einem Symbol | offen |
| St-08 | Am Symbol alle vier Einträge und den Doppelklick ausprobieren, mit und ohne Sperre | Die passende Seite öffnet sich. Gesperrt führt „Jetzt sichern“ nicht zur Sicherung | offen |
| St-09 **R** | Mit einem verbundenen Handy „Beenden“ wählen, danach weiter tippen und RunnersDesk neu starten | Es fragt vorher. Nach dem Neustart kommen alle Zeiten an | offen |
| St-10 | „RunnersDesk beenden“ im Menü ☰ der Oberfläche wählen | Die Seite sagt, dass RunnersDesk beendet ist, das Symbol verschwindet | offen |
| St-11 | Windows herunterfahren, während RunnersDesk läuft und ein Handy verbunden ist, danach wieder starten | Windows meldet kein Programm, das nicht reagiert. Alle Zeiten sind da | offen |
| St-12 | Laptop zuklappen, nach fünf Minuten öffnen | Das Symbol ist da, das Handy sendet wieder | offen |
