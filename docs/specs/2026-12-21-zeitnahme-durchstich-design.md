# Zeitnahme-Durchstich: Zeiten vom Handy sicher zum Laptop

Datum: 21.12.2026
Status: Entwurf, mit dem Eigentümer abgestimmt

## Auf einen Blick

- Der Durchstich ist ein technischer Nachweis: Ein Handy nimmt Zeiten, speichert sie sofort auf dem Gerät und überträgt
  sie an den Laptop, der sie live anzeigt **[E]**.
- Erbracht ist der Nachweis, wenn Tippen ohne Netz, Ausfall von WLAN oder Server, Neustart der Seite ohne Netz, zwei
  Handys gleichzeitig und der Uhrabgleich funktionieren (Abschnitt 2).
- Zeiten gehen nur per HTTP zum Server, der sie genau einmal speichert; SignalR meldet nur Neuigkeiten an den Laptop
  **[E]** (Abschnitt 4, ADR 0029).
- Ein fachliches Datenmodell mit Veranstaltung, Wettbewerb und Startnummer gehört nicht dazu, und die Oberfläche ist
  absichtlich roh.
- Bleiben sollen Ereignis-Format, Speicher und Sender am Handy, Speicherung am Server und Uhrabgleich; die Oberfläche
  fällt später weg (Abschnitt 7).
- Die Ergebnisse des Handtests vom 21.12.2026 stehen in [tech-analyse.md](../tech-analyse.md), Abschnitt 3.

## 1. Absicht

Der Durchstich ist zuerst ein **technischer Nachweis** **[E]**: Ein Handy nimmt Zeiten, speichert sie sofort auf dem
Gerät und überträgt sie an den Laptop. Ohne WLAN tippt es weiter, danach kommt jede Zeit genau einmal an. Der Laptop
zeigt die Zeiten live an.

Was sich wiederverwenden lässt, soll bleiben **[E]**. Deshalb entsteht der Nachweis in der echten Struktur
(`RunnersDesk.Timing`, `RunnersDesk.Server`, `RunnersDesk.Admin`) und testgetrieben. Die schwierigen Teile sollen
bleiben: Speicher auf dem Handy, Nachreichen, Speicherung am Server und Uhrabgleich. Die Oberfläche ist absichtlich
roh und wird später durch die Bedienung aus [oberflaeche.md](../oberflaeche.md) ersetzt.

Grundlage: Gesamtdesign 6.4, [ADR 0006](../adrs/0006-zeitnahme-als-eigene-web-app.md),
[ADR 0008](../adrs/0008-signalr-fuer-echtzeit.md), [tech-analyse.md](../tech-analyse.md) 3.1, 3.4 und 3.5.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

### Ziele: der Nachweis gilt als erbracht, wenn diese Fälle funktionieren

1. **Tippen ohne Netz:** Die Zeit ist im Speicher des Handys, bevor irgendetwas übers Netz geht.
2. **WLAN fällt aus und kommt wieder:** Das Handy tippt weiter. Danach liegen alle Zeiten genau einmal am Laptop, auch
   wenn das Handy etwas doppelt geschickt hat (zum Beispiel, weil die Antwort des Servers verloren ging).
3. **Seite startet ohne Netz neu** **[E]**: Lädt das Handy die Zeitnahme ohne Verbindung neu, erscheint sie trotzdem,
   zeigt die bisherigen Zeiten und nimmt weitere an.
4. **Laptop-Server startet neu:** Nichts geht verloren. Die Handys reichen von selbst nach, die Live-Liste am Laptop
   verbindet sich von selbst wieder.
5. **Zwei Handys gleichzeitig:** Die Zeiten beider Geräte liegen vollständig und getrennt vor.
6. **Uhrabgleich:** Geht die Uhr des Handys um einige Sekunden falsch, stimmen die Zeiten am Laptop trotzdem auf
   Bruchteile einer Sekunde. Die Messungen werden als Ereignisse mitgespeichert.

Geprüft wird mit automatischen Tests (Unit-, Server- und Browsertests) und am Ende einmal von Hand mit dem Handy des
Eigentümers am Laptop.

### Nicht-Ziele

