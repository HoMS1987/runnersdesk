# 0015. Konfigurierbare Altersklassen-Standards

Datum: 2026-12-18

## Status

Accepted

## Kontext

Altersklassen unterscheiden sich je Verband und Land (DLV nach DLO, ÖLV, Swiss Running, WMA),
z. B. beim Stichtag und bei der ersten Masters-Klasse ([Technische Analyse](../tech-analyse.md), Abschnitt 4).

## Entscheidung

- Altersklassen-Standards sind Daten, keine Programmlogik: Stichtagsregel, Klassengrenzen,
  Distanzbeschränkungen.
- Mitgeliefert: DLV nach DLO (Stand 25.07.2026), weitere Vorlagen nach Prüfung der Regelwerke.
- Vereine können Vorlagen kopieren und eigene Standards anlegen.
- Jede Veranstaltung speichert einen Snapshot des verwendeten Standards.
- Ein Cup legt einen Standard fest; abweichende Cup-Läufe erzeugen eine Warnung.

## Konsequenzen

- Neue Regeln ohne neue Programmversion.
- Spätere Regeländerungen verändern keine alten Ergebnisse.
- Tests müssen die Regeln der mitgelieferten Standards abdecken.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
