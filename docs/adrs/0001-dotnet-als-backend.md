# 0001. .NET 10 und ASP.NET Core als Backend

Datum: 2026-12-18

## Status

Accepted

## Kontext

Die Hauptanwendung muss auf Windows, Linux und macOS (x64 und arm64) laufen, lokal auf einem
Laptop ebenso wie als Server im Container. Verglichen wurden .NET, Go, TypeScript (Node/Bun),
Kotlin/Ktor und Rust ([Technische Analyse](../tech-analyse.md), Abschnitt 1). Der Eigentümer kennt C# am besten. Die schwierigen
Teile des Produkts liegen in Zeitnahme, Datenmodell und PDF-Erzeugung, nicht in der Sprache.

## Entscheidung

Das Backend wird mit ASP.NET Core auf .NET 10 (LTS) entwickelt und self-contained für alle
sechs Plattform-Kombinationen ausgeliefert. Die Anwendung ist ein Prozess, der API, Echtzeit-
Verbindung und die statischen Dateien der Oberflächen bereitstellt.

## Konsequenzen

- Vorhandene C#-Erfahrung trägt direkt; reifes Ökosystem für SQLite, EF Core, Tests und PDF.
- Self-contained-Pakete sind größer als Go-Binaries (grob 40 bis 80 MB je Plattform, ungeprüft).
- .NET 10 hat Support bis November 2028; Upgrades im Zweijahrestakt einplanen.
- Go bleibt die dokumentierte Alternative, falls Paketgröße wichtiger wird.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
