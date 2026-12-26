# Handtests: Installer

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: vor jedem Release neu prüfen.

Gilt für den Installer für Windows. Gebraucht werden zwei Installer mit verschiedenen Versionen, ein Laptop ohne RunnersDesk und für In-05, In-06 und In-12 ein zweiter Windows-Benutzer ohne Administratorrechte.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| In-01 **R** | Installer starten, „Nur für mich“ wählen, am Ende RunnersDesk starten | Kein Administrator nötig. Symbol neben der Uhr, Browser öffnet sich, Eintrag im Startmenü | offen |
| In-02 | Den Installer aus dem Internet laden und starten | Aufschreiben, was Windows und der Browser melden, und wie viele Klicks es braucht | offen |
| In-03 **R** | Nach In-01 mit verbundenem Handy den neueren Installer starten | Er nennt beide Versionen, fragt nicht nach der Art und fragt vor dem Beenden. Danach sind Verein und Zeiten da, das Handy verbindet sich wieder | offen |
| In-04 **R** | Entfernen, dann „Für alle Benutzer“ wählen und dem Administrator zustimmen | RunnersDesk startet, ohne selbst nach der Freigabe zu fragen. Ein Handy erreicht die Seite über den QR-Code | offen |
| In-05 **R** | Nach In-04 einen Verein anlegen, RunnersDesk beenden, als zweiter Windows-Benutzer anmelden und starten | Derselbe Verein erscheint. Ein neuer Benutzer lässt sich anlegen, auch der erste sieht ihn danach | offen |
| In-06 | Nach In-05 nicht beenden, zum ersten Windows-Benutzer wechseln und RunnersDesk starten | Nur die Oberfläche öffnet sich, der Verein ist da | offen |
| In-07 | Nach In-04 den neueren Installer als Benutzer ohne Administratorrechte starten | Windows fragt nach dem Passwort eines Administrators. Mit Passwort klappt das Update, alle Daten sind da | offen |
| In-08 | RunnersDesk entfernen, während es läuft, dann beenden und noch einmal | Erst lehnt es ab und nennt den Grund. Danach ist es weg, die Freigabe in der Firewall auch, und der Datenordner ist noch da | offen |
| In-09 | Nach In-08 wieder auf dieselbe Art einrichten | Der Verein ist wieder da | offen |
| In-10 | Sichern, entfernen, auf die andere Art einrichten, Sicherung wiederherstellen | Der Verein ist da | offen |
| In-11 | Den älteren Installer über die neuere Version starten | Er warnt, „Nein“ ist vorausgewählt, und es ändert sich nichts | offen |
| In-12 | „Für alle“ eingerichtet: RunnersDesk beim zweiten Windows-Benutzer laufen lassen, zum ersten wechseln und den neueren Installer starten. Einmal abbrechen, dann noch einmal bis zum Ende | Er beendet RunnersDesk oder bittet darum. Nach „Abbrechen“ läuft die bisherige Version samt Oberfläche weiter, danach klappt das Update | offen |
