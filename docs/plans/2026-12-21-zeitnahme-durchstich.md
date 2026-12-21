# Zeitnahme-Durchstich: Umsetzungsplan

> **Für ausführende Agenten:** Pflicht-Skill: superpowers:subagent-driven-development (empfohlen) oder
> superpowers:executing-plans. Schritte als Checkboxen (`- [ ]`).

**Ziel:** Zeiten vom Handy kommen trotz WLAN-Ausfall, Neuladen ohne Netz, Server-Neustart und falscher Handyuhr genau
einmal am Laptop an und erscheinen dort live.

**Architektur:** Das Handy speichert jedes Ereignis in IndexedDB und sendet Unbestätigtes per HTTP. Der Server speichert
nur anhängend und idempotent in SQLite (EF Core) und meldet Neues per SignalR an die Verwaltung. Die Umrechnung in
Serverzeit ist eine reine Funktion am Server.

**Technik:** .NET 10, EF Core 10 mit SQLite, SignalR; Vue 3.5, Vite 8, `idb`, `vite-plugin-pwa`; xUnit v3,
AwesomeAssertions, Vitest 4, `fake-indexeddb`, Playwright für .NET.

**Spec:** [docs/specs/2026-12-21-zeitnahme-durchstich-design.md](../specs/2026-12-21-zeitnahme-durchstich-design.md),
dazu ADR 0027 bis 0030.

## Globale Vorgaben

- Branch `feature/timing-spike`, PR gegen `dev`, Squash-Merge erst nach OK des Eigentümers.
- Bezeichner, Code-Kommentare und Commits englisch; Texte der Oberfläche deutsch mit Umlauten.
- Commits `[FEATURE]`, `[TEST]`, `[BUILD]`, `[CI]`, `[DOCS]` mit Trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
  Vor jedem Commit `git config --show-origin user.email`, vor jedem Push `git log --format='%h %an <%ae> | %cn <%ce>' @{u}..`.
- Nur OSI-Lizenzen: neue Pakete gegen `build/allowed-licenses.json` prüfen (CI macht das auch).
- Paketversionen zentral in `Directory.Packages.props`: `Microsoft.EntityFrameworkCore.Sqlite` 10.0.16,
  `Microsoft.EntityFrameworkCore.Design` 10.0.16, `Microsoft.AspNetCore.SignalR.Client` 10.0.16,
  `Microsoft.Playwright` 1.66.1; lokales Tool `dotnet-ef` 10.0.16 in `dotnet-tools.json`.
- npm: Timing `idb` ^8.0.4, `vite-plugin-pwa` ^2.0.0, dev `fake-indexeddb` ^6.2.9; Admin `@microsoft/signalr` ^10.0.11.
- `TreatWarningsAsErrors` gilt; Logausgaben über `[LoggerMessage]` (CA1848).
- Keine echten Läuferdaten. Zeit-Ereignisse enthalten keine Namen.
- Nach einem Branchwechsel mit anderer `package.json`: `npm ci` im betroffenen Projekt.
- Kein Testschalter im Produktcode.

## Review-Fokus

1. Zwei Tipps in derselben Millisekunde: beide gespeichert, verschiedene `seq`, keine Lücke (Task 4).
2. Server antwortet mit 500, mit kaputtem JSON oder gar nicht: Ereignisse bleiben `saved` und gehen später raus (Task 5).
3. Lange offline, über 100 offene Ereignisse: alle kommen in mehreren Anfragen in `seq`-Reihenfolge an (Task 5).
4. Ungültiges Ereignis in einer Anfrage (fehlende ID, `seq` < 1, unbekannter `type`): nur dieses wird abgelehnt, die
   übrigen gespeichert (Task 1).
5. Zwei Geräte mit gleichen `seq`-Werten: beide vollständig gespeichert (Task 1).

## Vertrag zwischen Handy und Server

