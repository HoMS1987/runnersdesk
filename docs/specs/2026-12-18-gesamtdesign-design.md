# RunnersDesk – Gesamtdesign: Software für Laufveranstaltungen kleiner Vereine

Datum: 18.12.2026
Status: Vom Eigentümer freigegeben am 19.12.2026. Die Rückmeldung des ersten Vereins steht noch aus.
Name: RunnersDesk **[E]** (früherer Arbeitstitel: Runners Competition Planner)

Grundlagen: [anforderungen.md](../anforderungen.md) (Lastenheft 2019),
[marktanalyse.md](../marktanalyse.md), [feature-ideen.md](../feature-ideen.md),
[tech-analyse.md](../tech-analyse.md).

Kennzeichnung: **[E]** = Entscheidung des Eigentümers, **[V]** = Vorschlag/Annahme von Claude,
korrigierbar, **[O]** = offen.

## Auf einen Blick

- RunnersDesk richtet sich an kleine Vereine mit Läufen von 50 bis 500 Teilnehmenden, meist ohne Chip-Zeitmessung und
  mit Ehrenamtlichen; erste Testpartner sollen kleine Vereine aus der Region sein
  **[E]** (Abschnitt 1).
- Stufe 1 wickelt die eigenen Läufe eines Vereins ab, Stufe 2 bringt die Cupwertung über mehrere Ausrichter
  **[E]** (Abschnitt 2).
- Als Misserfolg gilt, wenn am Ziel eine Zeit verloren geht, Helfer an Installation oder Fachbegriffen scheitern oder
  ein Verein seine Daten verliert (Abschnitt 3).
- Gewählt ist .NET 10 mit ASP.NET Core, EF Core und Vue 3 in einem Prozess; die Zeitnahme ist eine eigene, schlanke
  Web-App für die Handys **[E]** (Abschnitte 5 und 6.1).
- Dieselbe Software läuft lokal auf dem Laptop am Ziel mit SQLite und als Server mit Docker und Helm,
  zunächst für einen Verein, später auch für mehrere **[E]** (Abschnitte 6.2 und 6.2.1).
- Personendaten werden mit einem Schlüssel des Vereins verschlüsselt, bevor sie in die Datenbank gehen
  **[E]** (Abschnitt 6.8).
- Ein Laptop leiht sich eine Veranstaltung vom Server aus und lädt die Änderungen danach wieder hoch
  **[V]** (Abschnitt 6.10).
- Offen sind vor allem die Fragen an den Verein, Feldtests mit mehreren Handys und die rechtliche Prüfung des
  Datenschutzes (Abschnitt 8).

## 1. Absicht

Kleine Vereine richten Volks-, Stadt- und Trailläufe mit 50 bis 500 Teilnehmenden aus, meist
ohne Chip-Zeitmessung und mit Ehrenamtlichen, die das Werkzeug nur am Veranstaltungstag
bedienen. Vorhandene Lösungen sind entweder Windows-Programme alter Bauart (WinLaufen, Winlauf, Tria),
kosten Gebühren pro Teilnehmer bzw. verlangen Hardware (RACE RESULT) oder sind auf andere
Sportarten zugeschnitten (Ready2Race: Regatten).

Ziel ist eine Software, die für viele kleine Vereine attraktiv ist **[E]**. Erste Nutzer und
Testpartner sollen kleine Vereine aus der Region sein, die mehrere Läufe im Jahr ausrichten oder an einem Cup
teilnehmen **[E]**. Zugesagt hat noch keiner. Später können beliebige
Vereine sie nutzen **[E]**.

Finanzierung offen (kostenlos mit Spenden, kleiner Betrag, Abo, bezahltes Hosting). Eine kleine
Aufwandsentschädigung ist langfristig erwünscht **[E]**. Die Architektur darf keine dieser
Varianten verbauen **[V]**.

## 2. Ausbaustufen

| Stufe | Inhalt | Status |
|---|---|---|
| 1 | Eigene Läufe eines Vereins ausrichten: Läufer, Veranstaltung, Zeitnahme, Ergebnisse, Urkunden | **[E]** zuerst |
| 2 | Cupwertung über mehrere Ausrichter | **[E]** zweite Stufe |
| später | Online-Anmeldung, weitere Wertungsarten (Gewichtslauf, Mehrkampf, Mannschaft), Hosting-Angebot | **[V]** |
| nach den ersten Tests mit Vereinen | Android-Paket der Zeitnahme (6.4), mit möglichst hoher Priorität | **[E]** |

## 3. Ziele, Nicht-Ziele, Anti-Ziele

### Ziele (Stufe 1)

- Ein Verein kann einen Lauf vollständig abwickeln: Voranmeldungen importieren, Nachmeldung vor
  Ort, Startnummern, mehrere Distanzen inkl. Walking, Zeitnahme mit Handys, Ergebnislisten als
  PDF am selben Tag, Urkunden.
- Bedienbar ohne Schulung für Ehrenamtliche, die das Werkzeug einmal im Jahr nutzen **[V]**
  (Hauptziel, kein Extra).
- Läuft offline am Ziel auf einem Laptop und genauso als Server **[E]**.
- Läuferdaten bleiben über Jahre erhalten **[V]**. Die Jahresrangliste des Vereins nutzt
  dieselbe Wertungslogik wie der Cup und kommt deshalb mit Stufe 2 **[V]**.
- Personendaten sind ohne Vereinspasswort nicht lesbar, auch nicht für den Betreiber eines
  Servers im Ruhezustand **[E]**.

### Nicht-Ziele (Stufe 1)

- Online-Anmeldung mit Bezahlung (später, Architektur hält sie offen) **[V]**
- Chip-/Transponder-Zeitmessung **[E]** („möglichst ohne Spezialhardware“)
- Gewichtslauf, Mehrkampf, Mannschaftswertung, Handicap **[E]** (Architektur muss sie erlauben)
- Cupwertung (Stufe 2), aber Datenmodell bereitet sie vor **[V]**
- Native Apps in App Stores **[V]**
- Signierte macOS-Version **[E]**

### Anti-Ziele (Misserfolg, auch wenn es technisch funktioniert)

- Am Zielstrich geht eine Zeit verloren, weil ein Handy, das WLAN oder der Laptop ausfällt.
- Helfer scheitern an Installation, Zertifikaten, Firewall oder Fachbegriffen.
- Ein Verein verliert seine Daten, weil es keine verständliche Datensicherung gab.
- Die Software ist nur mit Internet oder nur mit einem Konto beim Anbieter nutzbar.

## 4. Randbedingungen

- Hauptanwendung lauffähig auf Windows, Linux, macOS, jeweils x64 und arm64 **[E]**.
- Lokal: keine separate Datenbankinstallation **[E]**.
- Server: Docker-Image (linux/amd64, linux/arm64) und Helm-Chart, Helm-Chart bei TrueCharts
  **[E]** (Beitrag dort erst als Entwurf zur Freigabe).
- Zeitnahme auf Android und iOS über den Browser **[E]**.
- Code-Signatur möglichst kostenlos über SignPath Foundation, das setzt eine OSI-Lizenz, ein
  öffentliches Repository und keine proprietären Abhängigkeiten voraus **[E]**. Bis zum ersten
  Release sollte das Repository privat bleiben; seit dem 30.12.2026 ist es öffentlich **[E]**.
- Alle Abhängigkeiten müssen OSI-lizenziert sein und eine kommerzielle Nutzung erlauben **[V]**.
- Lizenz des Projekts: Code unter AGPL-3.0-or-later mit App-Store-Erlaubnis, Texte unter CC BY-SA 4.0, Name und
  Logo nicht freigegeben, Beiträge mit Zustimmung nach dem DCO **[E]**, 21.12.2026 (ADR 0033).
- Testbetrieb und erste Präsentation auf dem Heimserver des Eigentümers (Talos/Kubernetes)
  **[E]**; später ggf. Hetzner Cloud mit eigenem Talos-Cluster **[V]**.

## 5. Betrachtete Ansätze

| Ansatz | Bewertung |
|---|---|
| **A. .NET 10 + ASP.NET Core + SPA** | **Gewählt [E].** Stärkste Sprache des Eigentümers, alle Plattformen inkl. ARM, reifes SQLite und EF Core, gute Tests |
| B. Go + SPA | Kleinste Binaries, aber neue Sprache, schwache PDF-Bibliotheken |
| C. TypeScript für alles | Eine Sprache, aber höherer Pflegeaufwand im npm-Ökosystem |
| Kotlin/Ktor (wie Ready2Race) | JVM mitliefern, Ready2Race auf PostgreSQL festgelegt |
| Rust | Steile Einarbeitung |
| Desktop-Hülle (Electron, Tauri, Photino) | Kein Vorteil, Handys greifen ohnehin per HTTP zu |
| Blazor als Oberfläche | Zeitnahme-Handys: zu groß (WASM) oder braucht Dauerverbindung (Server) |