- Kein fachliches Datenmodell: keine Veranstaltung, kein Wettbewerb, keine Startnummer, kein Startknopf, keine
  gelaufene Zeit (AGENTS.md: erst nach der Rückmeldung des ersten Vereins).
- Kein QR-Beitritt, keine Einladungstoken, keine Rollen. Jedes Gerät erzeugt sich selbst eine Kennung.
- Kein HTTPS und keine Zertifikate. Der Service Worker läuft auf `localhost` und auf dem Handy mit der Edge-Einstellung
  aus tech-analyse 3.2.
- Keine Verschlüsselung: Zeit-Ereignisse enthalten keine Personendaten.
- Keine Korrekturen (`Void`, `Correct`), keine Prüfliste, keine Zusammenfassung doppelter Tipps.
- Kein Drift-Ausgleich zwischen zwei Uhrmessungen (siehe 6.5).
- Kein Server-Betrieb mit PostgreSQL.

### Anti-Ziele (Misserfolg, auch wenn es technisch funktioniert)

- Eine getippte Zeit geht verloren, in irgendeinem der Fälle oben.
- Eine Zeit steht am Laptop doppelt.
- Das Handy zeigt „übertragen“, obwohl der Server die Zeit noch nicht dauerhaft gespeichert hat.
- Die Tests sind grün, aber am echten Handy im WLAN klappt es nicht. Deshalb gehört der Handtest dazu.
- Ein Update der App lädt die Seite mitten in der Zeitnahme neu.

## 3. Randbedingungen

- Abhängigkeiten nur mit OSI-Lizenz ([ADR 0012](../adrs/0012-lizenzen-und-code-signatur.md)), geprüft in der CI.
- Bezeichner, Code-Kommentare und Commits englisch, Texte der Oberfläche deutsch.
- Keine echten Läuferdaten in Tests und Beispielen.
- Daten am Server über EF Core ([ADR 0002](../adrs/0002-ef-core-ohne-native-aot.md)) in SQLite
  ([ADR 0003](../adrs/0003-sqlite-lokal-postgresql-im-server.md)), im Datenverzeichnis neben `runnersdesk.toml`.
- Service Worker gibt es nur in sicheren Kontexten: `localhost` oder HTTPS (tech-analyse 3.1). Im WLAN über
  `http://<LAN-IP>` läuft er nur mit der Edge-Einstellung `unsafely-treat-insecure-origin-as-secure`.
- IndexedDB funktioniert auch über HTTP. `crypto.randomUUID()` gibt es nur in sicheren Kontexten **[ungeprüft]**;
  IDs werden deshalb mit `crypto.getRandomValues()` erzeugt.
- Der Durchstich darf die spätere Verschlüsselung, die Geräte-Freigabe und die Weiterleitung über den Server
  ([ADR 0025](../adrs/0025-server-als-weiterleitung-fuer-zeiten.md)) nicht verbauen: eindeutige Ereignis-IDs, keine
  Namen in Zeit-Ereignissen.

## 4. Betrachtete Ansätze: Übertragung vom Handy zum Laptop

| Ansatz | Beschreibung | Bewertung |
|---|---|---|
| A. Wie ADR 0008 | SignalR als Hauptweg, bei Abbruch zusätzlich HTTP-Batch | Zwei Wege für denselben Zweck, doppelt Code und Tests; die heiklen Fälle liegen am Übergang |
| **B. Nur HTTP für Zeiten** | Handy schickt Unbestätigtes per HTTP, Server speichert idempotent und bestätigt; SignalR nur vom Server zu Laptop und später zu Handys | Ein Weg, leicht zu testen; im LAN schnell genug |
| C. Nur SignalR | Eigene Bestätigung und Wiederholung über SignalR | Verliert den Rückfallweg, den ADR 0008 vorsieht |

**Gewählt: B** **[E]**. Kein Verlust und keine Doppelten hängen an einem einzigen, gründlich getesteten Weg. Die
Entscheidung bekommt [ADR 0029](../adrs/0029-zeiten-per-http-signalr-fuer-neuigkeiten.md), die ADR 0008 in diesem
Punkt ersetzt.