Alle Zeiten in Millisekunden als Gleitkommazahl. Serverzeit = Unix-Millisekunden aus `TimeProvider.GetUtcNow()`.

```ts
type EventType = 'Tap' | 'ClockSample'
interface TimingEventDto {
  id: string; deviceId: string; timeBase: string   // UUIDs
  seq: number                                      // >= 1, per device
  type: EventType
  monoTs: number; wallTs: number
  payload: ClockSamplePayload | null               // ClockSample only
}
interface ClockSamplePayload { t0: number; t1: number; t2: number; t3: number; w0: number; w3: number }
// t0, t3: phone monotonic; t1, t2: server; w0, w3: phone Date.now() at t0 and t3.
// A ClockSample event has monoTs = t3 and wallTs = w3.

// POST /api/timing/events
interface UploadRequest { events: TimingEventDto[] }
interface UploadResponse { stored: string[]; rejected: { id: string; reason: string }[] }

// POST /api/clock
interface ClockRequest { t0: number }
interface ClockResponse { t0: number; t1: number; t2: number }

// GET /api/timing/events
type Precision = 'Exact' | 'Approximate' | 'Unsynced'
interface TapView { id: string; deviceId: string; seq: number; wallTs: number; receivedAt: number;
                    serverTime: number | null; precision: Precision }
interface DeviceView { deviceId: string; tapCount: number; lastOffsetMs: number | null; lastRttMs: number | null }
interface TimingOverview { taps: TapView[]; devices: DeviceView[] }   // taps newest first

// SignalR hub /hubs/timing, server -> client message "EventsStored" (argument: number of new events)
```

Gründe für `rejected.reason`: `invalid`, `conflict`.

## Dateien

| Datei | Aufgabe |
|---|---|
| `src/RunnersDesk.Server/Timing/TimingEvent.cs` | Entität und Enum `TimingEventType` |
| `src/RunnersDesk.Server/Timing/TimingDbContext.cs` | EF-Kontext, Index `(DeviceId, Seq)` eindeutig |
| `src/RunnersDesk.Server/Timing/EventStore.cs` | `AppendAsync`, `ListAsync`; nur anhängen |
| `src/RunnersDesk.Server/Timing/TimingEndpoints.cs` | `MapTiming()`: Endpunkte und Hub |
| `src/RunnersDesk.Server/Timing/ClockConversion.cs` | Reine Umrechnung Tipp → Serverzeit |
| `src/RunnersDesk.Server/Timing/TimingHub.cs` | Leerer Hub, nur Server → Client |
| `src/RunnersDesk.Server/Timing/TimingLog.cs` | `[LoggerMessage]` für Ablehnungen |
| `src/RunnersDesk.Server/Migrations/*` | Von `dotnet ef` erzeugt |
| `src/RunnersDesk.Timing/src/timing/ids.ts` | UUID v7 über `Date.now()` und `crypto.getRandomValues` |
| `src/RunnersDesk.Timing/src/timing/eventStore.ts` | IndexedDB-Speicher |
| `src/RunnersDesk.Timing/src/timing/sender.ts` | Postausgang mit Wiederholung |
| `src/RunnersDesk.Timing/src/timing/clock.ts` | Zeitbasis, Messung, Messplan |
| `src/RunnersDesk.Timing/src/App.vue` | Rohe Oberfläche |
| `src/RunnersDesk.Admin/src/TimingLive.vue` | Rohe Live-Liste |
| `tests/RunnersDesk.EndToEnd.Tests/*` | Browsertests |

## Task 1: Server speichert Ereignisse idempotent

**Dateien:** Server `Timing/TimingEvent.cs`, `Timing/TimingDbContext.cs`, `Timing/EventStore.cs`,
`Timing/TimingEndpoints.cs`, `Timing/TimingLog.cs`, `Migrations/*`, `Program.cs`, csproj, `Directory.Packages.props`,
`dotnet-tools.json`. Tests: `tests/RunnersDesk.Server.Tests/Timing/UploadEndpointTests.cs`, `ServerFactory.cs`.