Details und Quellen: [tech-analyse.md](../tech-analyse.md), Abschnitt 1 und 2.

## 6. Architektur

### 6.1 Bausteine

```
┌──────────────────────── Hauptanwendung (ein Prozess) ────────────────────────┐
│ ASP.NET Core (.NET 10, self-contained, ohne AOT)                              │
│  ├─ REST-API (Verwaltung)          ├─ SignalR-Hub (nur Neuigkeiten)           │
│  ├─ Domänenkern (Wertung, AK)      ├─ PDF-Erzeugung (PDFsharp/MigraDoc)       │
│  ├─ Verschlüsselung Personendaten  ├─ Sicherung/Wiederherstellung             │
│  └─ EF Core ── SQLite (lokal) | PostgreSQL (Server)                           │
│ Statische Dateien: Verwaltungs-SPA (Vue 3) + Zeitnahme-App (minimal)          │
└──────────────────────────────────────────────────────────────────────────────┘
        ▲ Browser am Laptop / im Büro            ▲ Handys im WLAN (QR-Code)
```

- **Backend:** ASP.NET Core auf .NET 10 (LTS), self-contained, **kein Native AOT** **[E]**.
- **ORM:** EF Core **[E]**, getrennte Migrationssätze für SQLite und PostgreSQL **[E]**.
  Keine datenbankspezifischen SQL-Befehle in der Fachlogik **[V]**.
- **Verwaltungsoberfläche:** Vue 3 mit TypeScript und Vite **[E]** (wie im
  workoutcalendar, [ADR 0005](../adrs/0005-vue-fuer-die-verwaltungsoberflaeche.md)). Fachlogik gehört ins
  Backend, die Oberfläche bleibt einfach **[V]**. Eigene Bausteine mit eigenem CSS, die schwierigen auf Grundlage von Reka UI ([ADR 0042](../adrs/0042-rahmen-der-verwaltung.md)) **[E]**, 24.12.2026.
- **Zeitnahme-App:** eigene, minimale Web-App mit kleinem Ladevolumen, getrennt vom
  Verwaltungs-Frontend **[V]**. Gemeinsame TypeScript-Typen erlaubt.
- **Echtzeit:** Zeiten und Uhrabgleich laufen nur über HTTP. SignalR meldet offenen Seiten, dass es etwas Neues gibt, auch für Live-Anzeigen ([ADR 0029](../adrs/0029-zeiten-per-http-signalr-fuer-neuigkeiten.md)).
- **Mandanten:** Jeder Verein ist ein eigener Bereich, auch lokal **[V]**. Ein Server kann
  mehrere Vereine getrennt verwalten. Alle Tabellen mit Vereinsbezug tragen eine Vereins-ID,
  durchgesetzt über einen globalen Abfragefilter in EF Core **[V]**. Was dafür noch fehlt, steht in 6.2.1.
- **Sprachen:** Oberfläche Deutsch und Englisch von Anfang an (i18n mit `vue-i18n`, [ADR 0038](../adrs/0038-uebersetzungen-mit-vue-i18n.md)), weitere Sprachen später,
  z. B. Polnisch **[V]**. Texte stehen nur in Übersetzungsdateien. Der übrige Code liefert Kürzel und Werte, keine
  fertigen Texte **[V]**.

### 6.2 Betriebsarten

| Betriebsart | Datenbank | Zugriff der Handys | HTTPS |
|---|---|---|---|
| **Lokal (Laptop am Ziel)** | SQLite-Datei | `http://<LAN-IP>:<Port>` per QR-Code | Optional über Zertifikatsdienst (6.5) |
| **Server (Docker/Helm)** | PostgreSQL (empfohlen) oder SQLite | `https://<domain>` über Mobilfunk | Ja, über Ingress/cert-manager |

Drei Wege, die Software einzusetzen (Einzelheiten zum WLAN in 6.4.1):

```mermaid
flowchart TB
    subgraph W1["1. Nur Laptop und Handys (in Erprobung)"]
        H1["Handys"] <-->|"WLAN vom Laptop"| L1["Laptop am Ziel, SQLite"]
    end
    subgraph W2["2. Mit kleinem Router (empfohlen)"]
        H2["Handys"] <-->|"WLAN"| R2["Router, kein Internet nötig"]
        R2 <-->|"WLAN oder Kabel"| L2["Laptop am Ziel, SQLite"]
    end
    subgraph W3["3. Server im Internet"]
        B3["Browser im Büro oder zu Hause"] <-->|"Internet"| S3["Server, PostgreSQL oder SQLite"]
        H3["Handys"] -.->|"Mobilfunk, später (A-107)"| S3
        S3 <-->|"ausleihen und zurückgeben (6.10)"| L3["Laptop am Ziel, dort wie 1 oder 2"]
    end
```

