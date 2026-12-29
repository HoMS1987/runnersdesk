# Handtests: Installer

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: vor jedem Release neu prüfen.

Gilt für den Installer für Windows. Gebraucht werden zwei Installer mit verschiedenen Versionen, ein Laptop ohne RunnersDesk und für In-05, In-06 und In-12 ein zweiter Windows-Benutzer ohne Administratorrechte.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| In-01 **R** | Installer starten, „Nur für mich“ wählen, am Ende RunnersDesk starten | Kein Administrator nötig. Symbol neben der Uhr, Browser öffnet sich, Eintrag im Startmenü | bestanden 29.12.2026, Surface Pro 7 und Android (App und Edge), 0.1.0-alpha02. In Edge kamen beim ersten Versuch gut zwei Minuten lang keine Zeiten an, erst nach dem Neuladen alle; beim zweiten Versuch trat das nicht auf, Ursache unbekannt |
| In-02 | Den Installer aus dem Internet laden und starten | Aufschreiben, was Windows und der Browser melden, und wie viele Klicks es braucht | offen. Aus Nextcloud gestartet kam am 29.12.2026 keine Warnung; das sagt nichts über den Download, weil dort die Markierung „aus dem Internet“ fehlen kann |
| In-03 **R** | Nach In-01 mit verbundenem Handy den neueren Installer starten | Er nennt beide Versionen, fragt nicht nach der Art und fragt vor dem Beenden. Danach sind Verein und Zeiten da, das Handy verbindet sich wieder. Die Seite im Browser des Handys schließen und neu öffnen: „Über RunnersDesk“ nennt die neue Version | Update und Zeiten bestanden 29.12.2026, Surface Pro 7, mit der Android-App (0.1.0-alpha02 auf 0.1.0-alpha03) und mit Edge auf Android (0.1.0-alpha04 auf 0.1.0-alpha05, Teststände). Neue Seite nach dem Update: Mit 0.1.0-alpha05 fragt Edge bei jedem Öffnen den Server, der Wechsel auf eine neuere Version ist noch offen |
| In-04 **R** | Entfernen, dann „Für alle Benutzer“ wählen und dem Administrator zustimmen | RunnersDesk startet, ohne selbst nach der Freigabe zu fragen. Ein Handy erreicht die Seite über den QR-Code | offen |
| In-05 **R** | Nach In-04 einen Verein anlegen, RunnersDesk beenden, als zweiter Windows-Benutzer anmelden und starten | Derselbe Verein erscheint. Ein neuer Benutzer lässt sich anlegen, auch der erste sieht ihn danach | offen |
| In-06 | Nach In-05 nicht beenden, zum ersten Windows-Benutzer wechseln und RunnersDesk starten | Nur die Oberfläche öffnet sich, der Verein ist da | offen |
| In-07 | Nach In-04 den neueren Installer als Benutzer ohne Administratorrechte starten | Windows fragt nach dem Passwort eines Administrators. Mit Passwort klappt das Update, alle Daten sind da | offen |
| In-08 | RunnersDesk entfernen, während es läuft, dann beenden und noch einmal | Erst lehnt es ab und nennt den Grund. Danach ist es weg, und der Datenordner ist noch da. Die Freigabe in der Firewall ist nach „Für alle“ auch weg, nach „Nur für mich“ bleibt sie stehen | „Nur für mich“ bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha03 (Teststand). „Für alle“ offen |
| In-09 | Nach In-08 wieder auf dieselbe Art einrichten | Der Verein ist wieder da | „Nur für mich“ bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha04 (Teststand) |
| In-10 | Sichern, entfernen, auf die andere Art einrichten, Sicherung wiederherstellen | Der Verein ist da | offen |
| In-11 | Den älteren Installer über die neuere Version starten | Er warnt, „Nein“ ist vorausgewählt, und es ändert sich nichts | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha02 über 0.1.0-alpha03 (Teststand) |
| In-12 | „Für alle“ eingerichtet: RunnersDesk beim zweiten Windows-Benutzer laufen lassen, zum ersten wechseln und den neueren Installer starten. Einmal abbrechen, dann noch einmal bis zum Ende | Er beendet RunnersDesk oder bittet darum. Nach „Abbrechen“ läuft die bisherige Version samt Oberfläche weiter, danach klappt das Update | offen |
