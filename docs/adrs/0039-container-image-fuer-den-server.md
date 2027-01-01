# 0039. Container-Image für den Server

Datum: 2026-12-24

## Status

Accepted

## Kontext

Auf einem Server soll RunnersDesk als Container laufen ([ADR 0014](0014-server-betrieb-docker-helm.md)). Offen war, wie das Image entsteht, wo es liegt und was der Server dafür können muss. Der Eigentümer hat die Arbeit am Image am 24.12.2026 freigegeben.

## Entscheidung

- **Basis:** `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra`. Darin gibt es keine Shell und keine Paketverwaltung, also wenig Angriffsfläche. Sprachen und Zeitzonen sind enthalten, die das Sortieren von Namen und lokale Uhrzeiten brauchen.
- **Ein Programmstand für alle Architekturen:** Das Programm wird vor dem Image-Bau einmal veröffentlicht und nur hineinkopiert. Das Image gibt es für linux/amd64 und linux/arm64.
- **Rechte:** Der Server läuft ohne Root (Benutzer 1654) und mit schreibgeschütztem Dateisystem. Er schreibt nur nach `/data`. Dort liegen Einstellungen, SQLite-Datenbank und Sicherungen, deshalb gehört der Ordner auch mit PostgreSQL in ein Volume.
- **Zustand:** `/health/live` sagt, dass der Prozess antwortet, `/health/ready` zusätzlich, dass die Datenbank erreichbar ist. Fällt die Datenbank aus, wartet die Plattform und startet den Server nicht neu.
- **Start:** Ist PostgreSQL noch nicht erreichbar, versucht es der Server bis zu 30-mal im Abstand von 2 Sekunden. Danach beendet er sich, und die Plattform startet ihn neu. Ein falsches Passwort führt sofort zum Abbruch.
- **Nur eine Instanz:** Mehrere gleichzeitig laufende Server sind nicht vorgesehen. Neuigkeiten für die Live-Liste erreichen nur Seiten, die am selben Server hängen.
- **Ablage:** `ghcr.io/homs1987/runnersdesk` **[E]**, 24.12.2026, mit der Versionsnummer als Tag. `latest` zeigt nur auf finale Versionen.
- **Veröffentlichung:** zusammen mit dem Release ([ADR 0034](0034-releases-aus-main-per-ci.md)). Bei jedem PR baut und prüft die CI das Image, lädt es aber nicht hoch.

## Konsequenzen

- Die CI prüft im laufenden Container: Start ohne Root, Daten nach dem Austausch des Containers, sauberes Beenden, spät startendes und ausfallendes PostgreSQL.
- Geprüft wird nur auf amd64. Das Image für arm64 enthält dieselben Programmdateien, ist aber nicht gestartet worden.
- Sicherheitsupdates der Basis kommen erst mit dem nächsten Release ins Image.
- Das Image ist noch privat, und zum Herunterladen braucht es eine Anmeldung bei GitHub. Das Repository ist seit dem 30.12.2026 öffentlich, über das Image wird getrennt entschieden **[O]**.
- Seit dem 25.12.2026 braucht die Verwaltung eine Anmeldung ([ADR 0043](0043-anmeldung-mit-cookies-und-rechten.md)). Die Schutzmaßnahmen für Server kamen am 30.12.2026 dazu ([ADR 0049](0049-server-nur-ueber-https-mit-bremse.md)). Seitdem gehört vor das Image ein Reverse Proxy mit HTTPS, und nur er darf den Port erreichen.
- Offen bleiben das Helm-Chart und die automatische Sicherung der Datenbank.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