- **Lokal, Auslieferung:** Installer **und** portable ZIP-Version **[E]**. Werkzeug für Installer
  und Updates: Velopack oder Inno Setup **[O]**, Kriterium OSI-Lizenz und Auto-Update.
  - Installer: Daten im Benutzerprofil, Firewall-Regel, Startmenü-Eintrag.
  - Portabel: Daten im Unterordner `data` neben dem Programm, Firewall-Freigabe beim ersten
    Start mit Erklärung.
  - **Start [E]**, 25.12.2026 (A-120): Nach dem Start öffnet sich die Oberfläche im Browser. Eine Verknüpfung auf dem Desktop und im Startmenü startet das Programm; läuft es schon, öffnet sie nur die Oberfläche. Geprüft wird das, bevor das Programm die Datenbank anfasst, damit ein zweiter Start nichts daran ändert ([ADR 0045](../adrs/0045-start-und-symbol-in-einem-prozess.md)).
  - **Symbol im Infobereich (Tray) [E]**, 25.12.2026 (A-121): Es öffnet die Oberfläche und beendet RunnersDesk. Dazu „Gerät verbinden“ und „Jetzt sichern“. Sind Geräte verbunden, fragt „Beenden“ nach **[V]**. „Beenden“ steht auch im Menü der Oberfläche **[E]**. Auf Windows ein kleines eigenes Projekt, das den Server im selben Prozess startet; der Server selbst bleibt für Linux und Docker ohne Symbol (ADR 0045). Einzelheiten im [Entwurf](2026-12-25-start-tray-installer-design.md).
  - **Update [E]**, 25.12.2026 (A-122, A-123): Der Installer liegt auf GitHub, installiert für alle Benutzer oder nur für einen und erkennt und aktualisiert eine vorhandene Installation beider Arten, ohne dass jemand Daten kopiert. Mit Internet zeigt die Oberfläche eine neue Version an und bietet das Update an; auf einem Server zeigt sie nur den Hinweis. Von selbst wird nichts eingerichtet **[V]**. Die Datenbank wird vorher gesichert, das gibt es schon ([ADR 0035](../adrs/0035-ein-modell-zwei-migrationssaetze.md)).
  - **Werkzeug:** Inno Setup kann das von Haus aus, die Ausnahme bei der Lizenz gilt **[E]** ([ADR 0012](../adrs/0012-lizenzen-und-code-signatur.md)). Vorgeschlagen ist es in [ADR 0046](../adrs/0046-installer-mit-inno-setup.md), angenommen wird es nach dem Versuch auf dem Surface. Bei einer Installation für alle Benutzer sind die Daten gemeinsam **[E]**, 25.12.2026. Einzelheiten im [Entwurf](2026-12-25-start-tray-installer-design.md).
  - **Zu beachten bei Velopack:** Es installiert je Benutzer nach `%LocalAppData%\<Paketname>` und entfernt diesen Ordner beim Deinstallieren, laut Quelltext auch beim Installieren über eine ältere Version ([Doku](https://docs.velopack.io/integrating/preserved-files)). Der Datenordner heißt heute `%LocalAppData%\RunnersDesk`. Beide müssen verschieden sein, sonst löscht eine Deinstallation die Daten des Vereins. Eine Firewall-Regel braucht Administratorrechte, die diese Installation nicht hat **[O]**.
- **Plattform-Reihenfolge:** Windows zuerst und signiert (SignPath) **[E]**. macOS wird gebaut und
  getestet, aber unsigniert ausgeliefert, mit Anleitung zum Öffnen **[E]**. Linux über Tarball
  und Docker **[V]**.
- **Server:** Multi-Arch-Image, Helm-Chart mit Ingress/TLS, PVC, Secrets, Liveness/Readiness
  **[V]**. Bei SQLite im Cluster: genau ein Pod, Strategie `Recreate` **[V]**.
- **Konfigurationsdateien** in TOML **[E]** ([ADR 0024](../adrs/0024-konfigurationsdateien-in-toml.md)). Eine Datei
  `runnersdesk.toml` nur für den Betrieb (Port, Datenbank, Ordner); Einstellungen von Verein und Personen bleiben in
  der Datenbank **[V]**. Änderungen werden wenn möglich zur Laufzeit übernommen **[E]**; Port, Datenbank und Ordner
  erst nach einem Neustart **[V]**. In der Oberfläche unter Einstellungen › Betrieb: lokal änderbar, die Oberfläche
  schreibt dann die Datei und meldet „Neustart nötig“, wo das zutrifft; auf dem Server nur zur Ansicht **[E]**.

### 6.2.1 Mehrere Vereine auf einem Server

Zunächst gilt: ein Verein je Installation. Mehrere Vereine auf einem Server bleiben möglich **[E]**, 24.12.2026. Gebaut wird das erst, wenn ein zweiter Verein es braucht.

**Vorbereitet:** Mit Schritt 1 der [Anmeldung](2026-12-24-anmeldung-design.md) sind Benutzer, Passwort-Hüllen und bekannte Computer je Verein getrennt, und jeder Verein hat einen eigenen Datenschlüssel. Selbst bei einem Fehler in der Trennung wären die Namen eines anderen Vereins nicht lesbar.

**Zwei Regeln [E]**, 24.12.2026:

- Neue Tabellen mit Vereinsdaten bekommen immer eine Vereins-ID ([ADR 0010](../adrs/0010-verein-als-mandant.md)).
- Es gibt zwei Arten von Sicherung:

| | Umfang | Wer | Wofür |
|---|---|---|---|
| Sicherung des Servers | alle Vereine | Betreiber | Ausfall des Servers |
| Vereinsarchiv | ein Verein, unabhängig von der Datenbank | Vereinsverwaltung | eigene Sicherung, Umzug vom Laptop auf den Server und zurück |

**Erster Schritt [E]**, 02.01.2027: umziehen in ein leeres RunnersDesk, vom Laptop auf einen Server und zurück. Die Datei dafür ist die Sicherung selbst **[V]** ([Umzug](2027-01-02-umzug-design.md), [ADR 0053](../adrs/0053-umzug-mit-der-sicherung.md)).

**Vereinsarchiv bei mehreren Vereinen, noch nicht gebaut [V]:**

- Personendaten bleiben darin verschlüsselt. Benutzer und Hüllen gehören dazu, danach gelten also die Passwörter vom Tag des Archivs.
- Das Wiederherstellen ersetzt nur die Daten dieses Vereins, in einem Schritt. Ein Archiv, das Daten eines anderen Vereins ändern würde, lehnt der Server ab.
- Abgemeldet werden nur die Personen dieses Vereins, und nur seine Handys senden ihre Zeiten noch einmal.
- Bei mehreren Vereinen darf die Vereinsverwaltung die Sicherung des ganzen Servers weder herunterladen noch einspielen. Dafür braucht es ein eigenes Recht beim Betreiber.

**Was sonst noch fehlt:**

- Geräte, Zeiten, Zugänge der Handys und der Code zum Verbinden haben noch keine Vereins-ID. Solange es nur einen Verein gibt, lässt sie sich mit einer Migration nachtragen, am besten zusammen mit der Verbindung von Zeiten und Veranstaltung.
- Meldungen an offene Seiten gehen heute an alle. Sie müssen je Verein getrennt werden.
- Benutzernamen sind nur innerhalb eines Vereins eindeutig. Vor dem Anmelden muss deshalb feststehen, um welchen Verein es geht, am einfachsten über eine eigene Adresse je Verein **[V]**.
- Weitere Vereine legt das Betreiberkonto an. Es kann keine Personendaten öffnen ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).

**Bis dahin** bekommt jeder Verein eine eigene Installation, also einen eigenen Container mit eigener Datenbank und Adresse. Mit SQLite hat er damit auch seine eigene Sicherung. Für wenige Vereine kann das auf Dauer die einfachere Lösung sein **[V]**.

### 6.3 Datenmodell (Skizze) [V]

Umgesetzt sind seit dem 30.12.2026 Vereine und Teams, Läufer, Veranstaltung, Wettbewerb und Meldung ([Entwurf](2026-12-30-datenmodell-design.md), [ADR 0050](../adrs/0050-meldung-mit-kopie-name-nur-beim-laeufer.md)). Die Seiten dazu sind im Bau ([Entwurf](2026-12-30-seiten-testlauf-design.md)). Der Rest der Skizze ist offen.

```
Verein ─┬─ Person (Läuferstamm, Personendaten verschlüsselt)
        ├─ Altersklassen-Standard (eigene oder abgeleitet von Vorlage)
        ├─ Veranstaltung ─┬─ Wettbewerb (Distanz/Walking, Wertungsart, Startgebühr,
        │                 │                zugelassene AK, Startzeit)
        │                 ├─ Meldung (Person × Wettbewerb, Startnummer, AK-Snapshot,
        │                 │           Bezahlstatus, Quelle: Import/Nachmeldung)
        │                 ├─ Zeitnahme-Ereignis (append-only, siehe 6.4)
        │                 ├─ Gerät (Handy/Laptop, Rolle, Einladungstoken)
        │                 └─ Ergebnis (Projektion, jederzeit neu berechenbar)
        └─ Vorlage (Urkunde, Ergebnisliste, Veranstaltung aus Vorjahr)
Cup (Stufe 2) ── beteiligte Vereine, Regeln, Altersklassen-Standard, freigegebene Ergebnisse
```

- **Cup-Topologie (Stufe 2) [V]:** Vereine geben Ergebnisse einer Veranstaltung ausdrücklich für
  den Cup frei, per Upload an den Cup-Server oder als Datei. Das funktioniert unabhängig davon,
  ob der Verein lokal oder auf einem Server arbeitet. Die Zuordnung derselben Person über
  Vereine hinweg passiert bei der Cup-Auswertung (Name, Geburtsjahr, Verein, Prüfliste), nicht
  über eine vereinsübergreifende Personen-ID.

- **Cup-Regeln (Stufe 2) als Daten [E]:** Punktetabelle, beste n Ergebnisse, Mindestteilnahmen,
  Kilometerpunkte, Regeln bei Punktgleichheit, höchstens eine Strecke pro Veranstaltung,
  zulässige Strecken je Altersklasse, Teamwertung nach Teilnehmerzahl mit geteilten (halben)
  Punkten. Ein Lauf kann zu mehreren Cups mit verschiedenen Regeln gehören.
  Die Regeln der beiden untersuchten Serien stehen in [vereine-und-cups.md](../vereine-und-cups.md)
  und dienen als Testfälle **[V]**.
- **Fremde Ergebnisse im Cup [E]:** Import per CSV/Excel mit Spaltenzuordnung, weil nicht alle
  Ausrichter dieselbe Software nutzen.
- **Vereine und Teams [E]:** eigene Entität mit Vorschlägen beim Tippen und Aliasnamen für andere
  Schreibweisen, statt freiem Text an der Person.
- **Ohne Wertung [E]:** Wettbewerbe und einzelne Meldungen können ohne Wertung laufen. Der
  Ausschluss nur aus der Cupwertung ist eine eigene Angabe.
- **Sonderwertung (Stufe 2) [E]:** zusätzliche Wertung im selben Lauf, z. B. Kreismeisterschaft, nur für dafür
  gemeldete Teilnehmende.
- **Bestenlisten [E]:** ewige Bestenliste und Streckenrekorde je Lauf (Stufe 2), mit Import alter
  Ergebnisse. Nur Läufe mit derselben Strecke sind vergleichbar **[V]**.

- **Wertungsart als erweiterbarer Baustein** **[E]**: Stufe 1 liefert „Zeit über feste Distanz“
  und „Strecke in fester Zeit“ (Stundenlauf mit Rundenzählung, ohne Gewicht) **[E]**. Weitere
  Arten kommen als neue Implementierung einer Wertungs-Schnittstelle hinzu, ohne Umbau des Kerns
  **[V]**.
- **Personen-Identität über Jahre:** gleiche Person in mehreren Veranstaltungen erkennen
  (Vorschlag beim Tippen, Dublettenprüfung). Grundlage für Jahresrangliste und Cup **[V]**.
- **Identifikatoren:** alle Entitäten mit global eindeutigen IDs (UUID), damit Daten aus
  verschiedenen Installationen später zusammengeführt werden können (Cup, Umzug) **[V]**.
- **Geschlecht:** M, W und eine weitere Kategorie gemäß DLV-Empfehlung „nicht-binär“; Wertungen
  getrennt/gemischt konfigurierbar **[V]**.

### 6.4 Zeitnahme

Grundlage: [tech-analyse.md](../tech-analyse.md), Abschnitt 3. Vom Eigentümer bestätigt: 3.3 bis
3.5 **[E]**.

- **Beitritt:** Laptop zeigt QR-Code mit Adresse und Einladungstoken; Token bindet Gerät an
  Veranstaltung und Rolle (Zeiten tippen, Startnummern erfassen, Runden zählen) **[E]**.
  Umgesetzt ist das Verbinden mit eigenem Schlüssel je Handy ([ADR 0040](../adrs/0040-zugang-der-handys-per-qr-code.md)); die Bindung an Veranstaltung und Rolle folgt.
- **Ereignisprotokoll append-only:** jedes Gerät erzeugt Ereignisse mit eigener ID, Gerät,
  laufender Nummer, monotoner Zeit; Korrekturen sind eigene Ereignisse; Ergebnisse sind eine
  Projektion **[E]**.
- **Offline-Puffer:** IndexedDB auf dem Handy, Nachsenden bei Wiederverbindung, idempotente
  Speicherung am Server **[E]**.
- **Uhrabgleich:** NTP-artig gegen den Server, Messungen als Ereignisse gespeichert, Neuberechnung
  möglich **[E]**. Springt die Uhr des Laptops oder übernimmt ein anderer Laptop, bleiben die Abstände der Zeiten richtig ([ADR 0044](../adrs/0044-uhr-des-servers-in-abschnitten.md)).
- **Zwei-Personen-Verfahren** (Zeiten und Startnummern getrennt) und Prüfliste für Widersprüche
  **[V]**.
- **Laptop als vollwertige Rückfall-Station** (Tastatur) **[V]**.
- **Manuelle Erfassung** **[E]**: Mit der Stoppuhr genommene und notierte Zeiten lassen sich
  eintragen, für einzelne Läufer oder den ganzen Lauf, auch ohne Handys.
  - Schnelleingabe per Tastatur: Startnummer und Laufzeit, Enter, nächste Zeile. Beim Stundenlauf
    Runden und Reststrecke **[V]**.
  - Einträge sind Ereignisse mit der Quelle „manuell“ und der Laufzeit ab Start statt einer
    Gerätezeit. Prüfliste und Korrekturen gelten genauso **[V]**.
  - Parallelbetrieb: Manuelle und per Handy erfasste Zeiten stehen getrennt nebeneinander und
    überschreiben sich nicht. Pro Wettbewerb ist festgelegt, welche Quelle gilt. Eine
    Vergleichsansicht zeigt Abweichungen je Startnummer **[V]**.
- **Import fremder Zeiten** **[E]**: Text- und CSV-Dateien mit merkbarer Spaltenzuordnung, fertige Zuordnung
  für TriaZeit, danach ein Bericht über übernommene und abgelehnte Zeilen
  ([ADR 0020](../adrs/0020-fremde-zeiten-per-dateiimport.md)). Beim Import ist anzugeben, ob die Datei
  Uhrzeiten oder Laufzeiten ab Start enthält; ein Uhrversatz ist einstellbar **[V]**.
- **Aufräumen nach dem Lauf** **[E]**, 23.12.2026: Beim Abschluss der Veranstaltung werden die berechneten Zeiten gespeichert. Die Uhrabgleiche der Handys löscht die Software 3 Monate danach, die Frist ist einstellbar. Die Zeiten bleiben, bis der Verein die Veranstaltung löscht ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)).
- **Nur die aktuelle Veranstaltung lesen** **[V]**: Die Live-Liste lädt im Durchstich noch alle gespeicherten Ereignisse und würde mit jedem Lauf langsamer. Sobald es Veranstaltungen gibt, liest sie nur deren Ereignisse.
- **Doppelte Erfassung** derselben Startnummer innerhalb weniger Sekunden wird zusammengefasst **[E]**. Die
  Ereignisse bleiben gespeichert, nur die Auswertung zählt sie einmal. Das Zeitfenster ist voreingestellt und
  deutlich kürzer als eine Runde **[V]**.
  - Am selben Gerät gilt der erste Tipp, bei zwei Geräten die längere Zeit, bei drei die mittlere, wenn nicht zwei übereinstimmen **[E]**, 23.12.2026 ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md)).
    Liegen die Zeiten mehr als 1 Sekunde auseinander, kommt der Fall auf die Prüfliste **[E]**.
  - Umgesetzt ist die Berechnung (24.12.2026), noch ohne Datenbank, Prüfliste und Oberfläche. Welche Erfassungen zum selben Zieleinlauf gehören (Zeitfenster), gibt der Aufrufer vor. Der Abstand wird an den genauen Zeiten gemessen, auch bei zweimal Tippen am selben Gerät. Bei mehr als drei Geräten gilt ebenfalls die mittlere Zeit, bei gerader Anzahl die längere der beiden mittleren **[E]**, 24.12.2026.
  - Weil die längere Zeit gilt, kann jemand hinter eine Person rutschen, die an einem der Geräte erst danach ankam. Die Prüfliste meldet das, auch wenn die Zeiten höchstens eine Sekunde auseinanderliegen **[E]**, 24.12.2026. Gebaut wird das mit der Prüfliste.
