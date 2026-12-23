# 0035. Ein Modell mit zwei Migrationssätzen, Vereinstrennung im Datenbankkontext

Datum: 2026-12-23

## Status

Proposed

## Kontext

[ADR 0003](0003-sqlite-lokal-postgresql-im-server.md) verlangt SQLite und PostgreSQL mit getrennten Migrationen, [ADR 0010](0010-verein-als-mandant.md) eine Vereins-ID mit globalem Abfragefilter. Beide lassen offen, wie das im Code aussieht. EF Core führt je Kontexttyp genau einen Satz Migrationen.

## Entscheidung

- Es gibt ein Datenmodell, `RunnersDeskDbContext`. Mit ihm läuft SQLite. `PostgresDbContext` erbt davon, ändert nichts am Modell und trägt nur die Migrationen für PostgreSQL. Der übrige Code kennt nur den gemeinsamen Typ.
- Die Einstellung heißt `database.type` mit den Werten `sqlite` (Standard) und `postgresql`, die Verbindung `database.connection`. Ein unbekannter Wert oder eine fehlende Verbindung beendet den Start mit einer Meldung, statt still mit einer leeren SQLite-Datei zu beginnen.
- Eine Tabelle gehört zu einem Verein, wenn ihre Klasse `IClubOwned` umsetzt. Der Kontext ergänzt dann selbst Fremdschlüssel, Filter und Prüfung. Man kann sie also nicht einzeln vergessen.
- Lesen: Ohne gewählten Verein liefert der Filter nichts.
- Schreiben: Neue Zeilen bekommen den aktuellen Verein. Zeilen eines anderen Vereins zu speichern, zu löschen oder den Verein zu wechseln, wird abgelehnt.
- IDs sind UUID v7 und entstehen in der Anwendung, bei beiden Datenbanken gleich.
- Tests laufen gegen beide Datenbanken. Ohne Docker werden die PostgreSQL-Tests auf dem Entwicklungsrechner übersprungen; in der CI schlagen sie dann fehl.

## Konsequenzen

- Jede Modelländerung braucht zwei Migrationen. Ein Test schlägt an, wenn eine fehlt.
- Der Schutz richtet sich gegen Versehen im eigenen Code. Rohes SQL, das nicht über eine gefilterte Abfrage läuft, und `IgnoreQueryFilters` umgehen den Filter, Massenänderungen umgehen die Prüfung beim Schreiben. Beides gehört in jedem Review angesehen.
- Die Tabelle der Vereine selbst ist nicht gefiltert, weil die Anmeldung sie braucht, bevor ein Verein gewählt ist.
- Zeitnahme-Ereignisse haben noch keinen Verein. Das Handy kennt ihn bisher nicht; die Zuordnung kommt mit Veranstaltung und Einladungstoken.
- Daten von SQLite nach PostgreSQL zu übernehmen, ist damit nicht gelöst. Dafür ist die Sicherung vorgesehen (Gesamtdesign, 6.9).

Siehe auch: [ADR 0024](0024-konfigurationsdateien-in-toml.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
