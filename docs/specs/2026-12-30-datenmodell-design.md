# Datenmodell für Läufer und Veranstaltungen

Stand: 01.01.2027, umgesetzt. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Der Eigentümer hat den Entwurf am 30.12.2026 angenommen. Die Entscheidungen dahinter stehen in [ADR 0050](../adrs/0050-meldung-mit-kopie-name-nur-beim-laeufer.md).

## Auf einen Blick

- Fünf neue Bereiche in der Datenbank: Verein/Team, Läufer, Veranstaltung, Wettbewerb und Meldung. Dazu kommen Vermerke über gelöschte Läufer und über eingelesene Dateien. Die Seiten dazu entstehen seit dem 30.12.2026 ([Entwurf zu den Seiten](2026-12-30-seiten-testlauf-design.md)).
- Namen und Kontaktdaten stehen nur einmal, beim Läufer, und sind verschlüsselt. Einzige Ausnahme ist der Wohnort.
- Jahrgang, Geschlecht, Team, Wohnort und Altersklasse merkt sich zusätzlich jede Meldung. Ein späterer Vereinswechsel oder Umzug ändert so keine alten Ergebnisse.
- Eine Startnummer gibt es je Veranstaltung nur einmal; darauf achtet die Datenbank selbst.
- Eine Datei mit Meldungen und eine mit Zeiten werden im Code bis zur fertigen Ergebnisliste und den Urkunden verarbeitet (Schritt 2).
- Nicht dabei sind Startgeld, Nachrückerliste, Stundenlauf und die Verbindung zu den Handys. Dort zählen die Antworten der Vereine.
- Einige Einzelheiten sind beim Bauen dazugekommen und als Vorschlag markiert (Abschnitt „Beim Bauen festgelegt“).

## Die Bereiche

```mermaid
erDiagram
    TEAM ||--|{ TEAM_SPELLING : "Schreibweisen"
    TEAM |o--o{ RUNNER : "startet für"
    RUNNER |o--o{ ENTRY : "ist gemeldet"
    RACE_EVENT ||--|{ RACE : "besteht aus"
    RACE ||--o{ ENTRY : "hat"
    TEAM |o--o{ ENTRY : "am Lauftag"
```

Jede Tabelle gehört einem Verein (`IClubOwned`, [ADR 0010](../adrs/0010-verein-als-mandant.md)). In der Tabelle heißt „geheim“: mit dem Vereinsschlüssel verschlüsselt ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).