## 5. Ablauf im Überblick

```
Handy (Timing)                         Laptop (Server)                     Laptop (Admin)
──────────────                         ───────────────                     ──────────────
Tipp → Ereignis in IndexedDB
     → Anzeige „gespeichert“
Sender: alle unbestätigten  ── POST /api/timing/events ──►  speichern (idempotent)
                            ◄── gespeicherte IDs ───────   ── SignalR „EventsStored“ ──► Liste ergänzen
     → Anzeige „übertragen“
Uhrabgleich alle 10 s       ── POST /api/clock ─────────►  Serverzeit
     → Messung als Ereignis ◄── t1, t2 ─────────────────
Service Worker: App-Dateien aus dem Cache, API immer übers Netz
```

## 6. Entscheidungen im Einzelnen

Markierung wie im Gesamtdesign: **[E]** vom Eigentümer entschieden, **[V]** Vorschlag, hier meist als Entscheidung des
Umsetzenden.

### 6.1 Zeit-Ereignis

Ein Ereignis ist unveränderlich. Felder (Teilmenge von tech-analyse 3.5) **[V]**:

| Feld | Bedeutung |
|---|---|
| `id` | UUID v7, auf dem Gerät erzeugt |
| `deviceId` | UUID des Geräts, beim ersten Start erzeugt und in IndexedDB gespeichert |
| `seq` | fortlaufend je Gerät ab 1, ohne Lücken |
| `timeBase` | UUID je Laden der Seite; `monoTs` gilt nur innerhalb derselben Zeitbasis (6.5) |
| `type` | `Tap` oder `ClockSample` |
| `monoTs` | monotone Gerätezeit in ms: `performance.timeOrigin + performance.now()` |
| `wallTs` | Wanduhr des Geräts (`Date.now()`), nur zur Information |
| `payload` | bei `ClockSample` die vier Zeitstempel der Messung (6.5), bei `Tap` leer |
| `receivedAt` | vom Server gesetzt |

- **IDs sind UUID v7** **[E]**, auch Gerätekennung und Zeitbasis. Neue Einträge landen so im Datenbankindex hinten.
  Sortiert wird nie nach der ID: Ihr Zeitstempel stammt von der Uhr des Handys, die falsch gehen kann. Über Geräte
  hinweg ordnet die umgerechnete Serverzeit, innerhalb eines Geräts `seq`.
- `seq` wird in derselben IndexedDB-Transaktion vergeben, in der das Ereignis gespeichert wird. So entstehen auch bei
  schnellem Tippen keine Lücken und keine doppelten Nummern.
- Die Tabelle `type` ist erweiterbar; spätere Arten (Startnummer, Runde, Korrektur) kommen als neue Werte hinzu.

### 6.2 Handy: Speicher und Sender

- **Speicher:** IndexedDB über die Bibliothek `idb` (ISC) **[V]**. Datenbank `runnersdesk-timing` mit den Stores
  `device` (Gerätekennung, nächste `seq`) und `events` (Ereignisse mit Status `saved` oder `confirmed`).
- **Tippen:** Der Knopf schreibt das Ereignis und wartet auf das Ende der Transaktion. Erst dann erscheint der Eintrag
  als „gespeichert“. Schlägt das Schreiben fehl, zeigt die Seite einen deutlichen Fehler.
- **Nicht gespeicherte Zeiten**, ergänzt am 25.12.2026: Scheitert das Schreiben oder öffnet sich die Datenbank nicht, behält die Seite die Zeit im Arbeitsspeicher und versucht es alle 2 Sekunden erneut, notfalls mit einer neuen Verbindung zur Datenbank. So lange stehen die Uhrzeiten unter dem Knopf, damit der Helfer sie notieren kann, und auch im Protokoll des Geräts. Vor dem Schließen der Seite fragt der Browser nach, sofern er das unterstützt.
- **Schreiben bis auf den Datenträger:** „Gespeichert“ erscheint erst, wenn der Browser die Zeit dauerhaft geschrieben hat (`durability: 'strict'`).
- **Sender:** schickt alle Ereignisse mit Status `saved` in aufsteigender `seq`, höchstens 100 pro Anfrage **[V]**.
  Auslöser: nach jedem Tipp, beim Ereignis `online`, bei `visibilitychange` und alle 5 Sekunden, solange etwas offen
  ist. Es läuft immer nur eine Anfrage gleichzeitig. Nach einem Fehler wartet der Sender länger (1, 2, 4 … bis 30 s).