- **Gemeinsame Warteliste** mehrerer Geräte **[E]** (A-100 bis A-104, Vorposten in Stufe 1): Startnummern, die ein Vorposten oder ein Zeitnehmer vorab eintippt,
  erscheinen auf allen Handys am Ziel als Kacheln. Ein Tipp auf die Kachel nimmt die Zeit, die Kachel verschwindet dann
  auf allen Geräten. Die Liste ist eine Projektion aus dem Ereignisprotokoll; sie verteilt nur Arbeit und erzeugt selbst
  nie eine Zeit. Ohne Verbindung arbeitet jedes Handy mit seiner Liste weiter; doppelte Zeiten fängt die Regel oben ab.
  Zwei „Zeit ohne Nummer“ verschiedener Geräte kurz nacheinander lassen sich nicht sicher einem Läufer zuordnen und
  stehen als „vermutlich derselbe Läufer“ auf der Prüfliste **[V]**. Bedienung: [oberflaeche.md](../oberflaeche.md).
- **Wettbewerb abgeschlossen** **[E]**: Sind alle gestarteten Läufer eines Wettbewerbs erfasst, melden das die Geräte
  und der Laptop. Ein auf diesen Wettbewerb beschränktes Gerät bietet an, bei allen zu helfen oder gezielt einen weiteren
  Wettbewerb dazuzunehmen, z. B. wenn dort nur noch wenige Läufer unterwegs sind (A-105). Gestartet ist
  jede Meldung mit Startnummer ohne Status „nicht angetreten“ oder „aufgegeben“ **[V]**; fehlt dieser Status, wird
  der Wettbewerb nie abgeschlossen, deshalb zeigt der Laptop die noch Fehlenden an **[V]**.
- **Tablets** nehmen Zeiten genauso wie Handys, mit eigener Aufteilung im Querformat **[E]**.
- **Start und gelaufene Zeit** **[E]** (A-43, A-109): Die geplante Startzeit jedes Wettbewerbs wird beim Anlegen der
  Veranstaltung festgelegt (A-12), die Uhr startet aber nie von selbst. Gestartet wird am Laptop, der Zentrale; dort lässt
  sich auch festlegen, dass mehrere Wettbewerbe gemeinsam starten. Die Handys zeigen die gelaufene Zeit jedes
  gestarteten Wettbewerbs nur zur Information, einklappbar, und in den Einträgen die gelaufene Zeit statt der Uhrzeit.
  - Gespeichert wird weiter die Gerätezeit nach Uhrabgleich; die gelaufene Zeit ist eine Berechnung aus Zielzeit und
    Startzeit. Wird der Start zu spät gedrückt, lässt sich die Startzeit am Laptop korrigieren, und alle Zeiten des
    Wettbewerbs rechnen sich neu **[V]**.
  - Ein Start am Handy, etwa als eigene Rolle für die Person mit der Startpistole, ist eine Idee für später
    ([feature-ideen.md](../feature-ideen.md)) **[O]**.
