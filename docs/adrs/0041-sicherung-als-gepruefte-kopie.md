# 0041. Sicherung als geprüfte Kopie der SQLite-Datenbank

Datum: 2026-12-24

## Status

Accepted

## Kontext

Eine Sicherung soll sich mit einem Klick erstellen und wiederherstellen lassen (A-94) und zusätzlich von selbst entstehen (A-118). Zeiten dürfen dabei nicht verloren gehen. Ein Handy sendet eine bestätigte Zeit aber nie wieder: Nach dem Einspielen einer älteren Sicherung fehlen am Laptop Zeiten, die nur noch die Handys haben.

## Entscheidung

Vom Eigentümer am 24.12.2026 entschieden sind Zeitpunkt, Aufbewahrung, USB-Stick, Format und PostgreSQL. Die Einzelheiten stehen im [Design](../specs/2026-12-24-sicherung-design.md).

- Eine Sicherung ist eine vollständige Kopie der SQLite-Datenbank (`VACUUM INTO`), geprüft und mit gzip gepackt, im Ordner `backups` neben der Datenbank.
- Sie entsteht beim Start, stündlich und vor jedem Update. Beim Start und stündlich nur, wenn sich der Inhalt geändert hat.
- Von heute bleiben alle, von früheren Tagen je die letzte. `backup.keep_days` (30) und `backup.max_size_mb` (500) begrenzen das, gelten ohne Neustart und lassen sich in der Oberfläche ändern, solange sie nicht über Umgebungsvariablen gesetzt sind. Die neueste bleibt immer, gegen die Größe die neuesten drei.
- Nachtrag vom 31.12.2026, Vorschlag: Nach einer langen Pause löscht das Programm nichts wegen des Alters, bis es Sicherungen von zwei verschiedenen Tagen gibt. Ein Laptop, der mit einem falschen Datum weit in der Zukunft startet, sieht genauso aus wie einer, der ein Jahr im Schrank lag. Ohne diese Regel wären dann nach einem einzigen Start alle älteren Sicherungen weg.
- Beim Wiederherstellen wird die neue Datenbank vollständig vorbereitet, dann warten Anfragen, der aktuelle Stand wird gesichert und die Datei in einem Schritt getauscht. Der Server startet nicht neu.
- Der Server hat eine feste Kennung und eine zweite, die nach jedem Wiederherstellen neu ist. Beide stehen in der Antwort auf jede Übertragung. Ein Handy, das den Server kennt und eine neue zweite Kennung sieht, sendet alle bestätigten Ereignisse noch einmal.
- PostgreSQL sichert der Betreiber. Das ersetzt den CronJob aus [ADR 0014](0014-server-betrieb-docker-helm.md).

## Konsequenzen

- Künftige Tabellen sind ohne weiteres Zutun gesichert.
- Seit dem 02.01.2027 liest ein leerer Server mit PostgreSQL eine solche Sicherung ein und gibt auch selbst eine aus ([ADR 0053](0053-umzug-mit-der-sicherung.md)). Ein eigenes Archiv, wie hier zuerst vorgesehen, ist dafür nicht nötig.
- Alles, was die Datenbank im laufenden Betrieb benutzt, muss durch `DatabaseGate`. Für Anfragen unter `/api` geschieht das von selbst; ein neuer Hintergrunddienst muss es selbst tun.
- Spielt der Betreiber eine PostgreSQL-Sicherung ein, muss er die zweite Kennung mit einem SQL-Befehl ändern (README). Sonst senden die Handys nichts noch einmal.
- Seit dem 25.12.2026 braucht man zum Herunterladen und Einspielen die Vereinsverwaltung ([ADR 0043](0043-anmeldung-mit-cookies-und-rechten.md)). Ausgenommen ist das Einspielen in ein leeres Programm und, direkt am Laptop, bei beschädigter Datenbank. Bis dahin konnte das jeder im Netzwerk.
- Wer gelöscht wurde, steht bis zu 30 Tage in älteren Sicherungen, nach einer langen Pause bis zum zweiten Tag mit einer neuen Sicherung, und unbegrenzt in Kopien auf Sticks ([ADR 0019](0019-einfaches-loeschkonzept.md)).
- [ADR 0019](0019-einfaches-loeschkonzept.md) sieht vor, Kopien auf Handys nach der Übertragung zu löschen. Zeitnahme-Ereignisse müssen dort bis zum Abschluss der Veranstaltung bleiben, sonst können die Handys sie nicht noch einmal senden.

Siehe auch: [ADR 0035](0035-ein-modell-zwei-migrationssaetze.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
