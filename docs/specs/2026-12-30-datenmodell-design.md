# Datenmodell für Läufer und Veranstaltungen

Stand: 30.12.2026, Entwurf. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Den Auftrag gab der Eigentümer am 30.12.2026, gebaut wird nach seinem Blick auf diesen Entwurf.

## Auf einen Blick

- Fünf neue Bereiche in der Datenbank: Verein/Team, Läufer, Veranstaltung, Wettbewerb und Meldung. Seiten im Programm gibt es dafür noch nicht **[E]**.
- Namen und Kontaktdaten stehen nur einmal, beim Läufer, und sind verschlüsselt. Löschen und Korrigieren geht damit an einer Stelle.
- Jahrgang, Geschlecht, Team und Altersklasse merkt sich zusätzlich jede Meldung. Ein späterer Vereinswechsel ändert so keine alten Ergebnisse.
- Eine Startnummer gibt es je Veranstaltung nur einmal; darauf achtet die Datenbank selbst.
- Danach führt ein zweiter Schritt vom Einlesen einer Datei bis zur fertigen Ergebnisliste und den Urkunden.
- Nicht dabei sind Startgeld, Nachrückerliste, Stundenlauf und die Verbindung zu den Handys. Dort zählen die Antworten der Vereine.
- Zwei Fragen an den Eigentümer stehen am Ende.

## Die Bereiche

```mermaid
erDiagram
    TEAM ||--o{ TEAM_ALIAS : "andere Schreibweisen"
    TEAM |o--o{ RUNNER : "startet für"
    RUNNER |o--o{ ENTRY : "ist gemeldet"
    RACE_EVENT ||--|{ RACE : "besteht aus"
    RACE ||--o{ ENTRY : "hat"
    TEAM |o--o{ ENTRY : "am Lauftag"
```

Jede Tabelle gehört einem Verein (`IClubOwned`, [ADR 0010](../adrs/0010-verein-als-mandant.md)). In der Tabelle heißt „geheim“: mit dem Vereinsschlüssel verschlüsselt ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).

| Bereich | Im Code | Angaben |
|---|---|---|
| Verein oder Laufgruppe | `Team`, `TeamAlias` | Name, dazu beliebig viele andere Schreibweisen (A-09) |
| Läufer | `Runner` | **geheim:** Vorname, Nachname, Geburtsdatum, Wohnort, Anschrift, E-Mail, Telefon. **Lesbar:** Jahrgang, Geschlecht, Nationalität, Team, „ohne Namen führen“ (A-69), Datum der Zustimmung (A-34) |
| Veranstaltung | `RaceEvent` | Name, Tag, Ort, Kopie des Altersklassen-Standards, Zustand (geplant, läuft, abgeschlossen) |
| Wettbewerb | `Race` | Name, Reihenfolge, Strecke, Straße oder Bahn, Rundung, geplanter Start, Zielschluss, ohne Wertung (A-18), eigene Altersklassen, z. B. fürs Walking (A-25) |
| Meldung | `Entry` | Läufer, Wettbewerb, Startnummer, Status (A-57) mit Grund, ohne Wertung, Kopie von Jahrgang, Geschlecht, Team und Altersklasse, genaue Zeit, Entscheidung des Vereins bei gleicher Zeit (A-111) |

## Regeln

- **Pflicht** sind beim Läufer nur Vor- und Nachname. Fehlt Jahrgang oder Geschlecht, wird die Meldung gespeichert, bekommt aber keine Altersklasse. Eine unvollständige Voranmeldung geht so nicht verloren **[V]**.
- **Startnummer:** eindeutig je Veranstaltung über alle Wettbewerbe, leer ist erlaubt. Wer zwei Strecken läuft, hat zwei Meldungen und zwei Nummern **[V]**.
- **Altersklasse:** Sie wird beim Speichern berechnet und neu berechnet, wenn sich Jahrgang, Geschlecht, Tag oder Standard ändert. Nach dem Abschluss bleibt sie fest.
- **Plätze** werden nicht gespeichert, sondern aus Zeit und Status berechnet. So können sie nie von den Zeiten abweichen.
- **Zeit:** ganze Millisekunden, ungerundet ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md)).
- **Läufer löschen** ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)): Der Läufer verschwindet. In seinen Meldungen werden Jahrgang und Team geleert; Startnummer, Zeit und Altersklasse bleiben (A-87).
- **Team löschen** geht nur, wenn niemand mehr dazugehört. Doppelte werden zusammengeführt, die alte Schreibweise bleibt als Alias.
- **Veranstaltung löschen** löscht ihre Wettbewerbe und Meldungen, aber keine Läufer.
- **Suche nach Namen:** Die Namen werden dafür im Speicher entschlüsselt, denn die Datenbank kann verschlüsselte Namen nicht durchsuchen (ADR 0009). Ein Test misst das mit 5.000 erfundenen Läufern.

## Schritt 2: vom Einlesen bis zur Urkunde

1. Eine gelesene Datei ([Entwurf zum Einlesen](2026-12-30-dateien-einlesen-design.md)) wird zu Meldungen einer Veranstaltung. Das Einlesen lernt dazu den Wohnort kennen.
2. Bekannte Läufer erkennt die Software an gleichem Namen und Jahrgang, aber nur, wenn sie zugestimmt haben. Alle anderen werden neu angelegt und gelten als „ohne Zustimmung“ **[V]**.
3. Zeiten aus einer Datei werden über die Startnummer zugeordnet. Unbekannte und doppelte Nummern kommen als Problem zurück, nichts wird geraten.
4. Daraus entstehen Plätze gesamt, nach Geschlecht und nach Altersklasse, und daraus die vorhandenen PDFs. Bei Läufern ohne Verein zeigt die Liste den Wohnort, wie es die DLO für Volksläufe vorsieht ([feste-anforderungen.md](../feste-anforderungen.md)).

## Nicht dabei

| Was | Warum |
|---|---|
| Seiten im Programm | brauchen eine eigene Freigabe |
| Startgeld, Kasse, Limit, Nachrückerliste | hängen von den Antworten der Vereine ab |
| Stundenlauf | Frage 22 an die Vereine ist offen. Die Meldung bekommt später Runden und Reststrecke dazu |
| Zeiten der Handys | Ein Tipp kennt heute weder Startnummer noch Wettbewerb. Das gehört zum Ablauf am Ziel |
| Änderungsprotokoll (A-116) | kommt mit der ersten Seite, auf der jemand etwas ändert |
| Automatisches Löschen nach Frist | braucht echte Fristen und eine Anzeige. Die nötigen Daten sind gespeichert |

## Prüfen

- Jeder Test läuft mit SQLite und PostgreSQL.
- Ein zweiter Verein mit eigenen Daten bleibt bei Lesen, Ändern und Löschen unberührt.
- Ein Test sucht nach dem Speichern in der Datenbankdatei nach den erfundenen Namen, Orten und Adressen und darf nichts finden. Zur Kontrolle muss er den lesbaren Teamnamen finden.
- Eine erfundene Datei läuft einmal durch alle Schritte bis zum PDF.

## Fragen an den Eigentümer **[O]**

1. **Neuer Name, z. B. nach einer Heirat:** Vorschlag ist, dass auch neu erstellte Listen früherer Läufe den neuen Namen zeigen. Sonst müsste der Name in jeder Meldung stehen, und Löschen und Korrigieren wären fehleranfälliger. Schon gedruckte Listen bleiben natürlich, wie sie sind.
2. **Wohnort in der Ergebnisliste:** Vorschlag ist, ihn nur bei Läufern ohne Verein zu zeigen, abschaltbar je Liste.