| Bereich | Im Code | Angaben |
|---|---|---|
| Der Verein selbst | `Club`, `ClubLogo` | Name, Hauptfarbe, Spalten, die er in Ergebnislisten weglässt, und sein Logo als PNG. Das Logo hat eine eigene Tabelle, weil der Verein bei fast jeder Anfrage gelesen wird |
| Vorlage einer Urkunde | `CertificateDesign`, `CertificateBackground` | Name, Felder und Größe als JSON. Der Hintergrund hat eine eigene Tabelle, weil die Liste der Vorlagen ihn nicht braucht |
| Vorlage je Wettbewerb | `CertificateChoice` | Mit welcher Vorlage die letzten Urkunden entstanden. Eine eigene Tabelle, denn für einen weiteren Fremdschlüssel müsste SQLite die Tabelle der Wettbewerbe neu aufbauen |
| Verein oder Laufgruppe | `Team`, `TeamSpelling` | Name, dazu alle bekannten Schreibweisen, auch die übliche (A-09). Jede gibt es im Verein nur einmal, darauf achtet die Datenbank |
| Verschiedene Vereine | `DifferentTeams` | zwei Teams mit ähnlichem Namen, die nach Auskunft des Vereins nicht dasselbe sind. Sie werden nicht mehr zum Zusammenführen vorgeschlagen |
| Läufer | `Runner` | **geheim:** Vorname, Nachname, Geburtsdatum, Wohnort, Anschrift, E-Mail, Telefon, Nationalität. **Lesbar:** Jahrgang, Geschlecht, Team, „ohne Namen führen“ (A-69), Datum der Zustimmung (A-34) |
| Veranstaltung | `RaceEvent` | Name, Tag, Ort, Kopie des Altersklassen-Standards, Zustand (geplant, läuft, abgeschlossen), Zeitpunkt des Abschlusses |
| Wettbewerb | `Race` | Name, Reihenfolge, Strecke, Straße oder Bahn, Rundung, geplanter Start, Zielschluss, ohne Wertung (A-18), eigene Altersklassen, z. B. fürs Walking (A-25) |
| Meldung | `RaceEntry` | **geheim:** Wohnort am Lauftag, Grund für den Status, z. B. bei einer Disqualifikation. **Lesbar:** Läufer, Wettbewerb, Startnummer, Status (A-57), ohne Wertung, Kopie von Jahrgang, Geschlecht, Team und Altersklasse, genaue Zeit, Entscheidung des Vereins bei gleicher Zeit (A-111) |
| Eingelesene Datei | `RegistrationImport` | **geheim:** Dateiname. **Lesbar:** Veranstaltung und Zeitpunkt. Jede Meldung merkt sich, aus welcher Datei sie und ihre Startnummer kamen, damit sich das Einlesen rückgängig machen lässt. Eine Vergabe von Startnummern steht hier ebenso, mit leerem Dateinamen |
| Eingelesene Zeiten | `TimeFile`, `TimeChange` | **geheim:** Dateiname. **Lesbar:** Veranstaltung, Zeitpunkt und je geänderter Meldung die Zeit davor und danach, damit sich das Einlesen rückgängig machen lässt. |
| Gelöschte Läufer | `DeletedRunner` | nur die frühere Kennung und der Zeitpunkt, damit eine alte Sicherung die Person nicht zurückbringt (ADR 0019) |

## Regeln

- **Vereine bleiben getrennt:** Jede Verknüpfung enthält den Verein. Die Datenbank selbst lehnt es ab, wenn ein Läufer zum Team eines anderen Vereins gehören soll.
- **Pflicht** sind beim Läufer nur Vor- und Nachname. Fehlt Jahrgang oder Geschlecht, wird die Meldung gespeichert, bekommt aber keine Altersklasse. Eine unvollständige Voranmeldung geht so nicht verloren **[V]**.
- **Startnummer:** eindeutig je Veranstaltung über alle Wettbewerbe, leer ist erlaubt. Wer zwei Strecken läuft, hat zwei Meldungen und zwei Nummern **[V]**. In einem Wettbewerb gibt es jede Person nur einmal; auch darauf achtet die Datenbank.
- **Altersklasse:** Sie wird beim Speichern berechnet und neu berechnet, wenn sich Jahrgang, Geschlecht, Tag oder Standard ändert. Nach dem Abschluss bleibt sie fest.
- **Plätze** werden nicht gespeichert, sondern aus Zeit und Status berechnet. So können sie nie von den Zeiten abweichen.
- **Zeit:** ganze Millisekunden, ungerundet ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md)).
- **Läufer löschen** ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)): Der Läufer verschwindet. In seinen Meldungen werden Jahrgang, Team, Wohnort und der Grund für den Status geleert; Startnummer, Zeit und Altersklasse bleiben (A-87).
- **Team löschen** geht nur, wenn niemand mehr dazugehört. Doppelte werden zusammengeführt, die alte Schreibweise führt weiter zum richtigen Team.
- **Veranstaltung löschen** löscht ihre Wettbewerbe und Meldungen, aber keine Läufer.
- **Suche nach Namen:** Die Namen werden dafür im Speicher entschlüsselt, denn die Datenbank kann verschlüsselte Namen nicht durchsuchen (ADR 0009). Auf dem Entwicklungsrechner dauert das bei 5.000 erfundenen Läufern rund 0,1 Sekunden, bei 20.000 rund 0,4 und bei 50.000 rund 1 Sekunde. Die Ergebnisse eines Wettbewerbs mit 5.000 Personen sind in rund 0,2 Sekunden berechnet, egal wie viele Läufer gespeichert sind (gemessen am 30.12.2026 mit SQLite und PostgreSQL).
- **Neuer Name, z. B. nach einer Heirat:** Auch neu erstellte Listen früherer Läufe zeigen ihn, denn der Name steht nur beim Läufer **[E]**, 30.12.2026.
- **Umzug:** Listen früherer Läufe zeigen weiter den Wohnort vom Lauftag **[E]**, 30.12.2026. Bis zum Abschluss der Veranstaltung wirken Änderungen noch, danach bleibt er fest, genau wie beim Verein.

