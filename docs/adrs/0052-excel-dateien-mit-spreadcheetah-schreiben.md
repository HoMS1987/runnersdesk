# 0052. Excel-Dateien mit SpreadCheetah schreiben

Datum: 2027-01-01

## Status

Accepted. Ergänzt [ADR 0048](0048-excel-dateien-mit-exceldatareader.md), der das Lesen festlegt.

## Kontext

Läufer, Meldungen und Ergebnisse sollen als Excel-Datei aus RunnersDesk herauskommen (A-08). ExcelDataReader kann nur lesen. Gebraucht werden einfache Tabellen mit Überschriften, Datum, Zeiten und mehreren Blättern, keine Formeln und keine Diagramme. Namen und Vereine kommen von außen: Ein Text wie `=1+1` darf in Excel nicht als Formel wirken.

Geprüft am 2027-01-01:

| Paket | Lizenz | Weitere Pakete unter .NET 10 | Anmerkung |
|---|---|---|---|
| SpreadCheetah 1.29.0 | MIT | keine | schreibt nur, wird gepflegt |
| ClosedXML 0.105.1 | MIT | fünf | kann viel mehr, als hier gebraucht wird |
| Open XML SDK 3.5.1 | MIT | eines | sehr nah am Dateiformat, viel eigener Code |
| MiniExcel 2.0.1 | Apache-2.0 | drei | Repository auf GitHub archiviert |
| LargeXlsx 2.0.2 | auf NuGet und GitHub nicht eindeutig erkannt | keine | kein Vorteil gegenüber SpreadCheetah |
| NPOI 2.8.2 | eigene Vereinbarung für das fertige Paket | elf | groß, darunter SkiaSharp |
| EPPlus 8.7.4 | eigene Bedingungen | sechs | nicht näher geprüft, weil keine OSI-Lizenz angegeben ist |

## Entscheidung

- Excel-Dateien schreibt SpreadCheetah **[E]**, 01.01.2027. Es wird nur in einer Klasse verwendet, damit ein Wechsel klein bleibt.
- Geschrieben wird nur `.xlsx`. LibreOffice öffnet das Format ebenfalls.
- Datum und Zeiten stehen als echte Werte in der Datei, damit Excel damit sortieren und rechnen kann. Alles, was jemand eingegeben hat, steht als Text darin.

**Alternative: selbst schreiben.** Eine `.xlsx` ist ein ZIP-Archiv mit XML, und die Listen sind einfach. Dann müssten wir aber Formate, unerlaubte Zeichen und Eigenheiten von Excel selbst pflegen, um ein Paket von rund 460 kB zu sparen.

## Konsequenzen

- Ein Paket mehr, ohne weitere Abhängigkeiten.
- Eine Probedatei mit zwei Blättern ließ sich in Excel öffnen und mit ExcelDataReader zurücklesen. Umlaute, polnische Buchstaben, Datum, Zeit, Filter und der Text `=1+1` kamen richtig an. Zwei Blätter mit je 5.000 Zeilen brauchten auf dem Entwicklungsrechner 74 ms. Mit LibreOffice ist das noch nicht geprüft.
- Eine Excel-Datei ist nicht verschlüsselt. Wer Läufer ausgibt, wird darauf hingewiesen.

Quellen, abgerufen am 2027-01-01: [SpreadCheetah](https://github.com/sveinungf/spreadcheetah), [ClosedXML](https://github.com/ClosedXML/ClosedXML), [Open XML SDK](https://github.com/dotnet/Open-XML-SDK), [MiniExcel](https://github.com/mini-software/MiniExcel), [LargeXlsx](https://github.com/salvois/LargeXlsx), [NPOI](https://github.com/nissl-lab/npoi), Angaben zu Paketen von [NuGet](https://www.nuget.org/)
