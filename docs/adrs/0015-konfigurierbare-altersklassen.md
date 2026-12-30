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

Umsetzung der DLV-Vorlage (2026-12-23), am Original der DLO vom 25.07.2026 geprüft, **[V]**:

- U 23 ist nicht enthalten, weil sie sich mit „Männer/Frauen ab 20“ überschneidet. Ein Verein kann sie in einer Kopie anlegen und die Hauptklasse dafür auf 23 bis 29 Jahre begrenzen.
- Die DLO nennt keine letzte Masters-Klasse. Die Vorlage endet mit „100 und älter“.
- Die Kategorie „nicht-binär“ empfiehlt die DLO ohne Klassennamen. Die Kürzel mit `NB` sind unsere Wahl, ebenso `MHK` und `WHK` für die Hauptklasse.
- Mitgelieferte Klassen tragen nur ein Kürzel, keinen Text. Die Anzeige übersetzt es, denn die Oberfläche ist Deutsch und Englisch (A-95). Eigene Klassen behalten den Namen, den der Verein eintippt, in jeder Sprache.
- Höchststrecken gibt es bisher nur für U 8, U 10 und U 12 (2, 3 und 5 km Straße, Empfehlung im Anhang der DLO). Die Tabelle für die Jugend ist am 30.12.2026 am Original geprüft ([Technische Analyse](../tech-analyse.md), Abschnitt 4.1), aber noch nicht umgesetzt. Eine zu lange Strecke führt nur zu einem Hinweis.
- Zählt der Wettkampftag und ist nur der Jahrgang bekannt, fragt die Software nur dann nach dem Geburtsdatum, wenn es die Klasse ändert.

## Konsequenzen

- Neue Regeln ohne neue Programmversion.
- Spätere Regeländerungen verändern keine alten Ergebnisse.
- Tests müssen die Regeln der mitgelieferten Standards abdecken.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