## Schritt 2: vom Einlesen bis zur Urkunde

1. Eine gelesene Datei ([Entwurf zum Einlesen](2026-12-30-dateien-einlesen-design.md)) wird zu Meldungen einer Veranstaltung. Das Einlesen lernt dazu den Wohnort kennen.
2. Bekannte Läufer erkennt die Software an gleichem Namen und Jahrgang, aber nur, wenn sie zugestimmt haben. Alle anderen werden neu angelegt und gelten als „ohne Zustimmung“ **[V]**.
3. Zeiten aus einer Datei werden über die Startnummer zugeordnet. Unbekannte und doppelte Nummern kommen als Problem zurück, nichts wird geraten.
4. Daraus entstehen Plätze gesamt, nach Geschlecht und nach Altersklasse, und daraus die vorhandenen PDFs. Bei Läufern ohne Verein zeigt die Liste den Wohnort, wie es die DLO für Volksläufe vorsieht ([feste-anforderungen.md](../feste-anforderungen.md)). Das lässt sich je Liste abschalten **[E]**, 30.12.2026. Zeigt die Liste Wohnorte, heißt die Spalte „Verein/Ort“.

### Beim Bauen festgelegt **[V]**

- **Gleiche Datei noch einmal:** Wer schon im Wettbewerb steht, wird gemeldet und bleibt, wie er ist. Nur eine leere Startnummer wird aus der Datei ergänzt **[E]**. Neue kommen dazu. Dafür erkennt die Software Personen derselben Veranstaltung auch ohne Zustimmung, denn ohne deren Daten gäbe es die Veranstaltung nicht.
- **Bekannte Läufer:** Verein und Wohnort aus der Datei gelten als neuer. Geschlecht und Geburtsdatum werden nur ergänzt, denn eine Abweichung ist dort eher ein Tippfehler. Gibt es zwei Bekannte mit gleichem Namen und Jahrgang, wird keiner von beiden genommen und eine Meldung „vielleicht doppelt“ ausgegeben. Ergebnisse früherer Veranstaltungen bleiben dabei unverändert, auch wenn niemand sie abgeschlossen hat.
- **Anderes Geburtsdatum:** Gleicher Name und Jahrgang, aber verschiedene Geburtsdaten sind verschiedene Personen. Fehlt ein Jahrgang oder unterscheidet sich nur das Geburtsdatum, kommt eine Meldung „vielleicht doppelt“.
- **Doppelte Startnummer in den Meldungen:** Die Meldung wird ohne Nummer gespeichert, damit niemand verloren geht.
- **Unbekannter Wettbewerb:** Die Zeile wird nicht übernommen, solange der Verein sie keinem Wettbewerb zuordnet, denn ein geratener Wettbewerb ergäbe falsche Plätze.
- **Alles oder nichts:** Eine Datei wird in einem Zug gespeichert. 1.000 Zeilen brauchten im Test auf dem Entwicklungsrechner knapp eine Sekunde.
- **Mehrere verschiedene Zeiten zu einer Nummer:** Keine davon wird übernommen, bis jemand die richtige wählt. Eine schon gespeicherte Zeit ersetzt nur, wer das ausdrücklich verlangt, z. B. nach einer falschen Startzeit.
- **Uhrzeiten statt Laufzeiten (TriaZeit):** Dafür braucht es den tatsächlichen Start je Wettbewerb. Der geplante Start wird nie verwendet.
- **Niemand verschwindet:** Wer keine Altersklasse oder kein Geschlecht hat, steht in der Liste danach unter „Ohne Platz“. Wer weder Zeit noch Grund hat, fehlt auf der Liste und wird dem Verein getrennt genannt.
- **Urkunden** bekommen alle mit gültigem Ergebnis, in einem Wettbewerb ohne Wertung alle, die da waren. Auf der eigenen Urkunde steht der Name auch, wenn er in Listen fehlt.

