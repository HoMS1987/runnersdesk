# Umzug zwischen Laptop und Server

Stand: 02.01.2027. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Die Umsetzung steht in [ADR 0053](../adrs/0053-umzug-mit-der-sicherung.md).

## Auf einen Blick

- Ein Verein kann mit allen Daten vom Laptop auf einen Server umziehen und zurück **[E]**.
- Dafür dient dieselbe Datei wie für die Sicherung, es gibt also kein zweites Format **[E]**.
- Der erste Schritt geht nur in ein leeres RunnersDesk; vorhandene Daten zu ersetzen oder mehrere Vereine kommen später **[E]**.
- Namen und Kontaktdaten bleiben unterwegs verschlüsselt, Benutzer und Passwörter ziehen mit um.
- Wer auf dem Laptop ein Passwort unter 15 Zeichen hatte, wählt auf dem Server bei der ersten Anmeldung ein neues **[E]**.
- Server und Seiten sind gebaut, die Seiten nach den Skizzen 33 bis 35 **[E]**.
- Mit mehreren Vereinen auf einem Server geht es noch nicht. Das Format passt dafür, es fehlen aber einige Teile (Abschnitt „Mehrere Vereine auf einem Server“).

## Ablauf

**Vom Laptop auf den Server:**

1. Auf dem Laptop unter „Sicherungen“ sichern und die Datei herunterladen, oder sie vom USB-Stick nehmen.
2. Die Seite des neuen Servers öffnen und die Datei auswählen. Hat der Betreiber ein Einrichtungspasswort gesetzt, wird es auch dafür gebraucht.
3. Mit dem bisherigen Namen und Passwort anmelden. Ist das Passwort zu kurz, fragt die Seite zuerst nach einem neuen.
4. Die Geräte für die Zeitnahme neu verbinden, denn die Adresse ist eine andere.

**Vom Server auf den Laptop:** Auf dem Server unter „Sicherungen“ alle Daten herunterladen. Auf dem Laptop die Datei wie jede andere Sicherung wiederherstellen. Das geht dort auch, wenn schon Daten da sind, weil der Laptop sie vorher sichert.

**Danach gibt es zwei Stände.** Was im alten RunnersDesk noch geändert wird, kommt nicht von selbst im neuen an. Die Seite zum Herunterladen sagt das. Das Ausleihen einer Veranstaltung für den Lauftag ist ein eigenes Vorhaben ([Gesamtdesign](2026-12-18-gesamtdesign-design.md), 6.10).

## Was mitkommt

Alles aus der Datenbank: Läufer, Vereine, Veranstaltungen, Meldungen, Zeiten, Ergebnisse, Altersklassen, Urkunden, Logo, Einstellungen des Vereins, Benutzer, Notfallschlüssel und die Nummern und Namen der Geräte. Nicht dabei sind `runnersdesk.toml`, die Protokolle und die älteren Sicherungen.

## Was schiefgehen kann

| Fall | Verhalten |
|---|---|
| Der Server hat schon einen Verein, Geräte oder Zeiten | Ablehnung, nichts ändert sich |
| Datei beschädigt oder keine Sicherung | Ablehnung, bevor die Datenbank angefasst wird |
| Datei stammt von einer neueren Version | Ablehnung mit Hinweis, zuerst RunnersDesk zu aktualisieren |
| Fehler oder Absturz mitten im Kopieren | Die Datenbank bleibt leer, der Versuch lässt sich wiederholen |
| Jemand richtet gleichzeitig einen Verein ein | Wer zuerst fertig ist, gilt; der andere bekommt eine Ablehnung |
| Jemand wurde auf dem Laptop gelöscht, die Datei ist älter | Auf dem neuen Server ist die Person wieder da, wie bei jeder älteren Sicherung auf einem neuen Computer. Deshalb vor dem Umzug frisch sichern |
| Der Reverse Proxy lässt nur kleine Dateien zu | Die Anfrage scheitert; das README nennt die nötige Einstellung |
| Der Reverse Proxy oder der Browser wartet nicht lange genug | Die Seite zeigt einen Fehler, der Server kopiert aber zu Ende. Nach dem Neuladen erscheint die Anmeldung |

