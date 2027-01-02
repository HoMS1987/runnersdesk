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
- Höchststrecken auf der Straße gibt es für U 8 bis U 20 ([Technische Analyse](../tech-analyse.md), Abschnitt 4.1), für die Jugend seit dem 2026-12-30. Eine zu lange Strecke führt nur zu einem Hinweis.
- Zählt der Wettkampftag und ist nur der Jahrgang bekannt, fragt die Software nur dann nach dem Geburtsdatum, wenn es die Klasse ändert.

Weitere Vorlagen, freigegeben vom Eigentümer am 2026-12-30:

- **Swiss Athletics** nach der WO 2026, **WMA** nach den Regeln vom Oktober 2026 und **Zehn-Jahres-Klassen** ohne Verband dahinter. Belege stehen in der [Technischen Analyse](../tech-analyse.md), Abschnitt 4.
- Für Österreich gibt es keine Vorlage, weil das Regelwerk des ÖLV nicht zu finden war.
- Nicht-binäre Klassen ergänzen wir auch bei Swiss Athletics und den Zehn-Jahres-Klassen **[V]**. Die WMA kennt nur Frauen und Männer, dort bleibt es dabei **[V]**.

Eigene Altersklassen, freigegeben vom Eigentümer am 2027-01-02:

- Veranstaltung und Wettbewerb speichern weiter eine Kopie. Sie merkt sich zusätzlich, von welchen Altersklassen des Vereins sie stammt. Eine Änderung erreicht damit jede Veranstaltung, die nicht abgeschlossen ist, und die Altersklasse aller Gemeldeten wird neu berechnet. Abgeschlossene bleiben, wie sie sind.
- Der Verein trägt je Klasse nur das Anfangsalter ein. Sie endet, wo die nächste beginnt, deshalb gibt es keine Lücken und keine Überschneidungen. Die Altersgrenzen gelten für alle Geschlechter.
- Höchststrecken gehen beim Kopieren verloren. Bisher zeigt sie keine Seite an.

## Konsequenzen

- Neue Regeln ohne neue Programmversion.
- Spätere Regeländerungen verändern keine alten Ergebnisse.
- Ändert der Verein eigene Altersklassen, behalten die Meldungen gelöschter Personen den alten Namen der Klasse, denn ihr Jahrgang fehlt. In einer offenen Veranstaltung können so zwei Namen nebeneinander stehen.
- Tests müssen die Regeln der mitgelieferten Standards abdecken.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