## Nicht dabei

| Was | Warum |
|---|---|
| Seiten im Programm | entstehen nach und nach, Stand im [Entwurf der Seiten](2026-12-30-seiten-testlauf-design.md) |
| Startgeld, Kasse, Limit, Nachrückerliste | hängen von den Antworten der Vereine ab |
| Stundenlauf | Frage 22 an die Vereine ist offen. Die Meldung bekommt später Runden und Reststrecke dazu |
| Zeiten der Handys | Ein Tipp kennt heute weder Startnummer noch Wettbewerb. Das gehört zum Ablauf am Ziel |
| Änderungsprotokoll (A-116) | kommt mit der ersten Seite, auf der jemand etwas ändert |
| Automatisches Löschen nach Frist | braucht echte Fristen und eine Anzeige. Die nötigen Daten sind gespeichert |

## Prüfen

- Speichern, Ändern, Löschen und alles, was die Datenbank selbst sichert, prüfen die Tests mit SQLite und PostgreSQL. Reine Rechen- und Zuordnungsregeln laufen nur mit SQLite.
- Ein zweiter Verein mit eigenen Daten bleibt bei Lesen, Ändern und Löschen unberührt.
- Ein Test sucht nach dem Speichern in der Datenbankdatei nach den erfundenen Namen, Orten und Adressen und darf nichts finden. Zur Kontrolle muss er den lesbaren Teamnamen finden.
- Eine erfundene Datei läuft einmal durch alle Schritte bis zum PDF.

## Review

Am 30.12.2026 hat ein unabhängiger Prüfer (eine KI ohne Vorwissen aus dem Bau) Entwurf und Code gegen die Anforderungen gelesen. Keine Anforderung, auch nicht aus Stufe 2, wird vom Modell verhindert; Cup, Staffeln, Stundenlauf, Gebühren und mehrtägige Veranstaltungen brauchen nur zusätzliche Spalten oder Tabellen. Was er fand, ist eingearbeitet oder steht in den nächsten beiden Abschnitten.

## Vorbereitet für die ersten Seiten

- **Zwei Computer ändern denselben Läufer:** Jeder Läufer hat eine Versionsnummer. Wer eine veraltete Fassung speichert, bekommt eine Meldung, und nichts wird überschrieben.
- **Zwei Computer lesen gleichzeitig ein:** Das Einlesen läuft nacheinander. Das zweite Mal sieht, wer schon da ist, und meldet doppelte Zeilen.
- **Sicherung einspielen:** Wer nach der Sicherung gelöscht wurde, wird darin noch einmal gelöscht. Die Vermerke wandern mit, damit das auch bei einer noch älteren Sicherung gilt. Lässt sich die bisherige Datenbank nicht lesen, fehlt dieses Wissen; das steht dann im Protokoll. Auch eine versehentliche Löschung lässt sich so nicht über eine Sicherung zurückholen.
- **Reste in der Datei:** SQLite überschreibt gelöschte und geänderte Werte (`secure_delete`). Bei PostgreSQL ist dafür der Betreiber zuständig.
- **Startnummern (A-37):** Eine Meldung bekommt eine andere Nummer, oder zwei Meldungen tauschen ihre Nummern. Die Zeit bleibt bei der Meldung. Nach dem Abschluss geht beides nicht mehr.

## Für später

- **Ältere Veranstaltungen nachträglich einlesen (A-68):** Verein und Wohnort aus einer alten Datei würden heute die neueren überschreiben. Vor dem Einlesen alter Ergebnisse muss das nach Datum gehen.
- **Zeiten ersetzen:** Ein vom Verein festgelegter gemeinsamer Platz bleibt dabei bestehen. Die Seite soll darauf hinweisen, wenn die Zeiten danach nicht mehr gleich sind.
