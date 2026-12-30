# 0048. Excel-Dateien mit ExcelDataReader lesen

Datum: 2026-12-30

## Status

Proposed

## Kontext

Voranmeldungen, Läuferdaten und fremde Zeiten kommen als Excel- oder Textdatei (A-08, A-30, A-54). Für Excel braucht es eine Bibliothek unter einer OSI-Lizenz ([ADR 0012](0012-lizenzen-und-code-signatur.md)). Vereine haben oft alte Dateien (`.xls`), und die Dateien kommen von außen: Eine beschädigte oder absichtlich aufgeblähte Datei darf den Server nicht lahmlegen.

Geprüft am 2026-12-30:

| Paket | Lizenz | Liest `.xls` | Weitere Pakete unter .NET 10 | Anmerkung |
|---|---|---|---|---|
| ExcelDataReader 3.9.0 | MIT | ja | keine | seit Jahren gepflegt, letzte Änderung 2026-12-24 |
| ClosedXML 0.105.1 | MIT | nein | mehrere, darunter SixLabors.Fonts | liest und schreibt |
| Open XML SDK 3.5.1 | MIT | nein | eines | sehr nah am Dateiformat, viel eigener Code |
| MiniExcel 2.0.1 | Apache-2.0 | nein | mehrere | Repository auf GitHub archiviert |

## Entscheidung

- Excel-Dateien liest ExcelDataReader. Es wird nur in einer Klasse verwendet (`ExcelTable`), damit ein Wechsel klein bleibt.
- Textdateien mit Trennzeichen liest eigener Code. ExcelDataReader könnte das auch, liefert aber keine Zeilennummern der Datei, und eine Auswahl der Buchstaben für polnische Dateien brauchen wir ohnehin.
- Vor dem Lesen gelten Grenzen für die Größe der Datei, den entpackten Inhalt, Zeilen und Zellen.

## Konsequenzen

- Ein Paket mehr, ohne weitere Abhängigkeiten.
- Excel-Dateien **schreiben** (Export, A-08) kann ExcelDataReader nicht. Dafür ist später eine eigene Entscheidung nötig.
- OpenDocument (`.ods`, LibreOffice) wird nicht gelesen. Die Software erkennt solche Dateien und sagt, dass sie als Excel-Datei zu speichern sind.

Quellen, abgerufen am 2026-12-30: [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader), [ClosedXML](https://github.com/ClosedXML/ClosedXML), [Open XML SDK](https://github.com/dotnet/Open-XML-SDK), [MiniExcel](https://github.com/mini-software/MiniExcel), Angaben zu Paketen von [NuGet](https://www.nuget.org/)
