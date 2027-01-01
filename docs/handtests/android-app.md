# Handtests: Android-App

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: neu prüfen, bevor ein Verein eine neue Version bekommt.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| APP-01 **R** | Neue Version über die vorige installieren, ohne sie zu entfernen. Vorher zwei Zeiten ohne Verbindung tippen | Installation geht ohne Fehlermeldung, die zwei Zeiten sind noch da und kommen an | bestanden 01.01.2027, Honor Magic5 Pro, 0.1.0-alpha02 auf #128, beide mit dem dauerhaften Schlüssel signiert. Die Adresse war vorher eingetippt und blieb gespeichert, zwei ohne Verbindung getippte Zeiten kamen danach an |
| APP-02 **R** | QR-Code scannen, „In der App öffnen“, Zeit tippen, mit Edge und mit Chrome | App öffnet sich verbunden, Zeit steht am Laptop | bestanden 24.12.2026, Honor Magic5 Pro, #61 |
| APP-03 **R** | WLAN aus, App schließen, neu öffnen, tippen, WLAN an | App startet ohne Verbindung, alle Zeiten kommen an | bestanden 21.12.2026, Android, Prototyp; seitdem viel geändert |
| APP-04 | WLAN ohne Internet, mobile Daten an, mindestens 5 Minuten nach dem Verbinden tippen | Zeiten kommen weiter an | bestanden 23.12.2026, Honor Magic5 Pro |
| APP-05 | Wie APP-04 mit einem Handy eines anderen Herstellers | wie APP-04 | offen. Das Realme X50 Pro hat keine SIM-Karte |
| APP-06 | Datenbank der App löschen, App neu starten (Anleitung im [Design der Sicherungsdatei](../specs/2026-12-21-sicherungsdatei-app-design.md)) | Alle Zeiten sind wieder da und kommen genau einmal an | bestanden 23.12.2026, Honor Magic5 Pro, #15; mit der Frage aus Z-12 noch einmal prüfen |
| APP-07 | Bildschirm zehn Minuten nicht berühren | Er bleibt an | bestanden 21.12.2026, Android, Prototyp |
| APP-08 | Android 17: App zum ersten Mal verbinden | Android fragt nach dem lokalen Netz, danach geht die Verbindung. Nach „Ablehnen“ erklärt die App, was fehlt | offen, braucht ein Handy mit Android 17 |
| APP-09 | App auf ein neues Handy übertragen lassen (Umzug von Android) | Das neue Handy übernimmt weder Kennung noch Zeiten des alten | offen |
| APP-10 | „Über RunnersDesk“ öffnen, den Link zum Quelltext antippen | Der Browser öffnet sich | bestanden 29.12.2026, Honor Magic5 Pro, #92. Der Link öffnete die installierte GitHub-App; ohne sie nicht geprüft |
| APP-11 | Die Schritte Z-12 bis Z-14 aus der [Zeitnahme](zeitnahme.md) mit der App | wie dort | bestanden 29.12.2026, Honor Magic5 Pro, #92 |
| APP-12 **R** | Handy ohne die App: QR-Code scannen, „App installieren“, „App laden“, Datei öffnen, installieren, zurück zur Seite (auch, wenn der Browser sie neu lädt), „In der App öffnen“. Mit Chrome, Edge und Samsung Internet | Die App ist installiert und gleich verbunden. Bitte aufschreiben, welche Warnungen kommen und ob der Text auf der Seite dazu passt | bestanden 29.12.2026, Realme X50 Pro mit Android 12, #92, ohne eine Warnung von Play Protect. Browser nicht notiert, die übrigen offen |
| APP-13 **R** | Wie APP-12, aber mit einem Paket einer neueren Version über die vorhandene App | Die App wird aktualisiert, Kennung und Zeiten bleiben | bestanden 29.12.2026, Honor Magic5 Pro, 0.1.0-alpha08 auf 0.1.0-alpha09 (hier gebaute Teststände mit Testschlüssel). Die App blieb ohne neues Scannen verbunden |
| APP-14 | Wie APP-12 in einem WLAN ohne Internet und ohne mobile Daten | Download und Installation gehen, auch mit der Prüfung durch Google Play Protect | bestanden 29.12.2026, Realme X50 Pro mit Android 12, #92, im Router war das Internet für das Handy gesperrt, eine Internetseite lud nicht. Android verlangte, das private DNS auszuschalten |
| APP-15 | Handy ohne die App: QR-Code scannen, „In der App öffnen“ | Die Seite sagt, dass die App fehlt, und bietet „App installieren“ an | bestanden 29.12.2026, Realme X50 Pro mit Android 12, #92 |
