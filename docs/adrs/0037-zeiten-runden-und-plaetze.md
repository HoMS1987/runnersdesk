# 0037. Zeiten runden, Plätze vergeben und doppelte Zeiten nach den Leichtathletikregeln

Datum: 2026-12-23

## Status

Accepted

## Kontext

Die Internationalen Wettkampfregeln (IWR, Stand 01.11.2025) regeln die Handzeitnahme: Aufrunden (TR19.10), abweichende Uhren (TR19.11) und Plätze nach dem Einlauf (TR18.2). Verpflichtend sind sie für genehmigte Läufe. Kleine Vereine haben das Runden möglicherweise immer anders gehandhabt. Grundlage: [handzeitnahme.md](../handzeitnahme.md).

## Entscheidung

Vom Eigentümer entschieden am 2026-12-23:

- **Runden:** Standard ist die Regel, also Straße und Gelände auf die volle Sekunde aufrunden, Bahn auf die Zehntelsekunde. Der Verein kann das ändern. Das „?“ an der Einstellung erklärt die Regel.
- **Plätze** richten sich nach dem Einlauf, nicht nach der gerundeten Zeit. Einen gleichen Platz gibt es nur, wenn der Verein ihn setzt.
- **Dieselbe Nummer doppelt am selben Gerät:** Der erste Tipp gilt.
- **Dieselbe Nummer auf zwei Geräten:** Die längere Zeit gilt. Bei drei Geräten gilt die Zeit, die zwei gemeinsam haben, sonst die mittlere. Verglichen wird nach dem Runden.
- **Prüfliste:** Liegen die Zeiten mehr als eine Sekunde auseinander, kommt der Fall wie bisher auf die Prüfliste.
- **Start:** Die Uhr startet nie automatisch, sondern immer von Hand (A-43). Das passt zu TR19.18.

Vorschläge zur Umsetzung:

- Zur Auswahl stehen „Aufrunden (Regel)“, „Kaufmännisch runden“ und „Nachkommastellen weglassen“. Ob ein Wettbewerb auf der Bahn stattfindet, wird je Wettbewerb angegeben; voreingestellt ist die Straße.
- Jeder Wettbewerb merkt sich die gewählte Rundung, denn eine Veranstaltung kann Straße und Bahn haben. Eine spätere Änderung verändert frühere Ergebnisse nicht.
- Gespeichert werden immer die genauen Zeiten in ganzen Millisekunden. Gerundet wird einmal, an der fertigen Laufzeit.
- Beim Stundenlauf wird die Strecke auf ganze Meter abgerundet (TR18.3).

## Konsequenzen

- Mit der Voreinstellung entsprechen Runden, Plätze und abweichende Zeiten den IWR, ohne dass der Verein etwas einstellt.
- Wer anders rundet, weicht von den IWR ab. Bei genehmigten Läufen kann das ein Problem sein; darauf weist der Text am „?“ hin.
- Zwei Läufer mit gleicher Zeit auf verschiedenen Plätzen wirken in der Liste auf den ersten Blick falsch. Die Hilfe erklärt das.
- Die längere von zwei Zeiten kann bei knappem Einlauf die Reihenfolge verschieben. Dann entscheidet der Verein über den Platz.

Siehe auch: [ADR 0006](0006-zeitnahme-als-eigene-web-app.md), [ADR 0020](0020-fremde-zeiten-per-dateiimport.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
