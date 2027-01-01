# Excel-, LibreOffice- und Textdateien einlesen

Stand: 30.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Die Bibliothek regelt [ADR 0048](../adrs/0048-excel-dateien-mit-exceldatareader.md).

## Auf einen Blick

- Der Server kann Läufer und Zeiten aus Dateien von Excel und LibreOffice und aus Textdateien (CSV) lesen. Für beides gibt es eine Seite.
- Trennzeichen, Umlaute und Überschriften erkennt die Software selbst. Die Zuordnung der Spalten ist ein Vorschlag, den der Verein später ändern kann.
- Was unklar oder falsch ist, steht mit Zeilennummer und Grund dabei. Eine schlechte Zeile hält die anderen nicht auf.
- Aus „48:42“ machen Excel und LibreOffice 48 Stunden. Die Software versteht es trotzdem als 48 Minuten und 42 Sekunden **[E]**.
- Zu große, beschädigte oder mit Passwort geschützte Dateien werden mit einem Grund abgelehnt.
- Die Exporte von Tria und TriaZeit sind nach deren öffentlichem Quellcode berücksichtigt, aber noch nicht mit einer echten Datei geprüft. Offen sind die Dateien der Anmeldeportale (Abschnitt „Offen“).

## Ziel

Voranmeldungen (A-30), Läuferdaten (A-08) und Zeiten anderer Programme (A-54) sollen ohne Handarbeit übernommen werden. Der Baustein bekommt eine Datei und liefert Werte und Kennungen für Probleme. Er kennt weder Datenbank noch Anmeldung und schreibt nichts ins Protokoll, denn der Inhalt sind Personendaten.

## Nicht-Ziele

- Keine Seite, keine Adresse, keine Tabellen in der Datenbank. Die Seite für Meldungen beschreibt der [Entwurf zu den Seiten](2026-12-30-seiten-testlauf-design.md). Was mit den gelesenen Zeilen geschieht, steht im [Entwurf zum Datenmodell](2026-12-30-datenmodell-design.md).
- Kein Vergleich mit schon gespeicherten Läufern und keine Entscheidung, was übernommen wird.
- Kein Export nach Excel (A-08, siehe [ADR 0052](../adrs/0052-excel-dateien-mit-spreadcheetah-schreiben.md)) und keine Ergebnisse für den Cup (A-75).
- Den Wohnort liest der Baustein seit dem 30.12.2026. E-Mail, Anschrift und Nationalität liest er noch nicht. Sie sind freiwillige Angaben (A-06) und kommen mit der Läuferdatei dazu **[V]**.

## Ablauf in drei Schritten

1. **Datei zu Tabelle:** `TableFile.Read` macht aus der Datei Zeilen mit Texten. Bei Excel und LibreOffice ist jedes sichtbare Blatt mit Inhalt eine Tabelle.
2. **Spalten zuordnen:** `ColumnMapping.Suggest` schlägt anhand der Überschriften vor, was die Spalten bedeuten. Für TriaZeit (`.trz`) liegt eine fertige Zuordnung bei ([ADR 0020](../adrs/0020-fremde-zeiten-per-dateiimport.md)). Weitere fertige Zuordnungen für andere Programme sollen später dazukommen können **[E]**, 30.12.2026. Eine Zuordnung besteht nur aus Daten: Eine neue ist ein Eintrag in `ColumnMapping` neben `TriaZeit`, der übrige Code bleibt gleich.
3. **Zeilen verstehen:** `ImportedRunner.Read` liefert Läufer, `ImportedTime.Read` Zeiten, jeweils mit Zeilennummer und Problemen.

## Datei

- **Formate:** `.xlsx`, `.xls`, `.ods` (LibreOffice, **[E]**, 30.12.2026) und Textdateien. Es zählt der Inhalt, nicht die Endung, weil Portale oft die falsche verwenden.
- **Trennzeichen:** Semikolon, Tabulator, Komma oder senkrechter Strich. Es gewinnt, womit die größte gleichmäßige Tabelle entsteht.
- **Buchstaben:** Unicode wird erkannt. Alte Dateien aus Windows sagen nicht, welche Buchstaben sie verwenden. Angenommen werden die westeuropäischen; der Verein muss auf „polnisch und tschechisch“ umstellen können, wenn Namen falsch aussehen **[V]**.
- **Grenzen [V]:** 20 MB, 100.000 Zeilen, 500 Spalten, entpackt 200 MB. Eine Liste mit 10.000 Läufern hat rund 1 MB.
- **Gründe für eine Ablehnung:** leer, beschädigt, mit Passwort geschützt, zu groß, anderes Format (zum Beispiel PDF, ein Textdokument oder eine Webseite mit der Endung `.xls`).

## Spalten

- Bekannt sind übliche deutsche, englische und polnische Überschriften für Vorname, Nachname, ganzer Name, Geschlecht, Jahrgang oder Geburtsdatum, Verein, Strecke, Startnummer und Zeit. Groß- und Kleinschreibung, Punkte und Leerzeichen sind egal.
- Gesucht wird in den ersten 20 Zeilen, denn oft steht der Name der Veranstaltung darüber.
- Passen mehrere Spalten, gewinnt die genauere: das Geburtsdatum vor dem Jahrgang, die „Startnummer“ vor „Nr.“.
- **Mehrere Listen untereinander**, wie Tria sie schreibt: Wiederholte Überschriften und die Titel direkt darüber werden übersprungen. Hat eine weitere Liste andere Spalten, gelten ab dort deren Überschriften. Was der Verein selbst gewählt hat, zum Beispiel „Nettozeit“, gilt auch dort. Fehlt diese Spalte, wird das bei jeder Zeile gemeldet und nicht geraten.
- Ohne bekannte Überschriften gibt es keinen Vorschlag, dann ordnet der Verein selbst zu.