- **Bestätigung:** Der Server antwortet mit den IDs, die er dauerhaft hat. Nur diese bekommen den Status `confirmed`.
  Eine verlorene Antwort führt zu einem erneuten Senden, das der Server ohne Doppelte beantwortet.
- **Abgelehnt:** Lehnt der Server ein Ereignis ab, bekommt es den Status `rejected` und wird nicht mehr gesendet, bleibt
  aber auf dem Handy. Die Seite zeigt deutlich „x Zeiten vom Laptop abgelehnt“. Abgelehnte zählen nicht als offen
  **[V, Entscheidung des Umsetzenden]**.
- **Anderer Verein oder Laptop:** Jede Zeit merkt sich, für welchen Server sie war; die Kennung steht in jeder Antwort ([ADR 0041](../adrs/0041-sicherung-als-gepruefte-kopie.md)). Verbindet sich das Handy mit einem anderen, bleiben offene Zeiten von vorher liegen, und das Handy fragt, ob sie zu diesem Lauf gehören **[E]**, 25.12.2026. Bei „Ja“ gehen sie hierher, etwa wenn ein Ersatz-Laptop übernommen hat. Bei „Nein“ werden sie übertragen, sobald das Handy wieder beim anderen ist. Gefragt wird je Tag, damit alte Zeiten eines anderen Laufs nicht mit heutigen vermischt werden, die vor dem Scannen entstanden sind **[E]**, 25.12.2026. Neue Zeiten warten nicht auf die Antwort. Nach einem „Nein“ steht oben, wie viele Zeiten auf einen anderen Laptop warten. Ob es ein anderer Server ist, erfährt das Handy nach jedem Verbinden zuerst durch eine leere Sendung.
- **Andere Protokollversion**, ergänzt am 29.12.2026: Beitreten und Sendungen nennen die Protokollversion des Handys, die Antworten die des Servers ([ADR 0018](../adrs/0018-android-paket-als-zusatz.md)). Bevor das Handy eine Antwort auswertet, vergleicht es beide. Passen sie nicht, ändert sich an den Zeiten nichts: Sie bleiben `saved` und gehen hinaus, sobald die Versionen passen. Unter dem Knopf steht, welche Seite ein Update braucht.
- **Persistenter Speicher:** Im sicheren Kontext ruft die App `navigator.storage.persist()` auf, damit der Browser die
  Daten nicht von selbst löscht. Das Ergebnis wird angezeigt.
- **Bestätigte Ereignisse bleiben auf dem Handy**, bis eine spätere Funktion sie aufräumt. Das Handy ist damit eine
  zweite Kopie.

### 6.3 Server: Speicherung und Schnittstellen

- **Tabelle** `TimingEvents` über EF Core mit SQLite, Datei `runnersdesk.db` im Datenverzeichnis **[V]**. Primärschlüssel
  `Id`, eindeutiger Index auf `(DeviceId, Seq)`. Schema über EF-Migrationen (Werkzeug `dotnet-ef` als lokales Tool,
  MIT), damit die Tabelle ohne Umbau weiterverwendet werden kann.
