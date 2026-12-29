# 0047. FreePDF statt PDFsharp

Datum: 2026-12-30

## Status

Accepted, ergänzt ADR 0011

## Kontext

[ADR 0011](0011-pdf-mit-pdfsharp-und-migradoc.md) wählt PDFsharp und MigraDoc unter der MIT-Lizenz. Seit Version 6.5.0 vom 2026-10-13 gibt es beide nur noch unter der AGPL oder einer kostenpflichtigen Lizenz. Die letzte stabile Version unter MIT ist 6.2.4.

Die AGPL allein wäre kein Hindernis, RunnersDesk steht selbst unter ihr. Version 6.5.1 hängt aber von dem Paket `empira.License` ab. Es prüft Lizenzschlüssel, sein Quellcode war im öffentlichen Repository nicht zu finden, und als Lizenz steht dort nur „Copyright empira Software GmbH“. Das verstößt gegen [ADR 0012](0012-lizenzen-und-code-signatur.md): Alle Abhängigkeiten brauchen eine OSI-Lizenz.

FreePDF führt PDFsharp und MigraDoc ab 6.2.4 unter MIT fort. Stand 2026-12-30:

- Herausgeber ist die IO7 Software AS aus Kristiansand in Norwegen, gegründet 2012, mit rund 5 Millionen NOK Umsatz im Jahr 2025. Der Entwickler ist laut Register Vorsitzender des Verwaltungsrats.
- Seit dem 2026-10-30 gab es 36 Versionen. Eine gemeldete Schwachstelle in einer Abhängigkeit ist mit 7.23.1 behoben.
- Alle 640 Commits seit Oktober stammen von einer Person. Pflege gibt es laut Projekt nach Kräften, ohne zugesagte Fristen.

## Entscheidung

- RunnersDesk nutzt FreePDF (`io7.FreePDF.Layout`).
- Der Code verwendet nur, was es auch in PDFsharp und MigraDoc 6.2.4 gibt. So bleibt der Rückweg kurz.
- Neue Versionen kommen wie bei allen Paketen über Renovate und nur nach Freigabe.

## Konsequenzen

- Es bleibt bei freien Lizenzen, und Korrekturen sind weiter zu erwarten.
- FreePDF ist jung und hängt an einer Person. Ob es auf Dauer gepflegt wird, ist offen.
- Endet die Pflege, gibt es drei Wege: zurück zu PDFsharp 6.2.4, eine eigene Fassung aus dem MIT-Quellcode oder Typst (ADR 0011). PDFsharp 6.2.4 verlangt eine Version von `System.Security.Cryptography.Pkcs`, für die NuGet Schwachstellen meldet; dort müsste das Projekt selbst eine neuere festlegen.

Quellen, abgerufen am 2026-12-30:

- [FreePDF](https://github.com/io7/FreePDF) mit [Regeln zur Pflege](https://github.com/io7/FreePDF/blob/main/docs/support-policy.md) und [Meldung von Schwachstellen](https://github.com/io7/FreePDF/blob/main/SECURITY.md)
- [IO7 Software AS im norwegischen Unternehmensregister](https://virksomhet.brreg.no/en/oppslag/enheter/998575591)
- [empira.License auf NuGet](https://www.nuget.org/packages/empira.License)
- [Änderungen in PDFsharp](https://docs.pdfsharp.net/General/History.html)
