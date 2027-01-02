# 0053. Umzug zwischen SQLite und PostgreSQL mit derselben Sicherungsdatei

Datum: 2027-01-02

## Status

Accepted

## Kontext

Ein Verein soll vom Laptop auf einen Server umziehen können und zurück. Der Laptop benutzt SQLite, der Server meist PostgreSQL. [ADR 0041](0041-sicherung-als-gepruefte-kopie.md) und das [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md) (6.2.1) sehen dafür ein Vereinsarchiv vor, das von der Datenbank unabhängig ist. Offen war das Format.

## Entscheidung

- **Das Archiv ist eine Sicherung, wie sie der Laptop schon heute erstellt:** eine gepackte SQLite-Datei. Ein leerer Server mit PostgreSQL liest sie ein und gibt auf Wunsch selbst eine solche Datei aus. Ein zweites Format gibt es nicht.
- **Kopiert wird nach dem Datenmodell:** Die Liste der Tabellen und ihre Reihenfolge ergeben sich aus dem Modell von EF Core. Eine neue Tabelle ist damit von selbst dabei.
- **Ältere Dateien** bringen die vorhandenen Migrationen für SQLite auf den aktuellen Stand, bevor kopiert wird. Dateien einer neueren Version werden abgelehnt.
- **Alle IDs bleiben gleich, verschlüsselte Werte bleiben verschlüsselt.** Beides hängt zusammen: Ein Wert und eine Passwort-Hülle öffnen sich nur an ihrer eigenen Stelle ([ADR 0036](0036-verfahren-der-verschluesselung.md)).
- **Eingelesen wird nur in eine leere Datenbank**, in einer einzigen Transaktion. Mit PostgreSQL hat RunnersDesk keine eigene Sicherung, zu der es zurück könnte.
- **Passwörter** gelten weiter. Hat jemand weniger Zeichen, als der Server verlangt, kommt die Person erst mit einem neuen Passwort hinein. Was der Verein selbst zusätzlich verlangt, bleibt eine Bitte mit „Später“.

**Alternativen:**

- **Eigenes Format, zum Beispiel JSON in einem ZIP:** ohne SQLite lesbar. Es bräuchte aber eine eigene Version, eigene Umbauten für ältere Dateien und eigene Prüfungen, zusätzlich zu den Migrationen.
- **`pg_dump` und Werkzeuge wie pgloader:** brauchen jemanden mit Zugang zum Server und führen nur in eine Richtung.

## Konsequenzen

- Für Vereine gibt es weiter nur ein Wort und eine Datei: die Sicherung.
- Ein Test füllt jede Tabelle des Modells, zieht in beide Richtungen um und vergleicht jeden Wert. Kennt er den Typ einer neuen Spalte nicht, schlägt er fehl.
- Mit der Datei ziehen auch die Verbindungen der Geräte um. Der Server hat aber eine andere Adresse, deshalb scannen die Handys den QR-Code neu.
- Während des Umzugs liegt die Datei unverpackt im Datenordner des Servers. Danach wird sie gelöscht, nach einem Absturz beim nächsten Start.
- Ein vorgeschalteter Reverse Proxy muss große Anfragen durchlassen und lange genug warten (README).
- Das Format passt auch für mehrere Vereine auf einem Server: Die Datei enthält dann nur den eigenen. Gebaut ist das noch nicht. Was fehlt, steht im [Entwurf](../specs/2027-01-02-umzug-design.md). Bis dahin gibt ein Server mit mehreren Vereinen keine Datei heraus, damit niemand fremde Daten bekommt.
- Das Zeichen U+0000 in einem Text geht beim Kopieren verloren, weil PostgreSQL es nicht speichern kann.

Siehe auch: [Entwurf](../specs/2027-01-02-umzug-design.md), [ADR 0035](0035-ein-modell-zwei-migrationssaetze.md), [ADR 0043](0043-anmeldung-mit-cookies-und-rechten.md)
