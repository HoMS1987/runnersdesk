# 0019. Löschfristen und Einwilligungen je Zweck

Datum: 2026-12-19

## Status

Accepted

## Kontext

Läuferdaten sollen über Jahre nutzbar sein, dürfen aber nicht pauschal unbegrenzt gespeichert werden
(Art. 5 und 17 DSGVO). Verschlüsselung ([ADR 0009](0009-verschluesselung-der-personendaten.md))
ersetzt das Löschen nicht. Grundlage ist die Recherche in [datenschutz.md](../datenschutz.md).

## Entscheidung

- Jede Datenart hat eine einstellbare Löschfrist. Die Software erinnert und löscht gesammelt.
- Einwilligungen werden je Zweck getrennt gespeichert (künftige Läufe, Bestenliste,
  Veröffentlichung bei unter 16-Jährigen), mit Datum und Widerruf.
- Löschen heißt: Personendatensatz entfernen und im Ergebnis Name, Verein, Jahrgang und Startnummer
  leeren. Platz, Zeit und Altersklasse bleiben.
- Zeitnahme-Rohdaten werden nach der Einspruchsfrist als Ganzes gelöscht. Das Protokoll bleibt bis
  dahin append-only ([ADR 0006](0006-zeitnahme-als-eigene-web-app.md)).
- Löschungen werden mit der ID der Person vermerkt und nach dem Einspielen einer Sicherung erneut
  angewendet.
- Veröffentlichte Listen zeigen standardmäßig Altersklasse statt Jahrgang und keine Namen unter 16
  Jahren ohne Einwilligung.

## Konsequenzen

- Der Verein kann Auskunft, Löschung und Widerspruch ohne technisches Wissen bearbeiten.
- Nach dem Löschen der Rohdaten lassen sich Ergebnisse nicht mehr neu berechnen.
- Wird eine alte Sicherung auf einem neuen Rechner eingespielt, sind spätere Löschungen dort nicht
  bekannt. Die Software prüft dann die Fristen erneut und weist darauf hin.
- Daten, die schon an Cup, Laptop oder Webseite gegangen sind, müssen gesondert entfernt werden.
- Die vorgeschlagenen Fristen sind vor dem ersten Einsatz rechtlich zu prüfen.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