**Schnittstellen:**
- Erzeugt: `sealed class TimingEvent { Guid Id; Guid DeviceId; Guid TimeBase; long Seq; TimingEventType Type;
  double MonoTs; double WallTs; string? Payload /* JSON */; double ReceivedAt; }`. IDs kommen vom Handy (UUID v7);
  der Server erzeugt selbst keine Ereignis-IDs. Abfragen ordnen nach `ReceivedAt`, `DeviceId`, `Seq`, nie nach `Id`.
  `enum TimingEventType { Tap, ClockSample }`.
- Erzeugt: `EventStore.AppendAsync(IReadOnlyList<TimingEventDto>, CancellationToken) -> Task<UploadResult>`,
  `EventStore.ListAsync(CancellationToken) -> Task<IReadOnlyList<TimingEvent>>`.
- Erzeugt: `ServerFactory(string? dataDirectory = null)`; ist ein Verzeichnis übergeben, löscht `Dispose` es nicht.

- [ ] **Schritt 1:** Pakete und lokales Tool `dotnet-ef` eintragen (Versionen siehe Vorgaben). Lizenzen prüfen.
- [ ] **Schritt 2: Fehlschlagende Tests schreiben** in `UploadEndpointTests` (HTTP gegen `ServerFactory`):
  - `Upload_NewEvents_StoresThemAndReportsTheirIds`: 2 Taps → `stored` enthält beide IDs, `GET` liefert 2 Taps.
  - `Upload_SameBatchTwice_StoresEachEventOnce`: zweiter Aufruf → `stored` wieder beide IDs, `GET` weiter 2.
  - `Upload_SameIdWithOtherContent_RejectsAsConflict`: gleiche `id`, anderes `monoTs` → `rejected` `[{id, "conflict"}]`,
    Original unverändert.
  - `Upload_SameDeviceAndSeqWithOtherId_RejectsAsConflict`.
  - `Upload_InvalidEvent_RejectsOnlyThatEvent`: ein Ereignis mit `seq = 0`, eines mit `type = "Foo"`, ein gültiges →
    zwei `invalid`, das gültige gespeichert (Review-Fokus 4).
  - `Upload_TwoDevicesWithSameSeq_StoresBoth` (Review-Fokus 5).
  - `Upload_ThenRestart_EventsSurvive`: zwei `ServerFactory` nacheinander mit demselben Verzeichnis.
  - `Upload_SetsReceivedAtFromServerClock`: `FakeTimeProvider` über `ConfigureTestServices` (Paket
    `Microsoft.Extensions.TimeProvider.Testing` 10.x, MIT, falls nötig) → `receivedAt` gleich der gesetzten Zeit.
- [ ] **Schritt 3:** `dotnet test --solution RunnersDesk.slnx` → neue Tests rot (404).
- [ ] **Schritt 4: Umsetzen.** `TimingDbContext` mit Datei `runnersdesk.db` im Datenverzeichnis; beim Start
  `Database.MigrateAsync()`. Erste Migration `AddTimingEvents` mit `dotnet ef migrations add`. `AppendAsync` prüft
  alle Ereignisse, lädt vorhandene IDs und `(DeviceId, Seq)` in einer Abfrage, speichert alle neuen in einer
  Transaktion und gibt erst danach zurück. Gleich heißt: alle Felder außer `ReceivedAt` gleich. Ablehnungen über
  `TimingLog` protokollieren. `TimeProvider.System` als Singleton registrieren.
- [ ] **Schritt 5:** Tests grün, Build ohne Warnungen.
- [ ] **Schritt 6:** Commit `[FEATURE] Store timing events append-only and idempotent`.

## Task 2: Uhrabgleich und Umrechnung am Server

