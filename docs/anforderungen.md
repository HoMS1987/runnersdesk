# Runners Competition Planner – Anforderungen

> Übernommen aus dem OneNote-Notizbuch „Runners Competition Planner (C# WPF)“,
> Seiten „Überblick“ und „Anforderungen/Lastenheft“ vom 31.01.2019.
> Inhalt unverändert, nur als Markdown formatiert.

## Überblick

Die Anwendung soll es ermöglichen, Lauf-Wettkämpfe zu planen und durchzuführen. Dazu müssen alle
Läuferdaten verwaltet werden, sowie Wettkämpfe angelegt werden können. Zum Abschluss soll eine
Auswertung erfolgen und Ergebnislisten ausgegeben werden (eventuell auch Urkunden für jeden Läufer).

## Anforderungen/Lastenheft

Desktopapplikation in C# / WPF

### Grundfunktionen

- Moderne, übersichtliche und leicht verständliche GUI
- Hilfe-Funktion zu wichtigsten Funktionen
- Verwalten der Läufer in einer Datenbank (SQLite) über die GUI
  - Anzeigen als Tabelle (Sortierbar nach Name, Geburtsjahr, usw.)
  - Anlegen
  - Verändern
  - Löschen
  - Säuberung der DB (löschen von Läufern, die Zeit X nicht mehr teilgenommen haben)
  - Datenbank passwortgeschützt (DSGVO)
- Erstellen eines neuen Wettkampfes
  - Nutzen schon vorhandener Läufer in DB (Vorschlagen existenter Einträge während des Tippens in
    der Eingabemaske)
  - Anlegen neuer Läufer
  - Zuordnung der Startnummer zum Läufer
  - Anlegen verschiedener Distanzen (z. B. 5 km, 10 km …)
  - Zugelassene Altersklassen für jede Distanz
  - Startgebühr für jede Distanz
  - Läufer werden automatisch anhand des Geburtsjahres der entsprechenden Altersklasse zugeordnet
- Erfassen der Ergebnisse
  - Eingabe von Starternummer und gelaufener Zeit (Plausibilitätscheck gegen die Distanz)
  - Anzeige der noch nicht eingetroffenen bzw. eingetragenen Läufer
  - Stoppuhr inklusive Button für Zeitnahme und Eingabe der Startnummer
- Auswertung des Wettkampfes
  - Generierung von Ergebnislisten (PDF)
    - Ergebnislisten immer pro Distanz
    - Gesamtwertung gemischt
    - Gesamtwertung getrennt nach M/W
    - Altersklassenwertung gemischt nach M/W
    - Altersklassenwertung getrennt nach M/W
- Speichern der Wettkampfergebnisse in DB
  - Späteres Abrufen von Wettkampfergebnissen
  - Anzeige der Läuferdaten nur nach Eingabe des DB-Passwortes
  - Ohne Passwort werden nur Startnummern anstelle der Namen angezeigt

### Optional

- Nutzerhandbuch
- Export der Läuferdatenbank in Excel
- Import von Teilnehmerdaten aus Excel
- Design von Urkunden
- Automatische Generierung der Urkunden anhand der Ergebnisse
- Sprache umschaltbar Deutsch/Englisch
- Mannschaften (z. B. Staffellauf oder Run & Bike)
- Cupwertung

> „Cupwertung“ stand im Original ohne Aufzählungszeichen unter der Optional-Liste und ist hier
> als optionaler Punkt eingeordnet.
