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
- Ergänzt am 29.12.2026: Die Pakete für Windows und Linux nutzen ReadyToRun, zusammen mit `TieredCompilationQuickJitForLoops=false` für die Passwortrechnung. Auf einem Surface dauerte die erste Anmeldung nach einem Start 1,5 bis 6,4 s, teils weil das Gerät voll ausgelastet war. Auf dem PC des Eigentümers sank sie von 1,0 bis 2,0 s auf rund 0,6 s, jede weitere braucht wie bisher 0,3 bis 0,4 s. Das ZIP für Windows wächst um 10 MB auf 78 MB. Das Container-Image bleibt, wie es ist.
- Wechsel zu AOT wäre später nur mit Dapper oder einem reiferen EF Core möglich.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