**Dateien:** `Timing/ClockConversion.cs`, `Timing/TimingEndpoints.cs`. Tests:
`tests/RunnersDesk.Server.Tests/Timing/ClockConversionTests.cs`, `ClockEndpointTests.cs`.

**Schnittstellen:**
- Erzeugt: `static class ClockConversion` mit
  `IReadOnlyList<TapView> Convert(IReadOnlyList<TimingEvent> events)` und
  `IReadOnlyList<DeviceView> Devices(IReadOnlyList<TimingEvent> events)`.
- Erzeugt: `POST /api/clock`, `GET /api/timing/events` liefert jetzt `TimingOverview`.

Formeln aus der Spec 6.5: Abweichung `((t1 − t0) + (t2 − t3)) / 2`, Laufzeit `(t3 − t0) − (t2 − t1)`, Abweichung zur
Wanduhr `((t1 − w0) + (t2 − w3)) / 2`.

- [ ] **Schritt 1: Fehlschlagende Tests** in `ClockConversionTests`:
  - `Offset_And_RoundTrip_FollowNtpFormula`: t0=1000, t1=6010, t2=6012, t3=1030 → Abweichung 4996, Laufzeit 28.
  - `Tap_WithSampleOfSameTimeBase_IsExact`: Messung mit Abweichung 5000, Tipp `monoTs` 2000 → `serverTime` 7000,
    `Exact`.
  - `Tap_PicksSampleWithLowestRoundTripAmongNearest`: drei Messungen derselben Zeitbasis, die mit kleinster Laufzeit
    entscheidet.
  - `Tap_IgnoresSamplesBeyondFiveOnEachSide`: 7 Messungen davor, die beste ist die siebte → wird nicht genommen.
  - `Tap_IgnoresSamplesOfOtherTimeBase_FallsBackToWallClock`: Messung nur in anderer Zeitbasis, Abweichung zur Wanduhr
    300, Tipp `wallTs` 50 000 → `serverTime` 50 300, `Approximate`.
  - `Tap_WithoutAnySampleOfDevice_IsUnsynced`: `serverTime` null, `Unsynced`.
  - `Tap_UsesOnlySamplesOfItsOwnDevice`.
  - `Devices_CountTapsAndShowLastSample`.
- [ ] **Schritt 2:** `ClockEndpointTests.Clock_ReturnsServerTimes`: mit `FakeTimeProvider` → `t0` unverändert, `t1`,
  `t2` gleich der gesetzten Zeit.
- [ ] **Schritt 3:** Tests rot.
- [ ] **Schritt 4: Umsetzen.** `ClockConversion` liest Messungen aus `Payload`. „Nächste“ heißt nach `|monoTs|`-Abstand
  innerhalb der Zeitbasis (bis zu 5 mit kleinerem, 5 mit größerem `monoTs`), beim Rückfall nach `|wallTs|`-Abstand
  über alle Zeitbasen des Geräts.
- [ ] **Schritt 5:** Tests grün.
- [ ] **Schritt 6:** Commit `[FEATURE] Sync phone clocks and convert taps to server time`.

## Task 3: SignalR meldet neue Ereignisse

**Dateien:** `Timing/TimingHub.cs`, `Timing/TimingEndpoints.cs`. Test:
`tests/RunnersDesk.Server.Tests/Timing/TimingHubTests.cs` (Paket `Microsoft.AspNetCore.SignalR.Client`).

**Schnittstellen:** Erzeugt Hub `/hubs/timing`, Nachricht `EventsStored(int count)` nach jedem Upload mit mindestens
einem neuen Ereignis.

- [ ] **Schritt 1: Fehlschlagende Tests:**
  - `Upload_WithNewEvents_NotifiesConnectedClients`: Hub-Verbindung über `factory.Server.CreateHandler()`, Upload von 2
    → Nachricht mit 2 innerhalb von 5 s.
  - `Upload_OnlyDuplicates_SendsNoNotification`: nach 1 s keine Nachricht.
