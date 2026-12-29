# 0011. PDF-Erzeugung mit PDFsharp und MigraDoc

Datum: 2026-12-18

## Status

Accepted, ergänzt durch ADR 0047 (FreePDF, die Fortführung unter MIT)

## Kontext

Ergebnislisten, Startlisten, Kassenübersicht und Urkunden werden als PDF erzeugt. QuestPDF hat
keine OSI-Lizenz und würde die kostenlose Signatur über SignPath gefährden ([Technische Analyse](../tech-analyse.md), Abschnitt 5).

## Entscheidung

- Urkunden: Hintergrund als PDF oder Bild hochladen, Felder per Drag & Drop platzieren,
  Speicherung als JSON, Erzeugung mit PDFsharp (MIT).
- Listen: feste Vorlagen mit MigraDoc (MIT). Typst bleibt eine spätere Option.
- Kein QuestPDF.
- Schriften mit freier Lizenz (SIL OFL) werden mitgeliefert.

## Konsequenzen

- Keine Lizenzkonflikte mit OSI-Lizenz und SignPath.
- Listenlayouts sind etwas aufwendiger zu programmieren als mit QuestPDF.
- Vereine gestalten Urkunden mit vertrauten Werkzeugen (Word, Canva).

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