- **Abgleichansicht** **[E]**: Zeiten und Startnummern nebeneinander, Abweichungen farbig und zusätzlich mit
  Symbol, damit die Anzeige auch bei Farbsehschwäche lesbar ist **[V]**.
- **Warnung bei unbekannter Startnummer** am Handy **[E]**. Das Gerät erhält dafür nur die vergebenen Nummern,
  keine Namen. Der Eintrag wird trotzdem gespeichert **[V]**.
- **Status je Meldung** **[E]**: nicht angetreten, aufgegeben, disqualifiziert (mit Grund).
- **Live-Anzeige** von Zwischenständen und Ergebnissen auf einem Bildschirm oder Handy, z. B. für
  Moderation und Siegerehrung, über dieselbe SignalR-Verbindung; ohne Personendaten nur mit
  Startnummern **[E]**.
- **Android-Paket als Zusatz** **[E]**: APK mit Capacitor aus demselben Web-Code. Die App gibt es seit
  21.12.2026, sie gehört zu Stufe 1 **[E]**, 25.12.2026 (A-53). Der Server liefert das APK selbst aus, lokal wie auf einem Server **[E]**. Der QR-Code führt auf die Zeitnahme, die auf Android zuerst „Im
  Browser starten“ und „App installieren“ anbietet. iOS bleibt bei der Web-App. Einstellbare Server-Adresse
  und Abgleich der Protokollversion sind ab Stufe 1 vorgesehen
  ([ADR 0018](../adrs/0018-android-paket-als-zusatz.md)).
- **Wie genau Zeiten genommen werden**, klärt der Eigentümer mit dem Verein **[O]**. Die
  Architektur unterstützt mindestens: Einzelgerät mit Startnummer pro Tipp, Zwei-Personen-
  Verfahren, Rundenzählung.
- **Rundungsregel für Handzeiten**, geprüft am 23.12.2026: Straße auf die volle Sekunde aufrunden, Bahn auf die Zehntelsekunde (IWR TR19.10). Das ist der Standard, der Verein kann ihn ändern (A-110). Plätze richten sich nach dem Einlauf, nicht nach der gerundeten Zeit (A-111) **[E]** ([ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md), [handzeitnahme.md](../handzeitnahme.md)).
  - Umgesetzt ist die Berechnung von Runden, Plätzen und Strecke beim Stundenlauf (24.12.2026), noch ohne Einstellung und Oberfläche. Nach einem gemeinsamen Platz bleiben die folgenden Plätze frei (1, 1, 3). Bei genau gleicher Zeit ohne Entscheidung des Vereins sind die Plätze vorläufig und als offen gekennzeichnet. Setzt der Verein einen gemeinsamen Platz, obwohl jemand dazwischen ins Ziel kam, steht diese Person hinter beiden **[E]**, 24.12.2026.

### 6.4.1 WLAN am Ziel

Handys und Laptop brauchen ein gemeinsames WLAN, aber kein Internet. Reihenfolge der Empfehlung:

1. **Eigener kleiner Router** **[E]**: unabhängig vom Ort, einmal eingerichtet, immer gleich. Braucht Strom,
   z. B. aus einer Powerbank mit passendem Anschluss **[V]**.
2. **Vorhandenes WLAN** vor Ort, sofern sich Geräte darin gegenseitig erreichen (keine Client-Isolation)
   **[V]**.
3. **WLAN vom Laptop** **[V]**, ohne weiteres Gerät:
   - Der „Mobile Hotspot“ von Windows teilt laut Microsoft eine bestehende Internetverbindung. Ohne eine solche
     Verbindung startet er nach mehreren Quellen oft nicht. Im Test vom 22.12.2026 ging er mit der LAN-Verbindung
     aus; über einen anderen aktiven Adapter gestartet, lief er ohne Internet weiter.
   - Auf einem Surface Pro 7 startete er am 23.12.2026 per Programm ganz ohne Internet, ohne Zusatzgerät und ohne Administratorrechte. Windows schaltet ihn nach 5 Minuten ohne Handy ab; das lässt sich aussetzen. Offen ist der Betrieb über Stunden mit mehreren Handys **[O]**.
   - Startet die Software den Hotspot später selbst, überwacht sie auch, dass er an bleibt **[E]**. Geht er aus, startet sie ihn von selbst neu und zeigt am Laptop eine deutliche Meldung, wenn das nicht gelingt **[V]**. Die Handys sammeln die Zeiten währenddessen weiter.
   - Windows bietet Programmen eine eigene Schnittstelle (Wi-Fi Direct im „Legacy Mode“), mit der der Laptop
     als normaler Zugangspunkt auftritt. Damit könnte die Software das WLAN selbst starten. Ob das mit
     üblichen WLAN-Karten und mehreren Handys stabil läuft, zeigt ein Test **[O]**.

**Im Serverbetrieb** senden die Handys über Mobilfunk direkt an den Server; das WLAN zum Laptop am Ziel ist der
Rückfallweg **[E]**, Stufe „Später“ (A-107). Ist die Veranstaltung an einen Laptop ausgeliehen, dient der Server nur
als Weiterleitung: Er sammelt die Zeiten in einem Postfach und gibt sie an den Laptop weiter, sobald dieser Internet hat.
In die ausgeliehene Veranstaltung schreibt er nichts, die Sperre aus 6.10 bleibt **[E]**
([ADR 0025](../adrs/0025-server-als-weiterleitung-fuer-zeiten.md)). Schon in Stufe 1 vorzusehen **[E]**: eindeutige
Ereignis-IDs (vorhanden), eine Geräte-Freigabe, die später auch der Server prüfen kann, und keine Namen in
Zeitnahme-Ereignissen.

Ein zweiter QR-Code kann die Handys direkt mit dem WLAN verbinden **[V]**. Im Feldtest zu prüfen **[O]**:
Reichweite, Zahl der Handys und ob sie ohne Internet im WLAN bleiben oder zu Mobilfunk wechseln.
**Erster Befund vom 22.12.2026** (je ein Gerät): Das Android-Handy erreichte den Laptop dauerhaft nur mit
ausgeschalteten mobilen Daten, im Browser und in der App, auch über HTTP. Die App bindet sich deshalb an das WLAN, solange
der Server darin liegt; damit hielt die
Verbindung auf dem Testhandy auch mit mobilen Daten (23.12.2026). Das iPhone erreichte ihn über HTTP immer, über HTTPS mit
eingeschalteten mobilen Daten oder mit dem Laptop als Hotspot, der den Namen selbst beantwortet (23.12.2026).
Details in [https-im-lokalen-netz.md](../https-im-lokalen-netz.md).
Quellen: [tech-analyse.md](../tech-analyse.md), Abschnitt 3.3.

### 6.5 HTTPS im lokalen Netz

- **Immer verfügbar:** Zeitnahme über einfaches HTTP ohne Service Worker. Einschränkungen: keine
  PWA-Installation, kein Wake Lock, keine Kamera **[E]**.
- **Optional:** zentraler Zertifikatsdienst nach Plex-Modell **[E]** (Test auf dem Heimserver).
  Zeitpunkt **[V]**: nach dem ersten echten Lauf, nicht auf dem kritischen Pfad.
  - Eigene Domain; Dienst mit autoritativem DNS beantwortet `192-168-1-10.<id>.<domain>` mit der
    LAN-IP.
  - Installation erzeugt Schlüssel selbst und lässt per DNS-01 ein Let's-Encrypt-Zertifikat für
    `*.<id>.<domain>` ausstellen; der private Schlüssel verlässt die Installation nicht.
  - Grenzen: Handys brauchen Internet für DNS, Laptop muss vor jedem Lauf zur Verlängerung kurz
    online sein, Router mit DNS-Rebind-Schutz brauchen eine Ausnahme.
- **Eigene Stammzertifizierungsstelle:** nur als Option für vereinseigene Geräte, nicht Standard
  **[V]**.
- **Importiertes eigenes Zertifikat:** möglich, z. B. für Vereine mit eigener Domain **[E]**.
- Die Zeitnahme-App funktioniert in beiden Varianten mit demselben Code **[V]**.

### 6.6 Altersklassen

- Konfigurierbare Altersklassen-Standards mit Stichtagsregel (Kalenderjahr oder Wettkampftag),
  Grenzen und Distanzbeschränkungen **[E]**.