- [ ] **Schritt 2:** Tests rot.
- [ ] **Schritt 3:** Umsetzen über `IHubContext<TimingHub>` nach dem Festschreiben.
- [ ] **Schritt 4:** Tests grün.
- [ ] **Schritt 5:** Commit `[FEATURE] Notify the admin interface when timing events are stored`.

## Task 4: Speicher auf dem Handy

**Dateien:** Timing `src/timing/ids.ts`, `src/timing/eventStore.ts`, Tests daneben als `*.spec.ts`, `package.json`.

**Schnittstellen:**
- Erzeugt: `newUuid(): string`.
- Erzeugt: `type EventStatus = 'saved' | 'confirmed' | 'rejected'`,
  `interface StoredEvent extends TimingEventDto { status: EventStatus }`,
  `openEventStore(name = 'runnersdesk-timing'): Promise<EventStore>` mit
  `deviceId: string`,
  `record(e: { type: EventType; timeBase: string; monoTs: number; wallTs: number; payload: ClockSamplePayload | null }): Promise<StoredEvent>`,
  `pending(limit: number): Promise<StoredEvent[]>` (Status `saved`, nach `seq` aufsteigend),
  `markConfirmed(ids: string[]): Promise<void>`, `markRejected(ids: string[]): Promise<void>`,
  `list(): Promise<StoredEvent[]>` (neueste zuerst), `counts(): Promise<{ saved: number; confirmed: number; rejected: number }>`.
- `TimingEventDto`, `EventType`, `ClockSamplePayload` in `src/timing/contract.ts` wie im Vertrag oben.

- [ ] **Schritt 1:** Pakete installieren, `fake-indexeddb/auto` per `setupFiles` in `vite.config.ts` für Tests laden.
- [ ] **Schritt 2: Fehlschlagende Tests:**
  - `newUuid` liefert Version 7 im Format `/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/`,
    die ersten 12 Hex-Ziffern sind `Date.now()` (mit `vi.setSystemTime` fest gesetzt), 1000 Aufrufe in derselben
    Millisekunde ohne Doppelte. Keine Logik darf nach der ID sortieren (Spec 6.1).
  - `deviceId` bleibt nach erneutem Öffnen derselben Datenbank gleich.
  - `record` vergibt `seq` 1, 2, 3; zwei gleichzeitige `record` (`Promise.all`) → `seq` 1 und 2 (Review-Fokus 1).
  - Ereignisse überstehen Schließen und erneutes Öffnen.
  - `pending(2)` liefert die zwei ältesten `saved`; nach `markConfirmed` nicht mehr; nach `markRejected` nicht mehr und
    in `counts().rejected`.
- [ ] **Schritt 3:** Tests rot.
- [ ] **Schritt 4: Umsetzen** mit `idb`: Stores `device` (Schlüssel `'self'`, Felder `deviceId`, `nextSeq`) und
  `events` (Schlüssel `id`, Index `seq`, Index `status`). `record` liest und erhöht `nextSeq` und schreibt das Ereignis
  in **einer** `readwrite`-Transaktion und löst erst nach `tx.done` auf.
- [ ] **Schritt 5:** Tests grün, `npm run build` grün.
- [ ] **Schritt 6:** Commit `[FEATURE] Keep timing events on the phone in IndexedDB`.

## Task 5: Postausgang auf dem Handy

**Dateien:** Timing `src/timing/sender.ts`, `src/timing/sender.spec.ts`.

**Schnittstellen:**
- Verbraucht: `EventStore` aus Task 4.
- Erzeugt: `createSender(options: { store: EventStore; fetch?: typeof fetch; onChange?: () => void }): Sender` mit
  `trigger(): void`, `stop(): void`, `readonly lastError: string | null`.
- Werte aus der Spec: höchstens 100 pro Anfrage, Abfrage alle 5 s solange etwas offen ist, Wartezeit nach Fehler 1, 2,
  4, 8, 16, 30, 30 … s, nur eine Anfrage gleichzeitig.