- **Nur anhängen:** Der Code bietet keine Änderungs- oder Löschoperation für Ereignisse.
- **`POST /api/timing/events`** nimmt eine Liste von Ereignissen. Für jedes gilt:
  - Neue `Id` → speichern.
  - `Id` schon vorhanden mit gleichem Inhalt → als gespeichert melden, nichts ändern.
  - `Id` vorhanden mit anderem Inhalt, oder `(DeviceId, Seq)` mit anderer `Id` → ablehnen, ins Protokoll schreiben,
    in der Antwort als abgelehnt melden. Das darf im Betrieb nicht vorkommen.
  - Ist nur die Nummer vergeben, nennt die Antwort die nächste freie (`nextSeq`), ergänzt am 25.12.2026. Das passiert, wenn der Speicher des Handys auf einen älteren Stand zurückfällt. Das Handy gibt der Zeit und allen späteren, die noch offen sind, dann neue Nummern und sendet sie erneut. Spätere Tipps derselben Sendung nimmt der Server so lange nicht an, denn die Nummer sagt, welcher von zwei Tipps der erste war. Das gilt nur für Handys, die in der Sendung `renumbers: true` mitschicken. Ältere Fassungen geben jede abgelehnte Zeit auf, deshalb speichert der Server bei ihnen alles, dessen Nummer frei ist.
  - Nennt die Sendung eine andere Protokollversion (`protocol`, ohne Angabe 1), antwortet der Server mit 409 und seiner Version und speichert nichts, ergänzt am 29.12.2026.
  - Die Antwort kommt erst, nachdem die Transaktion festgeschrieben ist.
  - Antwort: `{ stored: [ids], rejected: [{ id, reason, nextSeq }] }`.
- **`GET /api/timing/events`** liefert alle Ereignisse für die Live-Liste.
- **SignalR-Hub** `/hubs/timing`: Nach jedem Speichern sendet der Server die neu gespeicherten Ereignisse als
  `EventsStored` an alle verbundenen Laptop-Seiten.
- **`POST /api/clock`** für den Uhrabgleich (6.5).

### 6.4 Laptop: Live-Liste

- Die Verwaltung zeigt eine rohe Seite „Zeitnahme (Test)“: eine Tabelle mit Gerät (gekürzte Kennung), `seq`,
  Uhrzeit nach Uhrabgleich, Uhrzeit des Handys und Empfangszeit, neueste oben, dazu die Anzahl je Gerät.