- Mitgelieferte Vorlagen: DLV nach DLO (Stand 25.07.2026), Swiss Athletics, WMA und neutrale Zehn-Jahres-Klassen, keine
  eigene für den ÖLV **[E]**, 30.12.2026 ([technische Analyse](../tech-analyse.md), Abschnitt 4.4.2).
- Vereine können Vorlagen kopieren und eigene Standards anlegen **[E]**.
- Jede Veranstaltung speichert einen Snapshot des verwendeten Standards **[V]**.
- Cups legen einen Standard fest; Läufe eines Cups mit abweichendem Standard erzeugen eine Warnung
  **[E]**.
- Disziplinen können eigene Standards haben, z. B. Walking mit zwei Klassen (bis 64, ab 65) **[E]**.
- Datenmodell-Skizze: [tech-analyse.md](../tech-analyse.md), Abschnitt 4.5.

### 6.7 Urkunden und Ergebnislisten

- **Urkunden:** Hintergrund als PDF oder Bild hochladen, Felder per Drag & Drop platzieren,
  Speicherung als JSON, Erzeugung mit PDFsharp **[E]**. Jedes Feld ist freiwillig, auch Platz und Unterschriften;
  so entstehen auch Teilnahmeurkunden (A-124) **[E]**. Einzelheiten: [Entwurf zu den PDFs](2026-12-30-pdf-design.md).
- **Ergebnislisten:** feste, gut gestaltete Vorlagen (Logo, Kopf, Spaltenauswahl), Namensanzeige
  voll, gekürzt oder nur Startnummer **[V]**. Technik: MigraDoc **[V]**, Typst als spätere Option.
- Listenarten laut Lastenheft: pro Distanz, gesamt gemischt, gesamt M/W, AK gemischt, AK M/W.
- Zusätzlich Start- und Teilnehmerlisten zum Drucken **[E]**.
- Schriften mit freier Lizenz (SIL OFL) mitliefern, die polnische Zeichen enthalten. Umlaute und polnische
  Zeichen in Namen gelten für Anzeige, Suche, Sortierung, Import und PDF und werden getestet **[E]**.

### 6.8 Datenschutz und Verschlüsselung

- **Personendaten** (Name, vollständiges Geburtsdatum, E-Mail, Adresse, Telefon) werden in der Anwendung
  verschlüsselt, bevor sie in die Datenbank gehen **[E]**. Gilt für SQLite und PostgreSQL
  gleichermaßen.
- **Schlüsselhierarchie [V]:** zufälliger Datenschlüssel pro Verein; dieser wird mit einem aus dem
  Vereinspasswort abgeleiteten Schlüssel (Argon2id) verschlüsselt gespeichert. Mehrere Benutzer
  eines Vereins bekommen jeweils eine eigene Hülle desselben Datenschlüssels.
- Datenschlüssel liegt nur im Speicher, solange ein Vereinsbenutzer angemeldet ist **[E]**.
  Ausnahme **[V]**: Ist eine Veranstaltung als „läuft gerade“ markiert, bleibt der Schlüssel im
  Speicher, bis die Veranstaltung abgeschlossen oder das Programm beendet wird. So sperrt sich
  die Nachmeldung nicht, wenn sich jemand abmeldet. Nach einem Neustart muss ein Berechtigter den
  Schlüssel einmal entsperren.