- [ ] **Schritt 1: Fehlschlagende Tests** (Vitest, Fake-Timer, `fetch` als Stub):
  - Nach `trigger` gehen alle offenen in einer Anfrage raus; danach `counts().saved` 0.
  - Antwort verloren (Stub wirft nach dem Speichern am „Server“) → beim nächsten Versuch dieselben IDs erneut, danach
    bestätigt.
  - 500, kaputtes JSON und Netzwerkfehler → Ereignisse bleiben `saved`, nächster Versuch nach 1 s, dann 2 s
    (Review-Fokus 2).
  - 250 offene → drei Anfragen mit 100, 100, 50 in `seq`-Reihenfolge (Review-Fokus 3).
  - `rejected` in der Antwort → `markRejected`, beim nächsten Versuch nicht mehr dabei.
  - Zweites `trigger` während einer laufenden Anfrage startet keine zweite.
  - Nach `stop` keine weiteren Anfragen.
- [ ] **Schritt 2:** Tests rot.
- [ ] **Schritt 3:** Umsetzen. Auslöser `online` und `visibilitychange` hängt `App.vue` in Task 7 an `trigger`.
- [ ] **Schritt 4:** Tests grün.
- [ ] **Schritt 5:** Commit `[FEATURE] Send unconfirmed timing events until the laptop confirms them`.

## Task 6: Uhrabgleich und Zeitbasis auf dem Handy

**Dateien:** Timing `src/timing/clock.ts`, `src/timing/clock.spec.ts`.

**Schnittstellen:**
- Erzeugt: `monoNow(): number` (`performance.timeOrigin + performance.now()`),
  `createTimeBase(): TimeBase` mit `readonly id: string` und `checkJump(): boolean` (neue `id`, wenn sich seit dem
  letzten Aufruf monotone Uhr und `Date.now()` um mehr als 1000 ms unterschiedlich bewegt haben),
  `measure(fetch?: typeof fetch): Promise<ClockSamplePayload>`,
  `createClockSampler(options: { store: EventStore; timeBase: TimeBase; sender: Sender; fetch?: typeof fetch }): ClockSampler`
  mit `sampleNow(): Promise<void>`, `stop(): void`, `readonly last: { offsetMs: number; rttMs: number } | null`.
- Werte: Messung beim Start, alle 10 s, nach `visibilitychange` und `online`.

- [ ] **Schritt 1: Fehlschlagende Tests:**
  - `measure` schickt `t0` und liefert `t0..t3`, `w0`, `w3` (Stub-Server antwortet mit festen `t1`, `t2`).
  - `sampleNow` speichert ein `ClockSample` mit `monoTs = t3`, `wallTs = w3`, der aktuellen `timeBase` und ruft
    `sender.trigger()`.
  - Netzwerkfehler → kein Ereignis, kein Fehler nach außen.
  - `checkJump` mit Fake-Uhren: monotone Uhr +2000, Wanduhr +2000 → `false`; monotone +0, Wanduhr +60 000 → `true` und
    neue `id`.
  - Zeitplan: nach 10 s Fake-Zeit eine weitere Messung.
- [ ] **Schritt 2:** Tests rot.
- [ ] **Schritt 3:** Umsetzen.
- [ ] **Schritt 4:** Tests grün.
- [ ] **Schritt 5:** Commit `[FEATURE] Measure the phone clock against the laptop and detect stopped clocks`.

## Task 7: Rohe Zeitnahme-Oberfläche mit Service Worker

**Dateien:** Timing `src/App.vue`, `src/App.spec.ts`, `vite.config.ts`, `src/main.ts`.

