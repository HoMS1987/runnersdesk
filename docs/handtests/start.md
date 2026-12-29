# Handtests: Start und Symbol

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: vor jedem Release neu prüfen.

Gilt für das Paket für Windows. Die Freigabe der Firewall gilt für einen Ordner. Wer St-02 bis St-05 wiederholen will, entpackt das Paket in einen neuen Ordner.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| St-01 **R** | `start.cmd` doppelt anklicken, „Ohne Geräte starten“ wählen | Kein schwarzes Fenster bleibt, das Symbol erscheint neben der Uhr, der Browser öffnet sich | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| St-02 **R** | Neu entpackt starten, „Weiter“ wählen, der Frage von Windows zustimmen | Ein Handy im selben WLAN erreicht die Seite über den QR-Code, ohne weitere Frage von Windows | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) und Edge auf Android |
| St-03 | Wie St-02, aber die Frage von Windows ablehnen | RunnersDesk läuft, die Seite „Zeitnahme“ zeigt „Geräte zulassen“ statt des QR-Codes | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| St-04 | Nach St-03 auf der Seite „Geräte zulassen“ wählen und zustimmen | Der QR-Code erscheint, das Handy verbindet sich, ohne Neustart | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) und Android-App (die App nennt sich 0.1.0-alpha02 und hat noch kein „Über RunnersDesk“) |
| St-05 | Wie St-02 mit einem Windows-Benutzer ohne Administratorrechte | Windows fragt nach dem Passwort eines Administrators. Mit Passwort wie St-02, ohne wie St-03 | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand). Erst ohne Passwort, dann mit Passwort über „Geräte zulassen“ |
| St-06 | Laptop als Hotspot, Handy darin, nach St-02 | Das Handy erreicht die Seite | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) und Edge auf Android |
| St-07 **R** | `start.cmd` noch einmal anklicken, während RunnersDesk läuft | Nur die Oberfläche öffnet sich, es bleibt bei einem Symbol | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| St-08 | Am Symbol alle vier Einträge und den Doppelklick ausprobieren, mit und ohne Sperre | Die passende Seite öffnet sich. Gesperrt führt „Jetzt sichern“ nicht zur Sicherung | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand). Zuerst wurde mit rechts geklickt, von jemandem mit Erfahrung in der Entwicklung |
| St-09 **R** | Mit einem verbundenen Handy „Beenden“ wählen, danach weiter tippen und RunnersDesk neu starten | Es fragt vorher. Nach dem Neustart kommen alle Zeiten an | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), mit der Android-App (die App nennt sich 0.1.0-alpha02 und hat noch kein „Über RunnersDesk“) und mit Edge auf Android |
| St-10 | „RunnersDesk beenden“ im Menü ☰ der Oberfläche wählen | Die Seite sagt, dass RunnersDesk beendet ist, das Symbol verschwindet | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| St-11 | Windows herunterfahren, während RunnersDesk läuft und ein Handy verbunden ist, danach wieder starten | Windows meldet kein Programm, das nicht reagiert. Alle Zeiten sind da | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), mit Schnellstart. „Neu starten“ und ein Herunterfahren ohne Schnellstart nicht geprüft |
| St-12 | Laptop zuklappen, nach fünf Minuten öffnen | Das Symbol ist da, das Handy sendet wieder | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand). Zweimal, 5 und 4 Minuten zugeklappt. Nach 2 bis 3 Sekunden meldete sich das Handy wieder |