## Läufer

- **Zustimmung zum Merken der Daten (A-34) [E]:** Eine Spalte mit „ja“, „x“ oder „1“ zählt als Zustimmung, „nein“, „0“ und ein leeres Feld nicht. Andere Wörter werden gemeldet und nie als Ja gelesen. Von selbst erkannt wird nur eine Überschrift, die das Merken nennt, zum Beispiel „Daten merken“. Bei „Zustimmung“ oder „Einwilligung“ kann auch die Teilnahmebedingung eines Portals gemeint sein, deshalb wählt der Verein diese Spalte selbst **[V]**.
- **Name:** Steht er in einer Spalte, wird er getrennt, auch bei „Muster, Anna“ und „Anna von der Heide“. Bei mehr als zwei Wörtern ohne Komma ist das geraten, und die Zeile wird zum Ansehen markiert.
- **Geschlecht (A-07):** w, m, d und die ausgeschriebenen Wörter. Das polnische „k“ gilt als weiblich.
- **Jahrgang oder Geburtsdatum:** Zwei Ziffern meinen das letzte passende Jahr, „61“ also 1961 und „15“ 2015 **[E]**, 30.12.2026. Bei „3/10/1961“ gilt der Tag zuerst. Unmögliche und künftige Angaben werden gemeldet.
- **Doppelte:** Kommt dieselbe Person (Name und Jahrgang) oder Startnummer noch einmal vor, nennt die spätere Zeile die erste.
- **Grenzen [V]:** Namen, Vereine und Orte über 200 Zeichen und Startnummern über 999.999 gelten als Fehler, denn eintippen ließen sie sich auch nicht.
- **Brauchbar** ist eine Zeile mit Vor- und Nachname. Alles andere lässt sich nachtragen **[V]**. Eine fehlende Startnummer ist kein Problem, sie wird oft erst später vergeben.

## Zeiten

- Beim Einlesen ist anzugeben, ob die Datei Laufzeiten oder Uhrzeiten enthält.
- **Laufzeiten:** „48:42“, „1:02:04“, „75:30“, mit Komma oder Punkt für Zehntel. Zwei Teile sind immer Minuten und Sekunden.
- **Uhrzeiten** brauchen Sekunden. „10:48“ wird gemeldet statt geraten.
- **Excel und LibreOffice:** Wer „48:42“ eintippt, bekommt in der Datei 48 Stunden und 42 Minuten. Ab 24 Stunden ohne Sekunden liest die Software deshalb Minuten und Sekunden. Dasselbe gilt für Zellen, die Excel nur mit Stunden und Minuten anzeigt, etwa „18:30“ **[E]**, 30.12.2026. Falsch wäre das in zwei Fällen:
  - bei Läufen über 24 Stunden mit einer glatten Minute,
  - wenn jemand „1:45“ einträgt und 1 Stunde 45 Minuten meint. Gelesen wird 1 Minute 45 Sekunden, und das sieht wie eine gültige Zeit aus. Auch in Textdateien ist das so. Die Vorschau könnte vor unmöglich schnellen Zeiten warnen **[V]**.
- Nichts wird gerundet. Das übernimmt die Wertung ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md)).
- Dieselbe Startnummer darf mehrmals vorkommen, zum Beispiel bei Runden. Ob das doppelt ist, entscheidet die Wertung.

## Offen

- **[O]** Überschriften der Anmeldeportale, die Vereine nutzen. Fehlende Wörter lassen sich leicht ergänzen; bis dahin ordnet der Verein die Spalte selbst zu.
- **[O]** Eine echte Datei aus Tria. Der Aufbau stammt aus dem Quellcode von 2018 ([Analyse](../tria-analyse.md), Abschnitt „Aufbau der Exporte“). Eine eigene Zuordnung für Tria ist danach nicht nötig, die Überschriften werden erkannt.
- **[O]** Das „X“ beim Geschlecht: Bei Tria heißt es gemischt (Staffeln), sonst meist divers. Der Baustein liest divers.
- Das Merken der Zuordnung ist für beide Seiten offen (ADR 0020).

## Geprüft

Die Tests verwenden nur erfundene Daten und erzeugen ihre Dateien selbst. Zusätzlich wurden am 30.12.2026 acht Beispieldateien der Bibliothek von Hand gelesen, darunter alte `.xls` und geschützte Dateien, sowie absichtlich aufgeblähte Dateien: Alle endeten nach höchstens rund 1,5 Sekunden. 100.000 Zeilen CSV brauchten 0,2 Sekunden. Von 302 [Testdateien von LibreOffice](https://github.com/LibreOffice/core/tree/master/sc/qa/unit/data/ods) wurden 298 gelesen oder als leer erkannt. Ein unabhängiges Skript zählte darin dieselben Blätter und Zeilen, bis auf eine Datei mit Inhalt jenseits der 500. Spalte. Die übrigen vier sind zweimal mit Passwort geschützt und zweimal ein anderes Format. Eine echte Datei aus Tria oder einem Portal lag nicht vor.
