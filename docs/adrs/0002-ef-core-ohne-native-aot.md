# 0002. EF Core als ORM, ohne Native AOT

Datum: 2026-12-18

## Status

Accepted

## Kontext

EF Core mit Native AOT ist laut Microsoft noch experimentell. Native AOT brächte schnelleren
Start, kleinere Dateien und weniger Speicher. Das zählt bei kurzlebigen Cloud-Funktionen, nicht
bei einer Anwendung, die einen Lauftag lang läuft. Der Eigentümer kennt EF Core aus der Arbeit.

## Entscheidung

Datenzugriff über EF Core. Die Anwendung wird ohne Native AOT veröffentlicht (self-contained,
optional ReadyToRun).

## Konsequenzen

- Alle EF-Core-Funktionen und Bibliotheken nutzbar, keine AOT-Einschränkungen.
- Etwas langsamerer Start und größere Pakete, für den Einsatzzweck unerheblich.
- Wechsel zu AOT wäre später nur mit Dapper oder einem reiferen EF Core möglich.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
