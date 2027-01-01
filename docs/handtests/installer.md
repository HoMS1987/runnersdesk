# Handtests: Installer

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: neu prüfen, bevor ein Verein eine neue Version bekommt.

Gilt für den Installer für Windows. Gebraucht werden zwei Installer mit verschiedenen Versionen, ein Laptop ohne RunnersDesk und für In-05, In-06 und In-12 ein zweiter Windows-Benutzer ohne Administratorrechte.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| In-01 **R** | Installer starten, „Nur für mich“ wählen, am Ende RunnersDesk starten | Kein Administrator nötig. Symbol neben der Uhr, Browser öffnet sich, Eintrag im Startmenü | bestanden 29.12.2026, Surface Pro 7 und Android (App und Edge), 0.1.0-alpha02. In Edge kamen beim ersten Versuch gut zwei Minuten lang keine Zeiten an, erst nach dem Neuladen alle; beim zweiten Versuch trat das nicht auf, Ursache unbekannt |
| In-02 | Den Installer aus dem Internet laden und starten | Aufschreiben, was Windows und der Browser melden, und wie viele Klicks es braucht | geprüft 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), nicht signiert, von GitHub. Ergebnis unter der Tabelle |
| In-03 **R** | Nach In-01 mit verbundenem Handy den neueren Installer starten | Er nennt beide Versionen, fragt nicht nach der Art und fragt vor dem Beenden. Danach sind Verein und Zeiten da, das Handy verbindet sich wieder. Die Seite im Browser des Handys schließen und neu öffnen: „Über RunnersDesk“ nennt die neue Version | Update und Zeiten bestanden 29.12.2026, Surface Pro 7, mit der Android-App (0.1.0-alpha02 auf 0.1.0-alpha03) und mit Edge auf Android (0.1.0-alpha04 auf 0.1.0-alpha05, Teststände). Neue Seite nach dem Update: bestanden mit 0.1.0-alpha05 und 0.1.0-alpha04, das Handy lud beim Öffnen sofort die Seite der anderen Version |
| In-04 **R** | Entfernen, dann „Für alle Benutzer“ wählen und dem Administrator zustimmen | RunnersDesk startet, ohne selbst nach der Freigabe zu fragen. Ein Handy erreicht die Seite über den QR-Code | bestanden 29.12.2026, Surface Pro 7 und Edge auf Android, 0.1.0-alpha04 (Teststand). Windows nennt den Herausgeber „Unbekannt“ |
| In-05 **R** | Nach In-04 einen Verein anlegen, RunnersDesk beenden, als zweiter Windows-Benutzer anmelden und starten | Derselbe Verein erscheint. Ein neuer Benutzer lässt sich anlegen, auch der erste sieht ihn danach | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha04 (Teststand) |
| In-06 | Nach In-05 nicht beenden, zum ersten Windows-Benutzer wechseln und RunnersDesk starten | Nur die Oberfläche öffnet sich, der Verein ist da | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha04 (Teststand) |
| In-07 | Nach In-04 den neueren Installer als Benutzer ohne Administratorrechte starten | Windows fragt nach dem Passwort eines Administrators. Mit Passwort klappt das Update, alle Daten sind da | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha05 auf 0.1.0-alpha07 (Teststände). Nicht geprüft: ob RunnersDesk danach ohne Administratorrechte lief |
| In-08 | RunnersDesk entfernen, während es läuft, dann beenden und noch einmal | Erst lehnt es ab und nennt den Grund. Danach ist es weg, und der Datenordner ist noch da. Die Freigabe in der Firewall ist nach „Für alle“ auch weg, nach „Nur für mich“ bleibt sie stehen | „Nur für mich“ bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha03 (Teststand). „Für alle“ bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| In-09 | Nach In-08 wieder auf dieselbe Art einrichten | Der Verein ist wieder da | „Nur für mich“ bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha04 (Teststand) |
| In-10 | Sichern, entfernen, auf die andere Art einrichten, Sicherung wiederherstellen | Der Verein ist da | bestanden 29.12.2026, Surface Pro 7, von „Nur für mich“ (0.1.0-alpha05) zu „Für alle“ (0.1.0-alpha04), Teststände. Alle 34 Zeiten waren da |
| In-11 | Den älteren Installer über die neuere Version starten | Er warnt, „Nein“ ist vorausgewählt, und es ändert sich nichts | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha02 über 0.1.0-alpha03 (Teststand) |
| In-12 | „Für alle“ eingerichtet: RunnersDesk beim zweiten Windows-Benutzer laufen lassen, zum ersten wechseln und den neueren Installer starten. Einmal abbrechen, dann noch einmal bis zum Ende | Er beendet RunnersDesk oder bittet darum. Nach „Abbrechen“ läuft die bisherige Version samt Oberfläche weiter, danach klappt das Update | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha04 auf 0.1.0-alpha05 (Teststände). Der Installer bittet darum, RunnersDesk zu beenden |

## Ergebnis von In-02: Download ohne Signatur

Gezählt sind die Klicks, die Browser und Windows zusätzlich zum Link und zum Doppelklick verlangen.

| Browser | Beim Herunterladen | Beim Starten |
|---|---|---|
| Firefox | keine Meldung berichtet | „Der Computer wurde durch Windows geschützt“, unbekannter Herausgeber. 2 Klicks: „Weitere Informationen“, dann „Trotzdem ausführen“ |
| Edge | „… wird häufig nicht heruntergeladen“, danach „Stellen Sie sicher, dass Sie … vertrauen“. 4 Klicks: drei Punkte, „Beibehalten“, kleiner Pfeil neben „Löschen“, „Trotzdem beibehalten“ | keine Meldung |

- **Schwierige Stellen:** In Edge ist nur „Löschen“ hervorgehoben, der Weg weiter steckt hinter dem kleinen Pfeil. Im blauen Fenster von Windows erscheint „Trotzdem ausführen“ erst nach „Weitere Informationen“. Beides gehört mit Bild in die Anleitung für die Vereine.
- **Je Browser eine Hürde:** Ein zweiter Download mit Firefox zeigte das blaue Fenster erneut, Windows merkt sich die Freigabe also nicht. Dass es nach Edge ausbleibt, liegt sehr wahrscheinlich an Edge, ist aber nur einmal beobachtet (Edge 159).
- Chrome ist nicht geprüft.
