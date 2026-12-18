# 0003. SQLite lokal, PostgreSQL im Server-Betrieb

Datum: 2026-12-18

## Status

Accepted

## Kontext

Lokal darf keine separate Datenbank installiert werden. Auf einem richtigen Server ist
PostgreSQL robuster (Sicherung, Betrieb, mehrere Vereine). Nachträglich eine zweite Datenbank zu
unterstützen ist teuer.

## Entscheidung

Die Anwendung unterstützt von Anfang an zwei Datenbanken über EF Core: SQLite (lokal, Standard)
und PostgreSQL (Server-Betrieb, empfohlen). SQLite bleibt auch im Server-Betrieb möglich.
Es gibt getrennte Migrationssätze je Datenbank. Fachlogik nutzt keine datenbankspezifischen
SQL-Befehle. CI testet gegen beide Datenbanken (PostgreSQL per Testcontainers).

## Konsequenzen

- Lokal keine Installation nötig, im Server-Betrieb eine bewährte Datenbank.
- Doppelter Aufwand für Migrationen und Tests.
- Unterschiede der Datenbanken (Datum/Zeit, Dezimalzahlen, Sortierung) müssen in Tests abgedeckt
  werden.
- Bei SQLite im Cluster läuft genau ein Pod.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