**Schnittstellen:** Verbraucht Task 4 bis 6. Oberfläche wie Spec 6.8. Wörter fest: Knopf „Zeit“, Status
„gespeichert“, „übertragen“, „abgelehnt“, Kopf „Verbunden“ / „Keine Verbindung“, „x offen“, „x Zeiten vom Laptop
abgelehnt“, „Uhr: +0,03 s (Laufzeit 12 ms)“, „Uhr nicht abgeglichen“, „Speicher dauerhaft“ / „Speicher nicht
dauerhaft“, „Offline-Start bereit“ / „Offline-Start nicht verfügbar“, „Neue Version beim nächsten Öffnen“,
Fehler „Zeit konnte nicht gespeichert werden“.

- [ ] **Schritt 1: Fehlschlagende Tests** (Vue Test Utils, `fake-indexeddb`, `fetch`-Stub):
  - Klick auf „Zeit“ → Eintrag `#1` mit „gespeichert“; nach Bestätigung des Stubs „übertragen“.
  - Server nicht erreichbar → „Keine Verbindung“ und „1 offen“.
  - Abgelehntes Ereignis → „1 Zeiten vom Laptop abgelehnt“.
  - Die bestehenden Tests der Statusseite in `App.spec.ts` anpassen oder entfernen, weil die Statusanzeige in der
    neuen Oberfläche aufgeht; die Wiederholung bleibt über den Sender abgedeckt.
- [ ] **Schritt 2:** Tests rot.
- [ ] **Schritt 3: Umsetzen.** `vite-plugin-pwa` mit `registerType: 'prompt'`, `scope` und `base` `/t/`,
  `workbox.navigateFallback` `/t/index.html`, `navigateFallbackDenylist` für `/api/` und `/hubs/`,
  `devOptions.enabled: false`. Bei `onNeedRefresh` nur den Hinweis zeigen, nie `updateSW` aufrufen.
  `navigator.storage.persist()` nur, wenn `isSecureContext`. `checkJump` bei `visibilitychange` vor `sampleNow`.
- [ ] **Schritt 4:** Tests grün, `npm run build` erzeugt `dist/t/sw.js`.
- [ ] **Schritt 5:** Commit `[FEATURE] Raw timing screen that works offline after the first visit`.

## Task 8: Rohe Live-Liste in der Verwaltung

**Dateien:** Admin `src/TimingLive.vue`, `src/TimingLive.spec.ts`, `src/App.vue`, `package.json`.

**Schnittstellen:** Verbraucht `GET /api/timing/events` und Hub `EventsStored`. Überschrift „Zeitnahme (Test)“,
Spalten „Gerät“, „Nr.“, „Zeit“, „Handyuhr“, „Empfangen“; Hinweise „ungenauer“ bei `Approximate`, „Uhr nicht
abgeglichen“ bei `Unsynced`. Gerät als erste 8 Zeichen der Kennung. Zeiten als `HH:MM:SS,s`.

- [ ] **Schritt 1: Fehlschlagende Tests** (Hub über eine eingeschleuste Verbindungsfabrik als Prop, ohne echten Server):
  - Lädt beim Öffnen und zeigt Taps neueste zuerst.
  - `EventsStored` → lädt neu; drei Nachrichten innerhalb von 1 s → höchstens ein weiteres Laden in dieser Sekunde
    (Fake-Timer).
  - Nach Wiederverbindung (`onreconnected`) → lädt neu.
  - `Approximate` und `Unsynced` zeigen die Hinweise.
- [ ] **Schritt 2:** Tests rot.
- [ ] **Schritt 3:** Umsetzen mit `@microsoft/signalr`, `withAutomaticReconnect` mit Wiederholung ohne Ende
  (eigene `nextRetryDelayInMilliseconds`, höchstens 5 s). Statusseite bleibt oben, Live-Liste darunter.
- [ ] **Schritt 4:** Tests grün, `npm run build` grün.
- [ ] **Schritt 5:** Commit `[FEATURE] Live list of timing events on the laptop`.

## Task 9: Browsertests für die sechs Fälle

