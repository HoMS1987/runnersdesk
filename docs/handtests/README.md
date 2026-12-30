# Tests von Hand

Stand: 30.12.2026

## Auf einen Blick

- Vieles prüfen automatische Tests bei jeder Änderung. Hier steht, was nur mit echten Geräten geht: Handys, WLAN, USB-Sticks, Drucker und ein zweiter Rechner.
- Je Thema gibt es eine Liste. Jede Zeile sagt, was zu tun ist, was passieren muss und wann es zuletzt geprüft wurde.
- Als geprüft gilt nur, was mit Datum und Gerät belegt ist. Alles andere steht auf „offen“.
- Ändert sich etwas an der geprüften Stelle, wird die Zeile wieder „offen“.
- Vor einem Release werden die mit **R** markierten Zeilen neu geprüft.
- Am 29.12.2026 ist fast alles auf einem Surface, einem zweiten PC, zwei Android-Handys und einem iPhone geprüft. Drei dabei gefundene Fehler der Zeitnahme sind behoben und auf iPhone und Android nachgeprüft. Offen sind vor allem die Generalprobe, Strom weg (S-05) und die Bedienung mit Hilfsmitteln. Vor einem Release wird das Update der App (APP-01, APP-13) mit der richtig signierten App wiederholt.

## Listen

| Liste | Inhalt |
|---|---|
| [Start und Symbol](start.md) | Starten, Freigabe der Firewall, Beenden, Herunterfahren |
| [Installer](installer.md) | Einrichten für einen und für alle, Update, entfernen |
| [Zeitnahme mit Handys](zeitnahme.md) | Verbinden, tippen, Verbindung weg, Uhr, zwei Laptops |
| [Android-App](android-app.md) | Installation, Speicher, WLAN |
| [Sicherung](sicherung.md) | USB-Stick, wiederherstellen, Strom weg |
| [Anmeldung und Benutzer](anmeldung.md) | Einrichten, zweiter Computer, Einladung, Druck |
| [Bedienung ohne Maus und mit Hilfsmitteln](bedienung.md) | Tastatur, Vorlesen, Vergrößern, Kontrastmodus |
| [Generalprobe](generalprobe.md) | Ein nachgestellter Lauf mit allem zusammen |

## So wird ein Ergebnis eingetragen

- **Bestanden:** Datum, Gerät und Stand des Programms, z. B. „bestanden 27.12.2026, iPhone 13, 0.1.0-alpha03“. Der Stand steht unter „Über RunnersDesk“. Bei einem Stand zwischen zwei Versionen genügt die Nummer des Pull Requests, z. B. „#61“.
- **Nicht bestanden:** Datum, Gerät und in einem Satz, was passiert ist. Dazu ein Issue. Die Zeile bleibt, bis die Korrektur geprüft ist.
- **Offen:** noch nie geprüft, oder seit einer Änderung nicht mehr. Dann steht dahinter, was früher galt.
- Ältere Ergebnisse stehen in der Git-Historie der Liste.
- Nur erfundene Namen verwenden, nie echte Läuferdaten.

Die Nummern bleiben fest. Neue Zeilen kommen ans Ende einer Tabelle, gelöschte Nummern werden nicht neu vergeben.