- Umgerechnet wird nur am Server (C#). `GET /api/timing/events` liefert jeden Tipp mit der aktuell besten Zeit.
- `EventsStored` ist nur ein Signal: Die Seite lädt daraufhin die Liste neu, höchstens einmal pro Sekunde, ebenso beim
  Öffnen und nach jeder Wiederverbindung. Spätere Messungen verbessern so auch die Zeiten schon angezeigter Tipps, und
  verpasste Nachrichten brauchen keine eigene Logik **[V, Entscheidung des Umsetzenden]**. Für die Mengen eines kleinen
  Laufs reicht das; bei Bedarf kommt später eine Aktualisierung nur der geänderten Zeilen.
- `ClockSample`-Ereignisse erscheinen nicht in der Liste, aber als letzte Abweichung und Laufzeit je Gerät.

### 6.5 Uhrabgleich

- **Messung** **[V]**: Das Handy schickt `t0` (seine monotone Zeit). Der Server antwortet mit `t1` (Empfang) und `t2`
  (Antwort) in Serverzeit. Das Handy notiert `t3`. Abweichung `((t1 − t0) + (t2 − t3)) / 2`, Laufzeit
  `(t3 − t0) − (t2 − t1)`.
- **Zeitpunkte:** beim Start, alle 10 Sekunden, nach `visibilitychange` und `online`. Jede Messung wird als
  `ClockSample`-Ereignis gespeichert und wie ein Tipp übertragen. Ohne Netz gibt es keine Messung.
- **Zeitbasis:** `monoTs` beginnt nach jedem Laden der Seite neu. Deshalb trägt jedes Ereignis die `timeBase` des
  Seitenaufrufs. Die App beginnt außerdem eine neue Zeitbasis, wenn nach `visibilitychange` die monotone Uhr und die
  Wanduhr um mehr als 1 Sekunde auseinanderlaufen, etwa weil `performance.now()` im Ruhezustand stand, und misst dann
  sofort neu **[V, Entscheidung des Umsetzenden]**.
- **Jede Messung liefert zwei Abweichungen:** eine zur monotonen Uhr (`monoTs`) und eine zur Wanduhr (`wallTs`, das
  Handy notiert beim Messen beide).
- **Umrechnung am Server:**
  1. Gibt es Messungen derselben Zeitbasis, nimmt der Server unter den zeitlich nächsten (bis zu 5 vor und 5 nach dem
     Tipp) die mit der kleinsten Laufzeit und rechnet `monoTs + Abweichung` in Serverzeit um.
  2. Sonst, etwa bei einem Tipp ohne Netz direkt nach dem Neuladen, nimmt er die zeitlich nächste Messung des Geräts
     und rechnet über die Wanduhr: `wallTs + Abweichung zur Wanduhr`. Der Laptop markiert solche Zeiten als „ungenauer“.
     Stellt jemand die Handyuhr zwischen Messung und Tipp um, ist diese Zeit falsch; das ist der Preis dafür, dass keine
     Zeit ohne Wert bleibt.
  3. Gibt es noch gar keine Messung des Geräts, zeigt der Laptop „Uhr nicht abgeglichen“. Die Zeit wird berechnet,
     sobald eine Messung eintrifft.
  Die Umrechnung ist eine reine Funktion über die gespeicherten Ereignisse, also jederzeit neu berechenbar.
- **Uhr des Laptops**, ergänzt am 25.12.2026: Der Server zählt seine Zeit gleichmäßig weiter und nennt in jeder Antwort den Abschnitt (`serverBase`), zu dem sie gehört. Nach einem Sprung der Uhr oder einem Neustart beginnt ein neuer Abschnitt; die Umrechnung verbindet die Abschnitte über Handys, die auf beiden Seiten gemessen haben ([ADR 0044](../adrs/0044-uhr-des-servers-in-abschnitten.md)).
- **Drift** zwischen zwei Messungen wird im Durchstich nicht ausgeglichen. Lineare Interpolation (tech-analyse 3.4)
  kommt, sobald Messdaten zeigen, wie groß sie ist.
- **Bekanntes Risiko:** `performance.now()` kann im Ruhezustand des Geräts stehen bleiben **[ungeprüft]**. Die neue
  Zeitbasis oben fängt das ab. Der Handtest prüft einen Tipp nach gesperrtem Bildschirm und hält fest, ob die Uhr
  stand.

### 6.6 Service Worker

- Erzeugt mit `vite-plugin-pwa` (MIT) im Zeitnahme-Projekt, Bereich `/t/` **[V]**.
- Die App-Dateien (HTML, JS, CSS, Icon) liegen im Cache und werden beim Build mit Prüfsummen neu aufgelistet.
- Aufrufe unter `/api/` und `/hubs/` gehen nie in den Cache.
- **Update ohne Neuladen:** Eine neue Version wartet, bis die Seite das nächste Mal von selbst geöffnet wird. Die App
  lädt sich nie selbst neu. Die Seite zeigt nur „Neue Version beim nächsten Öffnen“.
- **Ohne Service Worker** (einfaches HTTP, ergänzt am 29.12.2026): Der Browser fragt bei jedem Öffnen nach der aktuellen Seite.
  Solange der Server nicht läuft, lässt sie sich deshalb nicht neu öffnen; eine offene Seite arbeitet weiter. Die Seite sagt deshalb, dass man sie ohne
  Verbindung nicht schließen oder neu laden soll.
- Im Vite-Entwicklungsserver ist der Service Worker aus; geprüft wird er gegen den gebauten Stand.

### 6.7 Tests

- **Vitest** (ADR 0028) für Handy-Code: Speicher und Sender mit `fake-indexeddb` (Apache-2.0) **[V]**, Rechnung des
  Uhrabgleichs, Verhalten bei verlorenen Antworten und Fehlern.
- **xUnit** (ADR 0027) für den Server: Idempotenz, Ablehnungen, Antwort erst nach dem Festschreiben, Umrechnung der
  Zeiten, SignalR-Nachricht nach dem Speichern.
- **Browsertests mit Playwright für .NET** **[E]** im neuen Projekt `tests/RunnersDesk.EndToEnd.Tests` mit xUnit v3 und
  AwesomeAssertions. Der Test startet den echten Server mit Kestrel auf einem freien Port und eigenem Datenverzeichnis.
  Fälle 1 bis 6 aus Abschnitt 2, mit:
  - Netz an und aus über `BrowserContext.SetOfflineAsync`.
  - verlorener Antwort durch Abfangen der Anfrage (Anfrage geht durch, Antwort wird verworfen).
  - Neustart des Servers mit demselben Datenverzeichnis.
  - zwei Browser-Kontexten als zwei Handys.
  - verstellter Handyuhr. Ob die Uhr-Funktion von Playwright auch `performance.timeOrigin` verschiebt, ist
    **[ungeprüft]**. Sonst verstellt ein Init-Skript des Tests `Date` und `performance.timeOrigin` im Browser. Ein
    Testschalter im Produktcode ist nicht gewollt.
  - Neuladen ohne Netz: Tipps danach bekommen eine neue Zeitbasis und am Laptop eine Zeit, nach der nächsten Messung
    eine genaue.
- Playwright lädt Chromium herunter. Das geschieht auf dem Rechner des Eigentümers erst nach Rückfrage, in der CI in
  einem eigenen Schritt. Die Wahl kommt als [ADR 0030](../adrs/0030-browsertests-mit-playwright.md) dazu.

### 6.8 Rohe Oberfläche am Handy

```
┌──────────────────────────────┐
│ RunnersDesk Zeitnahme (Test) │
│ ● Verbunden  · 0 offen       │
│ Uhr: +0,03 s (Laufzeit 12 ms)│
│                              │
│   ┌──────────────────────┐   │
│   │        ZEIT          │   │
│   └──────────────────────┘   │
│                              │
│ #12 14:03:21,4  übertragen   │
│ #11 14:03:18,9  gespeichert  │
│ …                            │
└──────────────────────────────┘
```

Anzeige von Verbindung, Zahl der offenen Ereignisse, Ergebnis des letzten Uhrabgleichs, ob der Speicher als
persistent gilt und ob der Service Worker aktiv ist. Die Wörter sind vorläufig.

## 7. Was bleibt und was wegfällt

| Bleibt | Fällt später weg |
|---|---|
| Ereignis-Format, IndexedDB-Speicher, Sender | Oberfläche am Handy |
| Tabelle, Speicherlogik und Schnittstelle am Server | Seite „Zeitnahme (Test)“ in der Verwaltung |
| Uhrabgleich und Umrechnung | Selbst erzeugte Gerätekennung ohne Freigabe |
| Service-Worker-Einrichtung | |
| Browsertests als Grundlage | Einzelne Testfälle, sobald es die echte Bedienung gibt |

## 8. Handtest mit dem Handy des Eigentümers

1. Laptop und Handy im selben WLAN, Server veröffentlicht (`dotnet publish`) und von dort gestartet, Edge-Einstellung
   für die Adresse des Laptops gesetzt. F5 taugt dafür nicht: Dort liefert der Vite-Entwicklungsserver die App ohne
   Service Worker aus, und das Datenverzeichnis ist ein anderes als beim veröffentlichten Server.
2. Zeitnahme öffnen, prüfen, dass Service Worker und persistenter Speicher aktiv sind.
3. Einige Zeiten tippen, Flugmodus an, weitere tippen, Seite neu laden, weiter tippen, Flugmodus aus. Am Laptop
   Anzahl und Reihenfolge prüfen.
4. Bildschirm sperren, nach einer Minute entsperren, tippen, Zeit am Laptop mit einer Uhr vergleichen.
5. Server stoppen, tippen, Server starten, Ankunft prüfen.

Das Ergebnis kommt mit Datum in tech-analyse 3.5.

## 9. Dem Umsetzenden überlassen

- Aufteilung in Klassen, Komponenten und Dateien, Namen der Endpunkte im Detail.
- Wie die Browsertests die gebauten Oberflächen bereitstellen (Veröffentlichen vor dem Test oder Web-Root auf die
  Build-Ausgabe zeigen).
- SQLite-Einstellungen (WAL, `synchronous`), solange die Antwort erst nach dem dauerhaften Festschreiben kommt.
- Genaue Wartezeiten und Batch-Größe, solange die Ziele erfüllt sind.
- Ob eine Protokollversion schon jetzt in der Anfrage steht (ADR 0018 sieht sie ab Stufe 1 vor). Seit dem 29.12.2026 steht sie darin (6.2, 6.3).