**Dateien:** `tests/RunnersDesk.EndToEnd.Tests/*`, `RunnersDesk.slnx`, `.github/workflows/ci.yml`, README.

**Schnittstellen:** Erzeugt `RunningServer : IAsyncDisposable` mit `RunningServer.StartAsync(string dataDirectory)`,
`Uri BaseAddress`, `StopAsync()`; Server über `WebApplicationFactory<Program>` mit `UseKestrel(0)` (.NET 10).

- [ ] **Schritt 1: Eigentümer fragen**, bevor Chromium heruntergeladen wird
  (`pwsh tests/RunnersDesk.EndToEnd.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`, rund 150 MB im
  Benutzerprofil, kein Autostart, kein Dienst). Ohne OK hier anhalten.
- [ ] **Schritt 2:** Projekt anlegen (xUnit v3, AwesomeAssertions, `Microsoft.Playwright`), in `RunnersDesk.slnx`
  unter `/tests/`. Prüfen, dass `RunningServer` `/t/` und `/t/sw.js` aus dem Build ausliefert; falls nicht, Web-Root
  auf die Build-Ausgabe zeigen lassen (Spec 9).
- [ ] **Schritt 3: Tests schreiben** (je Fall ein Test, gegen den fertigen Stand; rot nur, wenn etwas fehlt):
  - `Tap_WhileOffline_IsSavedAndArrivesLater` (Fall 1 und 2): Seite laden, warten bis „Offline-Start bereit“,
    `SetOfflineAsync(true)`, 3× „Zeit“ → 3× „gespeichert“, online → am Server genau 3 Taps.
  - `LostResponse_DoesNotDuplicate` (Fall 2): `RouteAsync` auf `/api/timing/events` lässt die erste Anfrage durch
    (`route.FetchAsync`) und bricht dann ab (`route.AbortAsync`) → am Ende genau 1 Tap am Server.
  - `Reload_WhileOffline_ShowsTimesAndTakesMore` (Fall 3): offline neu laden → alte Einträge sichtbar, weiterer Tipp
    gespeichert, nach online 2 Taps mit verschiedener `timeBase`.
  - `ServerRestart_LosesNothing` (Fall 4): Server stoppen, 2 Tipps, Server mit gleichem Verzeichnis und gleichem Port
    starten → 2 Taps am Server; die Admin-Seite zeigt sie ohne Neuladen.
  - `TwoPhones_AreStoredSeparately` (Fall 5): zwei `BrowserContext`, je 3 Tipps → 6 Taps, 2 Geräte mit je 3.
  - `WrongPhoneClock_IsCorrected` (Fall 6): Init-Skript verschiebt `Date.now` und `performance.timeOrigin` um
    +7000 ms; Tipp → `serverTime` innerhalb ±250 ms der Serverzeit beim Tipp, `Exact`.
- [ ] **Schritt 4:** `dotnet test --solution RunnersDesk.slnx` zweimal hintereinander grün.
- [ ] **Schritt 5: CI:** vor „Test“ `pwsh tests/RunnersDesk.EndToEnd.Tests/bin/Release/net10.0/playwright.ps1 install --with-deps chromium`.
  README: Browsertests und einmaliger Browser-Download.
- [ ] **Schritt 6:** Commit `[TEST] Browser tests for offline taps, reloads, restarts, two phones and clock skew`.

## Task 10: Handtest und Abschluss

- [ ] **Schritt 1:** Eigentümer führt den Handtest aus Spec 8 durch; Ergebnisse festhalten.
- [ ] **Schritt 2:** Ergebnis mit Datum in `docs/tech-analyse.md` 3.5 und 3.4 (stand `performance.now()` im
  Ruhezustand?). Commit `[DOCS] Record the hand test of the timing spike`.
- [ ] **Schritt 3:** PR gegen `dev`, Titel und Text über den ganzen Branch, englisch. Merge erst nach OK.