## Mehrere Vereine auf einem Server

Heute gibt es je Server genau einen Verein; das Einrichten eines zweiten wird abgelehnt. Die Datei bleibt auch später dieselbe: eine SQLite-Datei, in der dann nur der eigene Verein steht. IDs sind weltweit eindeutig und jeder Verein hat seinen eigenen Schlüssel, deshalb stören sich die Daten verschiedener Vereine nicht **[E]** ([ADR 0010](../adrs/0010-verein-als-mandant.md)).

Dafür fehlt noch **[V]**:

| Was | Warum |
|---|---|
| Geräte, Zeiten, Zugänge und Verbindungscode bekommen eine Vereins-ID | Sonst lässt sich nicht sagen, welche Zeiten in die Datei gehören |
| Herunterladen nimmt nur den eigenen Verein mit | Heute nimmt es die ganze Datenbank |
| Einlesen neben vorhandenen Vereinen | Heute muss der Server leer sein. Ist der Verein schon da, braucht es eine Regel, ob seine Daten ersetzt werden |
| Jemand gibt einem neuen Verein den Platz frei | Heute genügt das Einrichtungspasswort des leeren Servers |

**Was davon den Umzug betrifft**, geprüft am Code am 02.01.2027:

- Dateiformat, Prüfung, Umbau älterer Dateien und Reihenfolge der Tabellen bleiben. Ältere Dateien bekommen die Vereins-ID über dieselbe Migration wie die Datenbank; in ihnen steht nur ein Verein, die Zuordnung ist also eindeutig.
- Das Kopieren geht schon Verein für Verein. Es braucht einen Filter auf den einen Verein, und die beiden Tabellen mit nur einer Zeile (Kennung für die Handys, Verbindungscode) werden je Verein geführt.
- Nach dem Einlesen werden heute alle abgemeldet und alle offenen Seiten benachrichtigt. Das darf dann nur den einen Verein treffen.
- Mehrere Vereine gibt es nur mit PostgreSQL **[V]**. Mit SQLite ersetzt das Wiederherstellen die ganze Datei, also alle Vereine. So bleibt die Sicherung am Laptop, wie sie ist.

Solange das fehlt, gibt ein Server mit mehr als einem Verein keine Datei heraus. So bekommt niemand aus Versehen die Daten eines anderen Vereins. Was mehrere Vereine sonst noch brauchen, steht im [Gesamtdesign](2026-12-18-gesamtdesign-design.md) (6.2.1).

## Sicherheit

- Herunterladen darf nur, wer Sicherungen verwalten darf, also die Vereinsverwaltung.
- In der Datei sind Jahrgang, Verein und Zeiten lesbar. Ein Verlust ist ein Datenschutzvorfall, der zu bewerten ist (keine Rechtsberatung).
- Bis zur ersten Anmeldung gilt auf dem Server noch das kurze Passwort vom Laptop. Wer es errät, könnte es selbst ersetzen. Dagegen stehen die Bremse für Anmeldeversuche ([ADR 0049](../adrs/0049-server-nur-ueber-https-mit-bremse.md)) und die Liste häufiger Passwörter. Besser ist, auf dem Laptop schon vor dem Umzug ein langes Passwort zu wählen **[V]**.

## Gemessen

Am 02.01.2027 auf dem Entwicklungsrechner, PostgreSQL in Docker: 200.000 Uhrabgleiche brauchten 14 Sekunden nach PostgreSQL und 6 Sekunden zurück. Ein kleiner Server kann deutlich länger brauchen; das ist nicht gemessen.

## Ansätze

| Ansatz | Bewertung |
|---|---|
| **A. Dieselbe Datei wie die Sicherung** | **gewählt [E]**, 02.01.2027: ältere Dateien, Prüfung und Wiederherstellen am Laptop gibt es schon |
| B. Eigenes Archiv, zum Beispiel JSON in einem ZIP | ohne SQLite lesbar, braucht aber eigene Versionen und Umbauten bei jeder Änderung am Datenmodell |
| C. Werkzeuge der Datenbanken | nur für Fachleute mit Zugang zum Server |
