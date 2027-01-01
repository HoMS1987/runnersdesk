# Ergebnislisten und Urkunden als PDF

Stand: 01.01.2027. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Technik und Lizenz regeln [ADR 0011](../adrs/0011-pdf-mit-pdfsharp-und-migradoc.md) und [ADR 0047](../adrs/0047-freepdf-statt-pdfsharp.md).

## Auf einen Blick

- Der Server kann aus fertigen Ergebnissen eine Ergebnisliste und Urkunden als PDF erzeugen. Die Seiten dazu beschreibt der [Entwurf zu den Seiten](2026-12-30-seiten-testlauf-design.md).
- Der Eigentümer hat Aussehen von Liste und Urkunde am 30.12.2026 anhand von Beispielen bestätigt **[E]**.
- Jedes Feld auf der Urkunde ist freiwillig, auch Platz, Zeit und Unterschriften **[E]**. So entsteht auch eine reine Teilnahmeurkunde.
- Fehlt für ein Feld ein Wert, entfällt das ganze Feld; auf keiner Urkunde steht ein leerer „Platz“.
- Namen erscheinen voll, gekürzt oder gar nicht. Ohne Namen fehlen auch Jahrgang und Verein, weil beides zusammen jemanden verraten kann **[V]**.
- Umlaute und polnische Zeichen stimmen, die Schriften liegen dem Programm bei.
- Seit dem 01.01.2027 gibt es auch Startlisten, zum Aushängen oder zum Abhaken bei der Ausgabe (Abschnitt „Startliste“).
- Seit dem 01.01.2027 gestaltet der Verein eigene Vorlagen im Programm.

## Ziel

Die Vereine sollen früh echte Beispiele sehen, und die Erzeugung soll fertig sein, bevor Veranstaltungen und Läuferdatei kommen (A-60 bis A-65, A-69, A-97). Der Baustein bekommt fertige Werte und liefert eine PDF. Er kennt weder Datenbank noch Anmeldung.

## Nicht-Ziele

- Keine Seite und keine Adresse im Programm, keine neuen Tabellen. Das war ein eigener Schritt und ist inzwischen gebaut.
- Keine Berechnung: Plätze, Altersklassen und gerundete Zeiten kommen fertig herein ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md)).
- Keine Kassenübersicht (A-32). Sie kann dieselbe Vorlage später nutzen.
- Keine eigene Hausschrift (A-108). Was dafür später gilt, steht unter „Schriften“.

## Ergebnisliste

- **Kopf** auf jeder Seite: Logo, Veranstaltung, Art der Liste, Wettbewerb, Ort und Datum. **Fuß:** Verein, Stand, Seitenzahl.
- **Arten** (A-61): Gesamtwertung gemischt und nach Geschlecht, Altersklassen gemischt und nach Geschlecht. Gruppen haben eine Überschrift, die nie allein am Seitenende steht.
- **Spalten** (A-62): Platz, Startnummer, Name, Jahrgang, Verein, Altersklasse, Platz in der Altersklasse, Zeit. Der Verein wählt aus, Platz, Name und Zeit stehen immer da. Name und Verein teilen sich den freien Platz.
- **Ohne Wertung** stehen am Ende: aufgegeben, nicht angetreten, disqualifiziert (A-57).
- **Namen** (A-63, A-69): voll („Anna Muster“), gekürzt („Anna M.“) **[V]** oder nur Startnummer. Einzelne Personen lassen sich ausblenden, etwa Kinder und Jugendliche. Bei ihnen bleiben Platz und Zeit stehen.
- **Farbe** (A-67): Die Vereinsfarbe färbt Überschriften und Tabellenkopf. Ist sie zu hell für Text auf Weiß, nimmt das Programm Dunkelgrau. Die Schrift auf der Vereinsfarbe ist weiß oder dunkel, je nachdem, was besser lesbar ist.

## Übungslauf

Listen und Urkunden aus dem Übungslauf tragen auf jeder Seite schräg und blass das Wort „Übung“ **[E]**, 01.01.2027. So hängt niemand eine erfundene Liste aus. Mehr dazu in [oberflaeche.md](../oberflaeche.md), Abschnitt „Übungsmodus“.

## Startliste

Dazugekommen am 01.01.2027 (A-16). Kopf, Fuß, Farbe und Schrift sind dieselben wie bei der Ergebnisliste. Alles hier ist **[V]**, wo nichts anderes steht.

- **Zwei Zwecke:** Die Liste zum Aushängen kann Nachnamen kürzen und Kinder und Jugendliche ausblenden. Die Liste für die Ausgabe der Startnummern hat hinter jedem Namen ein Kästchen zum Abhaken und zeigt immer alle Namen voll **[E]**, denn die Helfer müssen jeden finden.
- **Wettbewerbe:** einer oder alle. Jeder beginnt auf einer neuen Seite, damit sich die Blätter auf mehrere Tische oder Aushänge verteilen lassen. Im Kopf steht die geplante Startzeit.
- **Reihenfolge:** nach Nachname („Muster, Anna“) oder nach Startnummer („Anna Muster“). Gekürzte Namen sortiert das Programm nach dem Anfangsbuchstaben und dann nach dem Vornamen, weil niemand den ganzen Nachnamen sieht.
- **Spalten:** Startnummer, Name, Jahrgang, Verein oder Ort, Altersklasse. Hat in einem Wettbewerb niemand eine Altersklasse, entfällt die Spalte.
- **Ausgeblendete Personen** stehen im Aushang am Ende, nur mit Startnummer und Altersklasse. An ihrem Platz in der alphabetischen Reihenfolge ließe sich der Name sonst eingrenzen.
- **Fehlende Startnummern:** Das Programm sagt vor dem Erstellen, wie viele noch fehlen.