- **Passwörter** **[E]**, 23.12.2026: Anzeige der Stärke, Untergrenze 8 Zeichen am Laptop und 15 auf dem Server, Mindestlänge durch die Vereinsverwaltung erhöhbar, regelmäßiger Wechsel und Vorgaben zu Groß- und Kleinbuchstaben, Zahlen und Sonderzeichen nur als Option (A-112, [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- **Zweiter Faktor** nur auf dem Server **[E]**, 23.12.2026. Freiwillig, Code aus einer Authenticator-App, vom Verein für alle verlangbar **[V]** (A-114, [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- **Einladung, Änderungsprotokoll und Knopf „Sperren“** in Stufe 1 **[E]**, 23.12.2026 (A-115 bis A-117). Das Protokoll enthält keine Namen von Läufern.
- **Sperre und Zeitnahme** **[E]**, 23.12.2026: Eine Sperre beeinträchtigt die Zeitnahme nie. Start, Zeiten und Startnummern gehen ohne Anmeldung weiter, auch nach einem Neustart; bei laufender Veranstaltung sperrt sich nichts von selbst (A-113, [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- **Benutzer und Rollen [V]:** Auf dem Server hat jede Person eine eigene Anmeldung mit eigener Schlüsselhülle. Am Laptop
  entscheidet der Verein, ob eine gemeinsame reicht **[E]** (A-82). Rollen: Vereinsverwaltung, Meldestelle, Auswertung, später erweiterbar **[E]**, 24.12.2026 ([Entwurf der Anmeldung](2026-12-24-anmeldung-design.md)). Zeitnahme-Handys
  brauchen keine Anmeldung, nur das Einladungstoken, und sehen keine Personendaten. Auf einem
  gemeinsamen Server legt in der Testphase der Betreiber Vereine an; Selbstregistrierung später.
- **Wiederherstellungsschlüssel** zum Ausdrucken bei der Einrichtung **[V]**.
- Ohne entsperrten Schlüssel zeigt die Anwendung nur Startnummern **[E]** (Lastenheft 2019).
- Lesbar bleiben: Startnummern, Zeiten, **Geburtsjahr**, Altersklasse, Geschlecht, Verein/Team
  des Läufers **[V]**. Das erlaubt
  Altersklassen-Neuberechnung und Plausibilitätsprüfungen ohne entsperrten Schlüssel.
  Damit sind Zeitnahme und Ergebnisberechnung ohne Namen möglich. Diese Angaben bleiben aber
  **personenbezogen** (Art. 4 DSGVO): Zusammen mit einer veröffentlichten Liste lässt sich die
  Person bestimmen. Löschfristen und Zugriffsschutz gelten deshalb auch für sie.
- Suche nach Namen: Entschlüsseln und im Speicher suchen; bei der erwarteten Datenmenge
  ausreichend **[V]**.
- **Grenze ehrlich benannt:** Während einer aktiven Sitzung könnte ein Betreiber mit
  Root-Rechten technisch mitlesen. Formulierung nach außen: „verschlüsselt gespeichert, ohne
  Vereinspasswort nicht lesbar“.
- **Keine** Verschlüsselung der gesamten Datenbankdatei lokal; das liegt beim Eigentümer des
  Rechners **[E]**.
- Ende-zu-Ende-Verschlüsselung im Browser ist ausgeschlossen **[E]**.
- **Einfaches Löschkonzept** **[E]**, Einzelheiten in
  [ADR 0019](../adrs/0019-einfaches-loeschkonzept.md), Werte **[V]**:
  - ein Häkchen „Daten für künftige Läufe merken“; ohne Häkchen werden Kontaktdaten 3 Monate nach
    dem Lauf automatisch gelöscht
  - eine Frist für Namen: 3 Jahre nach der letzten Teilnahme, mit jährlichem Vorschlag aufzuräumen
  - Löschen lässt Platz, Zeit, Altersklasse und Startnummer stehen
  - „Daten ausgeben“ und „Daten löschen“ je Person
- **Ausgabe von Listen [V]:** Namensanzeige wählbar, Schalter zum Ausblenden der Namen unter 16 und ein
  Kennzeichen „ohne Namen“ je Person. Weil oft nur der Jahrgang bekannt ist, gilt der Schalter bis
  zum Ende des Jahres, in dem jemand 16 wird.
- **Außerhalb der Software [E]:** was der Verein auf seiner Webseite veröffentlicht und wie lange.
- **Hosting für Vereine:** Vertrag zur Auftragsverarbeitung nötig (Art. 28 DSGVO). Präsentationen und
  Tests nutzen erfundene Daten **[E]**.
- Kopien auf Handys und ausgeliehenen Laptops löscht die Software nach bestätigter Übertragung
  **[V]**. Zeiten bleiben auf den Handys bis zum Abschluss der Veranstaltung, damit sie nach dem Einspielen einer Sicherung noch einmal gesendet werden können ([ADR 0041](../adrs/0041-sicherung-als-gepruefte-kopie.md)).
- Die Cup-Datei enthält den Jahrgang, damit Personen sicher zugeordnet werden **[V]**.
- Bestenlisten (Stufe 2): Wie Namen über die Frist hinaus stehen bleiben dürfen, ist offen **[O]**.
- Cup (Stufe 2): Vereine geben Daten bewusst für den Cup frei; diese werden mit einem Cup-Schlüssel
  verschlüsselt **[V]**.

### 6.9 Datensicherung

- Eingebaute Funktion „Sicherung erstellen“ und „Wiederherstellen“ **[E]**.
- Automatische Sicherung mit Erinnerung an die Kopie auf einen USB-Stick **[E]**, 23.12.2026 (A-118). Sie entsteht beim Start und stündlich bei Änderungen; aufgehoben wird 30 Tage lang und bis 500 MB, beides einstellbar **[E]**, 24.12.2026 ([Design](2026-12-24-sicherung-design.md), [ADR 0041](../adrs/0041-sicherung-als-gepruefte-kopie.md)).
- Eine Sicherung ist zunächst eine geprüfte Kopie der SQLite-Datenbank **[E]**. Sie enthält die ganze Datenbank und passt deshalb nur, solange es einen Verein je Installation gibt. Mit derselben Datei zieht ein Verein auf einen Server mit PostgreSQL um und zurück **[V]**, 02.01.2027; ein eigenes Archiv, wie am 24.12.2026 vorgesehen, entfällt damit (6.2.1). Personendaten bleiben darin verschlüsselt.
- Nach dem Wiederherstellen senden die Handys alle Zeiten noch einmal, damit keine fehlt.
- Nach dem Wiederherstellen werden bekannte Löschungen erneut angewendet **[V]**.
- Ordnerkopie der portablen Version nur bei beendetem Programm sicher; die Oberfläche weist darauf
  hin **[V]**.
- Server mit PostgreSQL: Der Betreiber sichert selbst, RunnersDesk liefert die Anleitung **[E]**, 24.12.2026.

### 6.10 Laptop und Server: Veranstaltung ausleihen

Anforderung **[E]**: einfach halten; vor dem Wettkampf den Stand vom Server holen, danach die
Änderungen hochladen; Sperre gegen gleichzeitiges Hochladen; gleichzeitig stattfindende
Wettkämpfe müssen möglich sein; offen für spätere Erweiterung.

Lösung **[V]**: Ausleihe pro Veranstaltung (Check-out/Check-in).

1. **Ausleihen:** Ein Vereinsbenutzer verbindet den Laptop mit dem Server und leiht eine
   Veranstaltung aus. Der Laptop lädt die Veranstaltung mit Meldungen, die betroffenen Personen,
   Altersklassen-Standard und Vorlagen herunter. Personendaten bleiben verschlüsselt; der Laptop
   entsperrt sie mit dem Passwort des Benutzers.
2. **Sperre:** Der Server vergibt für diese Veranstaltung eine Ausleihe an genau eine Installation
   (Kennung, Benutzer, Zeitpunkt). Solange sie besteht, ist die Veranstaltung auf dem Server nur
   lesbar. Andere Veranstaltungen bleiben frei. Zwei gleichzeitige Läufe werden einfach von zwei
   Laptops ausgeliehen.
3. **Offline arbeiten:** Am Ziel läuft alles lokal wie in der lokalen Betriebsart.
4. **Zurückgeben:** Der Laptop lädt seine Änderungen hoch:
   - Ereignisprotokoll der Zeitnahme (append-only, daher konfliktfrei),
   - neue und geänderte Meldungen,
   - neue und geänderte Personen.
   Der Server übernimmt alles in einem Schritt und hebt die Ausleihe auf.
5. **Konflikte:** nur bei Personen-Stammdaten möglich, die auf beiden Seiten nach der Ausleihe
   geändert wurden (z. B. Adresse im Büro und am Ziel). Diese landen in einer Prüfliste; nichts
   wird stillschweigend überschrieben. Neue Personen sind wegen UUIDs konfliktfrei; mögliche
   Dubletten erscheinen ebenfalls in der Prüfliste.
6. **Notfall:** Ein Vereinsadmin kann eine Ausleihe zwangsweise aufheben (z. B. Laptop defekt), mit
   Warnung und Protokolleintrag. Ein späterer Upload dieses Laptops wird dann abgelehnt und kann
   nur als Prüffall importiert werden.
7. **Erweiterbar:** Derselbe Änderungsmechanismus dient später für
   - laufenden Abgleich, sobald am Ziel Internet besteht,
   - die Freigabe von Ergebnissen für den Cup,
   - Online-Anmeldungen, die während der Ausleihe auf dem Server eingehen und beim Zurückgeben
     zusammengeführt werden.

### 6.11 Anmeldung

- Stufe 1: **Import** von Voranmeldungen per CSV/Excel mit Spaltenzuordnung, **Nachmeldung** vor
  Ort im Werkzeug **[V]**. Das Lesen der Dateien ist ohne Seite und ohne Speichern umgesetzt: [Entwurf zum Einlesen](2026-12-30-dateien-einlesen-design.md).
- **Umstieg von Tria [V]:** Läufer und alte Ergebnisse kommen über den Excel- oder Text-Export von Tria
  und denselben Import mit Spaltenzuordnung. Dafür gibt es eine fertige Zuordnung. Das eigene
  Dateiformat von Tria (`.tri`) wird nicht gelesen. Der Aufbau ist aus dem Quellcode von Tria bekannt, eine echte Datei wurde noch nicht geprüft **[O]**.
  Hintergrund: [Marktanalyse](../marktanalyse.md).
- **Startgeld** je Wettbewerb nach Alter und Meldezeitpunkt, mit Nachmeldegebühr **[E]**.
- **Teilnehmerlimit** je Veranstaltung oder Wettbewerb mit Nachrückerliste **[E]**. Ohne eigene
  Online-Anmeldung wirkt es beim Import und bei der Nachmeldung **[V]**.
- **Zielschluss** je Wettbewerb **[E]**: Spätere Ankünfte werden erfasst und markiert, nicht
  verworfen **[V]**.
- **Kassenübersicht** am Ende des Tages: eingenommene Startgebühren je Wettbewerb und Zahlungsart,
  als PDF für die Vereinskasse **[E]**.
- **Vereinsmeldung (Stufe 2) [E]:** Eine Person meldet mehrere Teilnehmende gemeinsam an.
- Eigene Online-Anmeldung später **[V]**.
- Wie die Voranmeldung bei den Vereinen heute läuft, ist offen **[O]**.

### 6.11.1 Startnummern

- **Vorhandene gedruckte Nummern bleiben der Normalfall** **[E]**. Nach Erinnerung des Eigentümers werden sie bei der
  Anmeldung zugewiesen und ausgegeben, die Bestätigung steht aus **[O]**.
- Der Verein hinterlegt seinen Nummernvorrat als Bereiche, Lücken sind erlaubt, z. B. `1–80, 85–200`. Pro
  Wettbewerb ist ein eigener Bereich möglich, aber nicht nötig **[V]**.
- Bei der Ausgabe schlägt die Software die nächste freie Nummer vor, oder die Helfer tippen die Nummer ein, die sie
  in der Hand haben. Zuweisen geht auch vorab für Voranmeldungen **[V]**.
- Eine Nummer ist je Veranstaltung nur einmal vergeben, über alle Wettbewerbe hinweg, weil am Ziel alle zusammen
  ankommen. Ein Tausch bleibt nachvollziehbar, die alte Nummer ist danach für diese Veranstaltung gesperrt **[V]**.
- Steht eine Nummer nicht im Vorrat, warnt die Software, lässt sie aber zu **[V]**.
- **Eigene Startnummern drucken, Stufe 2** **[E]** (Idee des Eigentümers, Stufe **[V]**): PDF mit Vereinsfarben und
  Logo, farbig oder schwarz-weiß. **[V]**:
  - feste, gut lesbare Vorlage: sehr große schwarze Ziffern auf weißem Grund, Farbe nur in Kopf- und Fußzeile
  - A5, zwei Stück je A4-Blatt, mit Markierungen für die Sicherheitsnadeln
  - Standard ohne Namen, damit die Nummern wiederverwendbar sind
  - Hinweis auf reißfestes, wasserfestes Papier, weil normales Papier bei Regen und Schweiß nicht hält
  - dieselbe PDF-Technik wie bei den Urkunden, kein eigener Editor

### 6.12 Erscheinungsbild des Vereins

- Aufbau und Verhalten der Oberfläche: [oberflaeche.md](../oberflaeche.md).
- Vereinsfarben und Vereinslogo sind anpassbar **[E]**.
- Helles und dunkles Design, standardmäßig passend zur Einstellung des anzeigenden Geräts **[E]**
  ([ADR 0021](../adrs/0021-helles-und-dunkles-design.md)).
- Wirkung **[V]**: Oberfläche (Kopfzeile, Akzentfarben), Ergebnislisten, Start- und
  Teilnehmerlisten, Kassenübersicht, Live-Anzeige und als Vorschlag in neuen Urkundenvorlagen.
  Die Zeitnahme-App zeigt höchstens Logo und Akzentfarbe, damit sie schlicht und gut lesbar
  bleibt.
- Umsetzung **[V]**: Farben als Design-Variablen (CSS Custom Properties) zur Laufzeit; Logo als
  Bilddatei pro Verein. Die Software prüft den Kontrast und wählt Textfarben so, dass die
  Oberfläche lesbar bleibt (WCAG AA), auch bei hellen oder grellen Vereinsfarben.
- Farben und Schrift **[E]** (A-67): Hauptfarbe und optional Zweitfarbe, einstellbar per Farbwähler oder Farbwert und
  als Vorschlag aus dem Logo. Die Textfarbe auf der Vereinsfarbe ergibt sich aus dem Kontrast, frei wählbar ist sie nicht.
  Die Schrift für Überschriften stammt aus einer kleinen Auswahl mitgelieferter Schriften mit freier Lizenz und
  polnischen Zeichen; Fließtext und Tabellen bleiben bei der Standardschrift. Die Vereinsschrift gilt für Listen,
  Live-Anzeige und Urkundenvorschläge, nicht für die Verwaltungsoberfläche; dort erscheint nur die Hauptfarbe als Akzent.
- Eigene Hausschrift hochladen: später (A-108), mit Bestätigung des Vereins, dass er sie einbetten darf **[E]**.
- Bei mehreren Vereinen auf einem Server sieht jeder Verein sein eigenes Erscheinungsbild **[V]**.

### 6.13 Protokolle und Fehlersuche

- **Gutes Protokoll [E]** (23.12.2026): Treten später Probleme auf, muss sich aus den Protokollen nachvollziehen lassen, was passiert ist.
- **Server:** Er schreibt Protokolle ohne Personendaten ([ADR 0026](../adrs/0026-protokollierung-mit-serilog.md)).
- **Handy, Web-App und Android-App:** Ein kleines Protokoll auf dem Handy behält die letzten 2000 Einträge **[V]**: Verbindung verloren und wieder da, Übertragungen, jeder gescheiterte Versuch (gleiche hintereinander als eine Zeile mit Anzahl) und Ablehnungen, Speicherfehler, Uhrabgleich, Fehler bei der WLAN-Bindung, Version und Gerätetyp. Es liegt in einer eigenen Datenbank und darf das Erfassen einer Zeit nie verzögern oder verhindern. Öffentliche Serveradressen stehen nicht darin, weil sie den Verein nennen. Es lässt sich direkt vom Handy kopieren oder teilen und geht außerdem an den Laptop oder Server, sobald keine Zeit mehr auf die Übertragung wartet. Dort stehen die Zeilen im Protokoll des Servers **[V]**, damit eine Datei den Ablauf auf allen Geräten zeigt; sie werden mit ihm nach 14 Tagen gelöscht. Noch offen: Die Android-App meldet, wann sie an das WLAN gebunden war.
- **Datenexport zur Fehlersuche, später [E]:** Aus der Anwendung lässt sich ein Datensatz ausgeben, mit dem sich ein Fehler nachstellen lässt. Inhalt **[V]**: Zeitnahme-Ereignisse, Startnummern, Wettbewerbe, Einstellungen ohne Passwörter, Version und Protokolle. Personendaten sind standardmäßig nicht enthalten, Namen werden durch Platzhalter ersetzt. Vor dem Speichern zeigt die Software, was enthalten ist. Verschickt wird nichts automatisch.
- Auch ein Export ohne Namen kann personenbezogen sein, weil Startnummer und Zeit zu einer veröffentlichten Ergebnisliste passen (6.8). Er gehört deshalb nicht öffentlich in ein Issue.

## 7. Entwicklungsablauf

Wie im Projekt workoutcalendar **[E]**:

- Branches `main` (Releases) und `dev` (Integration), Feature-Branches, PRs gegen `dev`,
  Squash-Merge, Commit-Konvention `[TYPE] [#Issue] …`.
- **Versionen** nach Semantic Versioning mit `alpha`, `beta` und `rc` als Vorabversionen, z. B. `1.0.1-alpha01`
  oder `1.2.0-rc02` **[E]** ([ADR 0023](../adrs/0023-semantische-versionierung.md)).
- TDD; Bugfixes mit 5-Why und Regressionstest.
- **Visual Studio** **[E]**: Das ganze Projekt lässt sich in Visual Studio 2026 (ab 18.0, nötig für .NET 10)
  laden, bearbeiten, starten und testen.
  - Eine Solution für Backend, Tests und beide Oberflächen; die Vue-Teile als JavaScript-Projekte
    (`.esproj`) **[V]**.
  - F5 startet Backend und Oberfläche zusammen mit SQLite, ohne Docker. Tests laufen im Test-Explorer,
    nur die PostgreSQL-Tests brauchen Docker **[V]**.
  - Alles geht ebenso über die Kommandozeile, weil CI und andere Editoren darauf angewiesen sind **[V]**.
- CI mit GitHub Actions: Build, Tests gegen SQLite **und** PostgreSQL (Testcontainers),
  Frontend-Tests, E2E mit Playwright, Lizenzprüfung der Abhängigkeiten **[V]**.
- ADRs in `docs/adrs/` für alle Entscheidungen dieses Dokuments.
- Testinstallation auf dem Heimserver für Präsentation und Feldtest **[E]**.
- **Kein Zieltermin [E].** Ein Verein sollte die Anforderungen prüfen, bevor programmiert wird; diese Regel hat der Eigentümer am 30.12.2026 aufgehoben **[E]**.
- Reihenfolge **[V]**: zuerst ein schmaler Durchstich (Import, Nachmeldung, manuelle
  Erfassung, PDF-Ergebnisliste, Windows), dann die Zeitnahme mit Handys, danach Urkunden, Installer, Docker/Helm, Ausleihe,
  macOS.

## 8. Offene Punkte

### Mit dem Verein zu klären

1. Wie läuft die Voranmeldung heute (Plattform, Format)?
2. Welche Werkzeuge werden heute für Zeitnahme, Auswertung, Ergebnislisten und Urkunden genutzt?
3. Wie werden Zeiten am Ziel genommen (Personen, Verfahren, Engpässe)? Nach Erinnerung des
   Eigentümers standen früher immer mehrere Zeitnehmer am Ziel. Offen ist, ob sie sich die Arbeit
   teilten oder dieselben Läufer doppelt stoppten. Welche Zeit bei doppelter Messung gilt, regelt
   seit 23.12.2026 [ADR 0037](../adrs/0037-zeiten-runden-und-plaetze.md).
4. Netzwerk am Ziel: WLAN, Hotspot, Mobilfunkempfang?
5. Wie entsteht eine Jahresrangliste heute (Punkte, Zeiten, Anzahl Läufe)?

### Vom Eigentümer zu entscheiden

6. Name der Anwendung: entschieden am 19.12.2026, **RunnersDesk** **[E]**
   ([namensideen.md](../namensideen.md)).
7. Lizenz: entschieden am 21.12.2026, AGPL-3.0-or-later für den Code und CC BY-SA 4.0 für Texte **[E]** ([ADR 0033](../adrs/0033-lizenz-agpl-und-cc-by-sa.md)).

### Zu prüfen

8. Feldtest mit 3 bis 4 Handys (iOS Safari, Android Chrome, Samsung Internet): Erreichbarkeit,
   Bildschirmsperre, Erhalt der IndexedDB-Daten.
9. ÖLV-Regelwerk: am 30.12.2026 nicht gefunden, für die Vorlagen nicht mehr nötig. Die Rundungsregel ist geprüft ([handzeitnahme.md](../handzeitnahme.md)).
10. SignPath-Voraussetzungen im Detail.
11. Datenschutzkonzept vor dem ersten Einsatz mit echten Daten rechtlich prüfen lassen, inkl.
    Verantwortung beim Cup (Art. 26 DSGVO) und Körpergewicht beim Gewichtslauf (Art. 9 DSGVO).

## 9. Dem Umsetzenden überlassen

- Projektstruktur, Schichtung, Bibliotheken innerhalb der Lizenzvorgabe
- Konkretes Verschlüsselungsverfahren für Felder (z. B. AES-GCM), Argon2id-Parameter
- Port-Wahl. Logging ist entschieden
  ([ADR 0026](../adrs/0026-protokollierung-mit-serilog.md)).
