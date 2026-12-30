# 0048. Excel-Dateien mit ExcelDataReader lesen

Datum: 2026-12-30

## Status

Proposed

## Kontext

Voranmeldungen, Läuferdaten und fremde Zeiten kommen als Excel- oder Textdatei (A-08, A-30, A-54). Auch Dateien aus LibreOffice (OpenDocument, `.ods`) sollen direkt gehen **[E]**, 30.12.2026. Für Excel braucht es eine Bibliothek unter einer OSI-Lizenz ([ADR 0012](0012-lizenzen-und-code-signatur.md)). Vereine haben oft alte Dateien (`.xls`), und die Dateien kommen von außen: Eine beschädigte oder absichtlich aufgeblähte Datei darf den Server nicht lahmlegen.

Geprüft am 2026-12-30:

| Paket | Lizenz | Liest `.xls` | Weitere Pakete unter .NET 10 | Anmerkung |
|---|---|---|---|---|
| ExcelDataReader 3.9.0 | MIT | ja | keine | seit Jahren gepflegt, letzte Änderung 2026-12-24 |
| ClosedXML 0.105.1 | MIT | nein | mehrere, darunter SixLabors.Fonts | liest und schreibt |
| Open XML SDK 3.5.1 | MIT | nein | eines | sehr nah am Dateiformat, viel eigener Code |
| MiniExcel 2.0.1 | Apache-2.0 | nein | mehrere | Repository auf GitHub archiviert |
| NPOI 2.8.2 | eigene Vereinbarung für das fertige Paket, Quellcode Apache-2.0 | ja | elf, darunter SkiaSharp | liest und schreibt |

## Entscheidung

- Excel-Dateien liest ExcelDataReader. Es wird nur in einer Klasse verwendet (`ExcelTable`), damit ein Wechsel klein bleibt.
- Textdateien mit Trennzeichen liest eigener Code. ExcelDataReader könnte das auch, liefert aber keine Zeilennummern der Datei, und eine Auswahl der Buchstaben für polnische Dateien brauchen wir ohnehin.
- OpenDocument-Dateien liest eigener Code (`OpenDocumentTable`). Eine solche Datei ist ein ZIP-Archiv mit XML, und beides kann .NET selbst. Ein passendes, weit verbreitetes Paket hat eine kurze Suche auf NuGet nicht ergeben.
- Vor dem Lesen gelten Grenzen für die Größe der Datei, den entpackten Inhalt, Zeilen und Zellen.

**Alternative: eine Bibliothek zum Lesen und Schreiben.** Das wäre naheliegend, weil der Export (A-08) später auch Excel-Dateien schreiben soll. Alte `.xls`, wie sie auch Tria exportiert, liest aber keine der geprüften Bibliotheken mit einer passenden Lizenz außer ExcelDataReader. Es blieben also zwei, und zum Lesen käme eine größere dazu. Lesen und Schreiben haben hier auch keinen gemeinsamen Code: Das eine muss fremde Dateien aller Art verstehen, das andere schreibt eine einfache Tabelle.

## Konsequenzen

- Ein Paket mehr, ohne weitere Abhängigkeiten.
- Excel-Dateien **schreiben** (Export, A-08) kann ExcelDataReader nicht. Dafür ist später eine eigene Entscheidung nötig. Ein Kandidat ist SpreadCheetah (MIT, unter .NET 10 ohne weitere Pakete); ausprobiert ist es noch nicht. `.ods` zu schreiben ist nicht vorgesehen, weil LibreOffice auch `.xlsx` öffnet.
- Den Code für OpenDocument pflegen wir selbst. Das Format ist ein offener Standard, und der Code liest nur Werte und Texte, keine Formeln und keine Formatierung.

Quellen, abgerufen am 2026-12-30: [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader), [ClosedXML](https://github.com/ClosedXML/ClosedXML), [Open XML SDK](https://github.com/dotnet/Open-XML-SDK), [MiniExcel](https://github.com/mini-software/MiniExcel), [NPOI](https://github.com/nissl-lab/npoi) mit [Vereinbarung](https://github.com/nissl-lab/npoi/blob/master/OSMFEULA.txt), [SpreadCheetah](https://github.com/sveinungf/spreadcheetah), [OpenDocument 1.3](https://docs.oasis-open.org/office/OpenDocument/v1.3/os/part3-schema/OpenDocument-v1.3-os-part3-schema.html), Angaben zu Paketen von [NuGet](https://www.nuget.org/)