## Urkunde

- **Hintergrund** (A-64): eine PDF oder ein JPEG, freiwillig. Bei einer PDF gilt die erste Seite und deren Größe, sonst die Größe aus der Vorlage. Andere Bilder wandelt der Browser vorher um. Vor dem Speichern stellt der Server die Seite aufrecht und schneidet sie zu, denn FreePDF beachtet weder Drehung noch Zuschnitt. Ist die Datei beschädigt oder mit einem Passwort geschützt, meldet der Baustein das mit einem Grund.
- **Größe:** Die Größe ist frei wählbar **[E]**, 30.12.2026. Die Vorlage nennt Breite und Höhe in Millimetern, voreingestellt ist A4 hoch **[V]**. So sind A5, Querformat oder eigene Maße ohne Umbau möglich. Ändert sich die Größe, wandern die Felder mit und behalten ihren Platz auf der Seite. Die fertigen Vorschläge sind für A4 hoch gedacht und werden so auf andere Größen umgerechnet.
- **Felder:** ein Text an einer Stelle, mit Größe, Schrift, Farbe und Ausrichtung. Im Text stehen Platzhalter, zum Beispiel `{place} Platz`. Ist der Text zu breit, wird er kleiner, bis er passt.
- **Alles ist freiwillig [E]**, 30.12.2026. Eine Vorlage besteht nur aus den Feldern, die der Verein möchte. Eine Unterschrift ist ein Feld mit einer Linie darüber.
- **Fehlt ein Wert,** etwa der Platz bei einem Lauf ohne Wertung (A-18) oder der Verein, entfällt das ganze Feld samt festem Text.
- **Vorschläge:** Es gibt zwei fertige Vorlagen, eine mit Platz und Zeit und eine Teilnahmeurkunde (A-124), jeweils mit oder ohne Unterschriften. Unter dem Platz steht, worin er gilt: „Gesamtwertung“, „Frauen“ oder „Altersklasse W40“ **[V]**.
- **Logo** (A-67): steht bei den Vorschlägen oben in der Mitte und lässt sich weglassen **[V]**.
- **Viele auf einmal** (A-65): eine PDF mit einer Seite je Person.

## Schriften

Noto Sans für Text und Tabellen, Noto Serif für die Überschriften der Urkunde, beide unter der SIL Open Font License 1.1 **[V]**. Sie liegen dem Programm bei, denn ein Server hat oft keine Schriften. FreePDF braucht TrueType-Dateien; Archivo aus der Oberfläche liegt nur als Webschrift vor. Die Auswahl für Überschriften (A-67) kommt später.

### Später: eigene Schrift des Vereins (A-108)

Jetzt wird dafür nichts gebaut. Der Baustein holt alle Schriften an einer Stelle, und eine Vorlage kann später zusätzlich auf eine hochgeladene Schrift verweisen.

- **Lizenz:** Der Verein ist für die Lizenz seiner Schrift verantwortlich **[E]**, 30.12.2026. Beim Hochladen bestätigt er, dass er sie einbetten darf. Der Hinweis dort nennt auch, dass die Schrift in jeder Sicherung steckt **[V]**. Ob auf einem gemeinsamen Server auch der Betreiber Pflichten hat, ist nicht geklärt **[O]**.
- **Ablage:** Schrift, Vorlage, Hintergrund und Logo liegen in der Datenbank **[V]**. So sind sie in jeder Sicherung enthalten ([ADR 0041](../adrs/0041-sicherung-als-gepruefte-kopie.md)), und Urkunden entstehen nach dem Wiederherstellen wie vorher. Bei PostgreSQL sichert der Betreiber.
- **Prüfung beim Hochladen [V]:** Die Datei ist eine lesbare Schrift (TTF oder OTF, keine Webschrift), ihre Kennzeichnung verbietet das Einbetten nicht, Umlaute und polnische Zeichen sind enthalten, und es gibt einen fetten Schnitt oder eine zweite Datei dafür.
- **Mehrere Vereine auf einem Server:** Jeder Verein bekommt nur seine eigenen Schriften. FreePDF merkt sich Schriften für das ganze Programm unter ihrem Namen, deshalb muss der Name intern den Verein enthalten.

## Tests

- Der Text wird aus der fertigen PDF zurückgelesen, mit Umlauten und polnischen Zeichen.
- Je Regel ein Test: fehlende Werte, ausgeblendete Personen, Farben mit wenig Kontrast, lange Namen, beschädigte und geschützte Dateien.
- Mehrere PDFs gleichzeitig: In der Dokumentation von PDFsharp und FreePDF haben wir dazu nichts gefunden. Der Server erzeugt sie deshalb nacheinander. Ein Versuch am 30.12.2026 mit 2.640 PDFs aus 16 bis 20 gleichzeitigen Anfragen ergab keine Abweichung und gut das doppelte Tempo. Deshalb gibt es einen experimentellen Schalter, ab Werk aus **[E]**, 30.12.2026: `parallel_pdf` im Abschnitt `[experimental]` der `runnersdesk.toml`. In der Oberfläche steht er nicht **[V]**.

## Offene Punkte

- Barrierefreie PDFs (Überschriften und Tabellen für Bildschirmleser) sind nicht geprüft **[O]**.
- Wie Vereine heute ihre Urkunden gestalten, fragen wir mit den Beispielen ab **[O]**.
