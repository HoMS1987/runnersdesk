# 0016. Erweiterbare Wertungsarten

Datum: 2026-12-18

## Status

Accepted

## Kontext

Stufe 1 braucht „Zeit über feste Strecke“ und „Strecke in fester Zeit“ (Stundenlauf). Später
kommen weitere Arten hinzu (Gewichtslauf, Mehrkampf, Mannschaft, Handicap).

## Entscheidung

Wertungsarten sind Implementierungen einer gemeinsamen Schnittstelle, die aus Meldungen und
Zeitnahme-Ereignissen Ergebnisse berechnet. Stufe 1 liefert die beiden genannten Arten.

## Konsequenzen

- Neue Wertungsarten ohne Umbau des Kerns.
- Die Schnittstelle muss früh allgemein genug entworfen werden, ohne spätere Arten schon
  vollständig zu kennen.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
