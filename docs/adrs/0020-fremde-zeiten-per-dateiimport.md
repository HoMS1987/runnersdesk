# 0020. Fremde Zeitmessung über einen allgemeinen Dateiimport

Datum: 2026-12-19

## Status

Accepted

## Kontext

Vereine nutzen verschiedene Zeitmesssysteme, von TriaZeit bis zu Transpondern. Eigene Anbindungen je
Hersteller wären aufwendig und müssten dauerhaft gepflegt werden. Grundlage:
[tria-analyse.md](../tria-analyse.md).

## Entscheidung

- Zeiten kommen über einen allgemeinen Import von Text- und CSV-Dateien mit Spaltenzuordnung. Die Zuordnung
  wird gespeichert. Für TriaZeit (`.trz`) liegt eine fertige Zuordnung bei.
- Importierte Zeiten sind eine eigene Quelle im Ereignisprotokoll
  ([ADR 0006](0006-zeitnahme-als-eigene-web-app.md)), neben „Handy“ und „manuell“.
- Nach dem Import zeigt ein Bericht, was übernommen wurde, was nicht und warum.
- Es gibt keine eigenen Anbindungen für einzelne Hersteller.

## Konsequenzen

- Jedes System mit passendem Dateiexport ist nutzbar, ohne dass wir es kennen müssen.
- Mehrfaches Einlesen derselben Datei darf keine doppelten Einträge erzeugen.
- Live-Übertragung aus fremden Systemen gibt es damit zunächst nicht.
- Dateien mit Uhrzeiten brauchen die passende Startzeit. Weicht die Uhr des fremden Systems ab, muss sich ein
  Versatz eintragen lassen.
- Ergänzung vom 2026-12-23: Eine direkte Anbindung oder ein eigenes Zeitmesssystem bleibt für später möglich **[E]**, beschlossen ist nichts davon. Sie wäre eine weitere Quelle im Ereignisprotokoll und bräuchte einen eigenen ADR. Siehe [Feature-Ideen](../feature-ideen.md), Abschnitt H.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
