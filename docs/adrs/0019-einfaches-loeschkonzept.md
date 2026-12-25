# 0019. Einfaches Löschkonzept mit einer Zustimmung und einer Frist

Datum: 2026-12-19 (am selben Tag vereinfacht, vor Beginn der Umsetzung)

## Status

Accepted

## Kontext

Läuferdaten sollen über Jahre nutzbar sein, dürfen aber nicht pauschal unbegrenzt gespeichert werden
(Art. 5 und 17 DSGVO). Die erste Fassung sah eigene Fristen und Einwilligungen je Datenart vor. Das
wäre für Ehrenamtliche zu kompliziert. Was ein Verein auf seiner Webseite veröffentlicht, liegt
außerhalb der Software. Grundlage: [datenschutz.md](../datenschutz.md).

## Entscheidung

- **Eine Zustimmung** bei der Anmeldung: „Daten für künftige Läufe merken“, mit Datum gespeichert und
  jederzeit abwählbar.
- **Ohne Zustimmung** löscht die Software Kontaktdaten automatisch 3 Monate nach dem Lauf und schlägt
  die Person bei späteren Läufen nicht vor.
- **Eine Frist für Namen:** 3 Jahre nach der letzten Teilnahme, einstellbar. Die Software schlägt
  einmal im Jahr vor aufzuräumen, der Verein bestätigt.
- **Löschen** entfernt den Personendatensatz und im Ergebnis Name, Verein und Jahrgang. Platz, Zeit,
  Altersklasse und Startnummer bleiben.
- **Zwei Funktionen je Person:** Daten ausgeben und Daten löschen.
- Importierte Personen gelten als „ohne Zustimmung“, bis sie bei einer Anmeldung zustimmen.
- Im Hintergrund, ohne Bedienung: Kopien auf Handys und ausgeliehenen Laptops werden nach bestätigter
  Übertragung gelöscht. Bekannte Löschungen werden nach dem Einspielen einer Sicherung erneut
  angewendet. Für Zeiten auf Handys gilt das erst nach dem Abschluss der Veranstaltung: Nach dem Einspielen einer
  Sicherung senden die Handys sie noch einmal ([ADR 0041](0041-sicherung-als-gepruefte-kopie.md)). Sie enthalten keine Namen.

Ergänzung vom 2026-12-23 zu den Daten der Zeitnahme, vom Eigentümer entschieden:

- **Bis zum Abschluss der Veranstaltung** löscht die Software keine Zeitnahme-Ereignisse.
- **Beim Abschluss** werden die berechneten Zeiten fest zum Ergebnis gespeichert.
- **Uhrabgleiche** löscht die Software automatisch 3 Monate nach dem Abschluss. Der Verein kann die Frist ändern.
- **Die Zeiten selbst** bleiben. Sie enthalten nur Startnummern, keine Namen.
- **Löscht der Verein eine Veranstaltung**, werden auch ihre Zeitnahme-Ereignisse gelöscht. Der Server merkt sich die gelöschte Veranstaltung, damit ein Handy mit alten Kopien sie nicht wieder hochlädt.

## Konsequenzen

- Verständlich und mit wenigen Klicks bedienbar.
- Ergebnisse bleiben auch nach dem Löschen vollständig und neu berechenbar.
- Über die Startnummer und eine alte gedruckte oder veröffentlichte Liste bleibt eine Person
  bestimmbar. Solche Listen kann die Software nicht ändern.
- Wird eine alte Sicherung auf einem neuen Rechner eingespielt, sind spätere Löschungen dort nicht
  bekannt. Die Software prüft dann die Frist erneut.
- Nach dem Löschen der Uhrabgleiche gelten die gespeicherten Zeiten. Aus den Rohdaten der Handys lassen sie sich dann nicht mehr neu berechnen; Korrekturen von Hand gehen weiter.
- Größe, gemessen am 2026-12-23 mit SQLite und hochgerechnet auf 500 Zeiten und 5 Handys, die 5 Stunden offen sind: Zeiten etwa 0,1 MB, Uhrabgleiche etwa 3,2 MB. Die Uhrabgleiche machen also fast alles aus.
- Die Fristen sind Vorschläge und nicht rechtlich geprüft.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
