# 0010. Verein als Mandant und global eindeutige IDs

Datum: 2026-12-18

## Status

Proposed

## Kontext

Die Software soll für viele Vereine attraktiv sein; ein Server soll mehrere Vereine getrennt
verwalten können. Für Cup und Ausleihe müssen Daten aus verschiedenen Installationen
zusammengeführt werden.

## Entscheidung

- Jeder Verein ist ein eigener Bereich (Mandant), auch im lokalen Betrieb.
- Alle vereinsbezogenen Tabellen tragen eine Vereins-ID, durchgesetzt über einen globalen
  Abfragefilter in EF Core.
- Alle Entitäten haben UUIDs als Schlüssel.

## Konsequenzen

- Späteres Hosting mehrerer Vereine ohne Umbau.
- Zusammenführen von Daten ohne ID-Kollisionen.
- Etwas mehr Komplexität im lokalen Einzelvereinsbetrieb.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
