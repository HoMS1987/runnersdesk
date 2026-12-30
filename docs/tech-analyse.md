# Technische Analyse: RunnersDesk

Stand: 18.12.2026, ergänzt um die Handtests vom 21.12.2026 und die Rückmeldung beim Tippen vom 22.12.2026. Abschnitt 4 (Altersklassen) ist auf dem Stand vom 30.12.2026. Ursprünglich reine Recherche.

Kennzeichnung im Text:

- **[belegt]** – durch eine verlinkte Quelle gestützt (Herstellerdoku, Regelwerk, Spezifikation)
- **[Einschätzung]** – eigene Bewertung oder Schlussfolgerung, nicht durch Test oder Quelle geprüft
- **[ungeprüft]** – Annahme oder Erinnerung, die vor einer Entscheidung verifiziert werden muss

Grundlage sind `docs/anforderungen.md`, `docs/marktanalyse.md` und `docs/feature-ideen.md` im Repository.


## Auf einen Blick

- Empfohlen wurde .NET 10 mit ASP.NET Core, SQLite und einer Vite-Oberfläche im selben Prozess; Go war die zweite Wahl
  (Abschnitt 1, Tabelle in Abschnitt 0).
- Statt einer Desktop-Hülle startet ein lokaler Server mit dem normalen Browser; Windows zuerst, macOS nur notarisiert,
  Linux als Archiv oder Docker (Abschnitt 2).
- Über einfaches HTTP im WLAN gibt es im Browser keinen Offline-Start, keinen dauerhaften Speicher und kein Wach-Halten
  des Bildschirms; das haben die Handtests vom 21.12.2026 bestätigt (Abschnitt 3).
- Die Zeiten liegen als unveränderliche Ereignisse auf dem Handy, der Server speichert sie genau einmal, und der
  Uhrabgleich rechnet sie geräteübergreifend richtig um (Abschnitte 3.4 und 3.5).
- Die Android-App schließt die Lücke für Android: Offline-Start ohne Flag und Zertifikat, Bildschirm bleibt an,
  Rückmeldung per Vibration.
- Offen bleibt die wichtigste Frage für die Zeitnahme: wie iPhones und Handys ohne App eine sichere Verbindung zum
  Laptop bekommen.
- Altersklassen sind konfigurierbare Standards. Mitgeliefert werden vier Vorlagen: DLV, Swiss Athletics, WMA und neutrale
  Zehn-Jahres-Klassen (Abschnitt 4.4.2). Urkunden sind ein Hintergrund mit platzierten Feldern (Abschnitt 5).
- Risiken und die Fragen, die inzwischen als ADR entschieden sind, stehen in Abschnitt 7.

## 0. Kurzfassung der Empfehlungen

| Thema | Empfehlung | Status |
|---|---|---|
| Stack | **.NET 10 (ASP.NET Core) + SQLite + SPA (Vite, z. B. Vue oder React) als statische Dateien im selben Prozess**; Go als ernsthafte Alternative | Einschätzung |
| Desktop | **Kein Wrapper.** Lokaler Server + Standardbrowser, gestartet über ein kleines Start-/Tray-Programm. Wrapper bringt keinen Vorteil, weil die Handys ohnehin per HTTP auf den Laptop zugreifen | Einschätzung |
| Zeitnahme-Handys | **Stufe 1: Web-App über `http://<LAN-IP>` ohne Service Worker**, Puffer in IndexedDB/localStorage, Append-only-Ereignisse, Zeitabgleich per Ping. HTTPS-Varianten und nativer Wrapper (Capacitor) erst bei Bedarf | Einschätzung, Randbedingungen belegt |
| Altersklassen | Konfigurierbare „Altersklassen-Standards“ mit Stichtagsregel (Kalenderjahr vs. Wettkampftag), DLO 2026 als Vorlage | DLO-Regeln belegt |
| Urkunden | **Hintergrund-PDF/-Bild + platzierte Felder** (Drag & Drop im Browser), gerendert mit PDFsharp (MIT). Ergebnislisten aus Code-Vorlagen (Typst oder QuestPDF/MigraDoc) | Einschätzung, Lizenzen belegt |


## 1. Stack-Optionen

### 1.1 Bewertungskriterien und Ergebnis

Legende: ++ sehr gut · + gut · o neutral · – schwach · –– problematisch. Alle Noten sind **[Einschätzung]**, gestützt auf die Fakten in 1.2.

| Kriterium | (a) .NET 10 | (b) Go | (c) TypeScript (Node/Bun) | (d) Kotlin/Ktor (JVM) | (e) Rust (Axum + Typst) |
|---|---|---|---|---|---|
| Ein Download für Win/Linux/macOS inkl. arm64 | + (self-contained, single-file) | ++ (statisches Binary, triviales Cross-Compile) | o (Bun `--compile` cross-platform, groß) | – (JRE via jlink/jpackage, groß) | ++ |
| Docker-Größe | + (~40 MB möglich) | ++ | – | – | ++ |
| SQLite-Reife | ++ (Microsoft.Data.Sqlite, EF Core) | + (modernc/ncruces cgo-frei, langsamer beim Schreiben) | o (`node:sqlite` erst „Release candidate“, Bun eingebaut) | + (JDBC) | + (rusqlite/sqlx) |
| PDF-Qualität | + (QuestPDF, PDFsharp/MigraDoc, Typst als Sidecar) | o (schwach nativ; Typst als Sidecar) | o (pdfmake; Chromium/Puppeteer schwer) | + (PDFBox, OpenPDF) | ++ (Typst als Bibliothek) |
| i18n | + | o | ++ (Front- und Backend gleich) | + | o |
| Testbarkeit | ++ (xUnit, WebApplicationFactory, Testcontainers) | + | + | + | + |
| Lernkurve für C#-Entwickler | ++ | o | + (TypeScript ähnelt C#) | o | –– |
| Langfristige Wartung | ++ (LTS-Zyklus, Microsoft) | ++ (Go-1-Kompatibilität) | o (schnelle Ökosystem-Wechsel) | + | + |
| Lizenzrisiken | o (QuestPDF nicht OSI) | + | + | + | + |

### 1.2 Fakten je Option

**(a) .NET 10 / ASP.NET Core**

- .NET 10 ist LTS mit Support bis 14.11.2028; .NET 11 (STS) erschien am 10.11.2026 und endet laut Microsoft ebenfalls am 14.11.2028 **[belegt]** ([.NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)). STS und LTS laufen damit praktisch gleich lange aus; Upgrades im Zweijahrestakt einplanen.
- Container: Microsofts Größenbericht (noch .NET 8) nennt für eine self-contained, getrimmte App auf dem *chiseled runtime-deps*-Image 39,3 MB, mit Native AOT 27,7 MB (unkomprimiert) **[belegt]** ([dotnet-docker sample image size report](https://github.com/dotnet/dotnet-docker/blob/main/documentation/sample-image-size-report.md)). Für Globalisierung (ICU, Zeitzonen) braucht es die *chiseled-extra*-Variante **[belegt]** ([.NET container images](https://learn.microsoft.com/dotnet/core/docker/container-images)) – relevant für deutsche Sortierung und Datumsformate.
- EF Core + Native AOT ist laut Microsoft „highly experimental, not yet suited for production“ **[belegt]** ([EF Core NativeAOT](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries)). Folge: **self-contained + ReadyToRun/Trimming statt AOT**, oder Dapper statt EF Core, falls AOT gewünscht wird **[Einschätzung]**.
- Größe eines self-contained Single-File-Desktop-Downloads: grob 40–80 MB je Plattform **[ungeprüft]**.
- Frontend: Blazor wäre für einen C#-Entwickler naheliegend. Für die Handy-Zeitnahme (kleine, robuste Seite, Offline-Puffer, schnelle Ladezeit über WLAN) ist eine leichte SPA (Vue/Svelte/React) mit Vite sinnvoller als Blazor WebAssembly (mehrere MB Runtime-Download) oder Blazor Server (braucht dauerhafte SignalR-Verbindung, offline unbrauchbar) **[Einschätzung]**.

**(b) Go + SQLite + eingebettete SPA**

- Cgo-freie SQLite-Treiber (`modernc.org/sqlite`, `ncruces/go-sqlite3`) erlauben Cross-Compile ohne C-Toolchain; beim Schreiben sind sie in Benchmarks 2–4× langsamer als der cgo-Treiber `mattn`, beim Lesen nahe dran **[belegt]** ([cvilsmeier/go-sqlite-bench](https://github.com/cvilsmeier/go-sqlite-bench)). Für 180 Teilnehmende irrelevant **[Einschätzung]**.
- PDF ist die Schwachstelle; realistisch: Typst-Binary als Sidecar aufrufen **[Einschätzung]**.
- Erwähnenswert: **PocketBase** (Go, SQLite, Single Binary, Admin-UI, Realtime) könnte als Basis dienen **[ungeprüft: Lizenz, Eignung]**.

**(c) TypeScript Full Stack**

- `node:sqlite` hat auch in Node-28-Nightlies noch Stabilitätsstufe 1.2 „Release candidate“ **[belegt]** ([Node.js sqlite docs](https://beta.docs.nodejs.org/sqlite)).
- Bun kompiliert Single-File-Executables für Linux/macOS/Windows auf x64 und arm64 übers Kreuz; Größe je nach Version 50–90 MB, getrimmt deutlich weniger **[belegt]** ([Bun executables](https://bun.com/docs/compiler/executables), [Bun size](https://bun.com/docs/compiler/size)).
- Vorteil: eine Sprache für Server, Admin-Oberfläche und Zeitnahme-App, inklusive gemeinsamer Validierungs- und Altersklassenlogik **[Einschätzung]**.
- Nachteil: Abhängigkeitswechsel und Breaking Changes im npm-Ökosystem erhöhen den Wartungsaufwand über viele Jahre **[Einschätzung]**.

**(d) Kotlin/Ktor (wie Ready2Race)**

- Ready2Race nutzt Ktor 3.1, Netty, PostgreSQL, jOOQ, Flyway, PDFBox, Java 17 und im Frontend React 18, MUI, TanStack Router, Vite, i18next **[belegt]** ([backend/build.gradle.kts](https://raw.githubusercontent.com/lambda9-gmbh/ready2race/main/backend/build.gradle.kts), [frontend/package.json](https://raw.githubusercontent.com/lambda9-gmbh/ready2race/main/frontend/package.json)).
- Ready2Race ist auf PostgreSQL ausgelegt, also nicht „ein Programm auf dem Laptop“. Für eine lokale Einzelplatz-Variante müsste man eine JRE mitliefern (jlink/jpackage) – deutlich größer und träger als .NET oder Go **[Einschätzung]**.
- Code-Übernahme aus Ready2Race würde wegen GPL-3.0 das eigene Projekt GPL-pflichtig machen **[belegt Lizenz, Folgerung Einschätzung]**.

**(e) Rust (Axum + SQLite + Typst als Bibliothek, optional Tauri)**

- Typst ist Apache-2.0 und als Rust-Crate einbettbar **[belegt]** ([typst/typst](https://github.com/typst/typst), [typst-pdf auf docs.rs](https://docs.rs/crate/typst-pdf/0.15.1/source/README.md)).
- Technisch die „sauberste“ Single-Binary-Lösung mit erstklassigem PDF-Satz, aber für einen C#/PHP-Entwickler die steilste Lernkurve **[Einschätzung]**.

### 1.3 Empfehlung

**.NET 10 + ASP.NET Core Minimal APIs + SQLite (EF Core oder Dapper) + Vite-SPA als statische Dateien** **[Einschätzung]**.

Begründung:

1. Die schwierigen Teile des Produkts liegen **nicht** in der Sprache, sondern in Offline-Zeitnahme, Datenmodell (Altersklassen, Cup) und PDF. Hier bringt die vorhandene C#-Erfahrung den größten Hebel.
2. .NET erfüllt alle harten Randbedingungen: self-contained für win-x64/win-arm64/osx-arm64/osx-x64/linux-x64/linux-arm64, Multi-Arch-Docker, reifes SQLite.
3. Gute PDF-Optionen im eigenen Ökosystem (PDFsharp/MigraDoc MIT, QuestPDF) plus Typst als Sidecar-Option.
4. Testinfrastruktur (xUnit, `WebApplicationFactory`, Playwright für E2E) ist ausgereift.

**Zweite Wahl: Go**, falls kleinste Binaries und triviale Builds wichtiger sind als Einarbeitungszeit. **Gegen Kotlin** spricht die JVM-Distribution, **gegen Rust** die Lernkurve.

Wichtig unabhängig vom Stack: Die **Zeitnahme-Oberfläche als eigene, minimale Web-App** bauen (wenige KB JS, kein großes UI-Framework nötig), getrennt vom Verwaltungs-Frontend.


## 2. Desktop-Auslieferung

### 2.1 Varianten

| Variante | Vorteile | Nachteile |
|---|---|---|
| **Lokaler Server + Standardbrowser** (Start-Exe öffnet `http://localhost:port`) | Einfachste Architektur; gleiche Oberfläche wie im Server-Betrieb; Handys greifen ohnehin per HTTP zu | Wirkt weniger wie „ein Programm“; Port-Konflikte und Browserwahl möglich |
| **Tauri** (Rust-Hülle, System-WebView, Server als Sidecar) | Kleines Bundle, Installer, Auto-Update | Zweite Toolchain (Rust); Server muss als Sidecar mitlaufen und beim Beenden mit gestoppt werden **[belegt: Sidecar-Mechanik]** ([Tauri Sidecar](https://v2.tauri.app/develop/sidecar)) |
| **Electron** | Ausgereift, einheitliche Chromium-Engine | +100 MB, Node-Abhängigkeit, eigener Sicherheitsaufwand **[Einschätzung]** |
| **Photino.NET** (C#, System-WebView) | Passt zu .NET | Upstream-Pflegestatus unklar, Weiterentwicklung in Forks (PhotinoX, InfiniFrame) **[belegt]** ([PhotinoX auf NuGet](https://packages.nuget.org/packages/PhotinoX)) |
| **Wails** (Go) | Passt zu Go | v3 laut offiziellem Changelog noch Beta, v2 im Wartungsmodus **[belegt]** ([Wails Changelog](https://docs-preview.wails.io/changelog/)) |

### 2.2 Code-Signing – das eigentliche Hindernis für Ehrenamtliche

Ein Wrapper löst das Signierproblem **nicht**; es betrifft jede ausführbare Datei.

- **Windows:** Ohne Signatur warnt SmartScreen **[belegt]** ([Tauri Windows Signing](https://v2.tauri.app/distribute/sign/windows/)).
  - *Azure Artifact Signing* (früher Trusted Signing): ca. 10 $/Monat; laut Microsoft für Organisationen in USA, Kanada, EU, UK, für **Einzelpersonen aber nur USA/Kanada** **[belegt]** ([Microsoft code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)). Ein Einzelentwickler in Deutschland bräuchte also eine Organisation (z. B. den Verein oder eine eigene Firma) **[Einschätzung]**.
  - *SignPath Foundation*: kostenlos für Open-Source-Projekte mit OSI-Lizenz, öffentlichem Repo, automatisiertem Build **und ohne proprietäre Komponenten**; Herausgeber im Zertifikat ist dann „SignPath Foundation“ **[belegt]** ([SignPath Foundation](https://signpath.org/), [SignPath OSS](https://about.signpath.io/product/open-source)). → **QuestPDF (Community License, nicht OSI) könnte das ausschließen** **[Einschätzung]**.
  - OV-Zertifikat einer CA: ca. 300–500 $/Jahr **[belegt, Sekundärquelle]**.
- **macOS:** Notarisierung verlangt Apple-Developer-Mitgliedschaft (99 $/Jahr) **[belegt]** ([Tauri macOS Signing](https://v2.tauri.app/distribute/sign/macos/)). Seit macOS Sequoia gibt es kein Rechtsklick-„Öffnen“ mehr für unsignierte Apps; Nutzer müssen über *Systemeinstellungen → Datenschutz & Sicherheit → Dennoch öffnen* plus Admin-Passwort **[belegt]** ([Apple Developer News](https://developer.apple.com/news/?id=saqachfa)). Für Ehrenamtliche praktisch ein Ausschlusskriterium **[Einschätzung]**.
- **Firewall:** Ein Server, der auf dem LAN lauscht, löst unter Windows (Defender-Firewall) und macOS eine Freigabe-Abfrage aus **[ungeprüft, aus Erfahrung]**. Beim „Wie entsperre ich das?“ am Zielstrich scheitern Helfer leicht → im Installer die Firewall-Regel setzen (Windows) und im Start-Assistenten erklären.

### 2.3 Empfehlung

1. **Windows zuerst** (realistisch das häufigste Vereinsgerät **[Einschätzung]**): signierter Installer (Inno Setup oder MSIX) mit self-contained Server, Startmenü-Eintrag, Tray-Symbol „Server läuft – Browser öffnen – QR-Code für Handys – Beenden“, Firewall-Regel im Installer.
2. **macOS**: nur notarisiert ausliefern (99 $/Jahr), sonst ist der Support-Aufwand zu hoch.
3. **Linux**: Tarball/AppImage oder einfach Docker.
4. Kein Electron/Tauri in Stufe 1. Ein Wrapper kann später kommen, wenn Feedback zeigt, dass das Browserfenster verwirrt.
5. **Datensicherung** gehört in die Start-Oberfläche: SQLite-Datei mit einem Klick auf USB-Stick kopieren (SQLite `VACUUM INTO` oder Backup-API) **[Einschätzung]**.


## 3. Offline-Zeitnahme mit Smartphones im lokalen Netz

### 3.1 Das Secure-Context-Problem (belegt)

- Service Worker dürfen nur in sicheren Kontexten registriert werden: HTTPS oder Loopback (`localhost`, `127.0.0.1`). `http://192.168.x.x` ist **kein** sicherer Kontext **[belegt]** ([MDN Secure Contexts](https://developer.mozilla.org/docs/Web/Security/Secure_Contexts), [web.dev: When to use local HTTPS](https://web.dev/articles/when-to-use-local-https)).
- Nur in sicheren Kontexten verfügbar u. a.: Service Worker, **Screen Wake Lock**, Web Crypto (`crypto.subtle`), `navigator.storage` (also auch `persist()`), Notifications, **`getUserMedia()` (Kamera)** **[belegt]** ([MDN: Features restricted to secure contexts](https://developer.mozilla.org/en-US/docs/Web/Security/Secure_Contexts/features_restricted_to_secure_contexts)). Nach meinem Kenntnisstand auch `crypto.randomUUID()` **[ungeprüft]**; `crypto.getRandomValues()` funktioniert auch über HTTP.
- **IndexedDB und localStorage sind nicht eingeschränkt** und funktionieren über HTTP **[Einschätzung auf Basis MDN, die sie nicht aufführt]**.

Folgen für die Zeitnahme über `http://<LAN-IP>`:

| Funktion | Über HTTP | Ausweg |
|---|---|---|
| Daten lokal puffern | ✅ IndexedDB/localStorage | – |
| Seite neu laden ohne Server | ❌ (kein Service Worker) | Seite nie neu laden müssen; Hinweis „Tab offen lassen“ |
| Bildschirm wach halten | ❌ (kein Wake Lock) | Helfer stellen Display-Timeout hoch. Der Trick mit stumm laufendem Video hilft nicht **[getestet 21.12.2026: Edge auf Android, Safari auf iOS; Wake Lock und Video, Bildschirm ging jeweils aus]** |
| Startnummer per Kamera scannen | ❌ | Ziffernblock; Kamera nur in nativer App oder über HTTPS |
| Speicher als „persistent“ markieren | ❌ | Daten früh synchronisieren; iOS kann Websitedaten löschen **[ungeprüft]** |
| Installation als PWA | ❌ | Lesezeichen/„Zum Home-Bildschirm“ als einfache Verknüpfung |

### 3.2 Lösungswege im Vergleich

| Weg | Wie | Vorteile | Nachteile |
|---|---|---|---|
| **A. HTTP ohne Service Worker** | Handy öffnet `http://192.168.x.y:port` per QR-Code | Null Einrichtung, keine Zertifikate, keine App-Stores | Kein Wake Lock, keine Kamera, Reload ohne Server unmöglich |
| **B. Eigene CA pro Installation** (mkcert-Prinzip) | Laptop erzeugt Root-CA, Handys installieren sie | Volles HTTPS offline | iOS: Profil installieren **und** unter *Allgemein → Info → Zertifikatsvertrauenseinstellungen* volles Vertrauen aktivieren **[belegt]** ([Apple Support 102390](https://support.apple.com/102390)); mit iOS-18-Fehlern berichtet **[belegt]** ([Apple Forum](https://developer.apple.com/forums/thread/764673)). Für fremde Helfer-Handys unzumutbar und sicherheitlich fragwürdig (Root-CA auf Privatgeräten) **[Einschätzung]** |
| **C. Öffentliches Wildcard-Zertifikat pro Installation** (Plex-Modell) | Zentraler Dienst stellt für jede Installation `*.<hash>.domain.tld` aus; DNS löst `192-168-1-10.<hash>.domain.tld` auf die LAN-IP auf | Echtes HTTPS, volle PWA | Plex betreibt das mit DigiCert **[belegt]** ([Filippo Valsorda über Plex](https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/)). Braucht: eigenen Dienst (Betrieb, Kosten), DNS-Auflösung **mit Internet** am Handy, Router-„DNS-Rebind-Schutz“ kann blockieren **[belegt]** ([Plex Support](https://support.plex.tv/articles/206225077-how-to-use-secure-server-connections/)); Erneuerung alle 64 Tage ab 02/2027 und 45 Tage ab 02/2028 bei Let's Encrypt **[belegt]** ([Let's Encrypt: From 90 to 45](https://letsencrypt.org/2025/12/02/from-90-to-45.html)); Ausstellungslimits pro Domain **[ungeprüft]** |
| **D. Gemeinsames Wildcard-Zertifikat** (sslip.io/local-ip.sh) | Ein Zertifikat für `*.local-ip.sh`, privater Schlüssel in jeder Installation | Einfach | **Nicht tragfähig:** Der private Schlüssel wäre öffentlich; damit kann jeder jeden Server dieser Domain imitieren **[belegt]** ([local-ip.sh](https://github.com/m5r/local-ip.sh)) und die CA müsste das Zertifikat bei Bekanntwerden widerrufen **[Einschätzung]** |
| **E. Öffentliche HTTPS-Seite + Zugriff auf LAN-IP** | App liegt auf `https://app.example`, ruft `http://192.168…` auf | PWA vom Internet, Daten lokal | Chrome ≥ 142 erlaubt das mit Berechtigungsabfrage „Local Network Access“ und Mixed-Content-Ausnahme **[belegt]** ([Chrome LNA](https://developer.chrome.com/blog/local-network-access)); **Safari/iOS nicht belegt** → für gemischte Helfer-Handys unbrauchbar **[Einschätzung]** |
| **F. Native Hülle (Capacitor o. ä.)** | Web-Code im App-Paket, spricht HTTP ins LAN | Assets offline im Paket, Wake Lock, Kamera, Hintergrundspeicher | Store-Konten (Apple 99 $/Jahr, Google einmalig **[ungeprüft: 25 $]**), Review-Prozess, Installation auf Helfer-Handys nötig; iOS verlangt `NSLocalNetworkUsageDescription` + Berechtigungsabfrage, ATS-Ausnahme `NSAllowsLocalNetworking`; Fehlerberichte „Local network prohibited“ unter iOS 18 **[belegt]** ([Apple Forum](https://developer.apple.com/forums/thread/788044)) |

**Empfehlung [Einschätzung]:**

1. **Stufe 1: Weg A.** Die Zeitnahme-Seite wird so gebaut, dass sie den Ausfall von Server und WLAN überlebt, solange der Tab offen bleibt. Der Laptop selbst bleibt immer eine vollwertige Zeitnahme-Station (Tastatur), damit es eine Rückfallebene ohne Handys gibt.
2. **Im Server-Betrieb** (echte Domain, echtes HTTPS) ist die Zeitnahme automatisch eine vollwertige PWA mit Service Worker, Wake Lock und Kamera – sofern am Ziel Mobilfunk verfügbar ist.
3. **Weg F (Capacitor)** erst, wenn Praxistests zeigen, dass Wake Lock oder Kamera fehlen. Gleicher Web-Code, daher kein Verlust.
4. **Weg C** nur, wenn das Projekt ohnehin einen zentralen Dienst betreibt (Cup-Server in Stufe 2). Dann ist es ein Zusatzmerkmal, kein Fundament.

**Bildschirm wach halten: Auswege nach dem Test vom 21.12.2026.** Zertifikate im lokalen Netz regelt
[ADR 0007](adrs/0007-https-im-lokalen-netz.md). Über HTTP im WLAN hielt weder Wake Lock noch stummes
Video den Bildschirm an (Edge auf Android, Safari auf iOS). Recherche zu Auswegen, Stand 21.12.2026:

| Ausweg | Android | iOS | Bewertung |
|---|---|---|---|
| Automatische Sperre von Hand auf „Nie“ bzw. längste Zeit | teils | geht | Ein Handgriff, funktioniert überall; Helfer müssen es danach zurückstellen **[Einschätzung]**. Android bietet nicht immer „Nie“: auf dem Handy des Eigentümers höchstens 1 Stunde **[getestet 21.12.2026]**, bei anderen Herstellern teils weniger **[ungeprüft]**. iOS bietet bis 5 Minuten und „Nie“; im Stromsparmodus fest 30 Sekunden **[ungeprüft, Kenntnisstand]**. Verwaltete Diensthandys sind oft auf wenige Minuten begrenzt, der CIS-Benchmark empfiehlt höchstens 2 Minuten **[belegt]** ([Tenable/CIS](https://tenable.com/audits/items/CIS_Apple_iOS_14_and_iPadOS_14_Institutionally_Owned_L1_v1.0.0-AirWatch.audit:37b03124f16bf85755019b823e9c0258), [Apple: Geräteverwaltung](https://support.apple.com/guide/deployment/dep4d6a472a)). Jeder Tipp startet die Zeit neu |
| Android-Entwickleroption „Aktiv lassen“ (Bildschirm bleibt beim Laden an) | geht | – | Mit Powerbank am Handy bleibt der Bildschirm an; Entwickleroptionen müssen erst freigeschaltet werden **[ungeprüft]** |
| Browser-Einstellung `…://flags/#unsafely-treat-insecure-origin-as-secure` mit der Adresse des Laptops | geht | gibt es nicht | Die Einstellung existiert in Chromium **[belegt]** ([Chromium](https://www.chromium.org/Home/chromium-security/deprecating-powerful-features-on-insecure-origins/)). Mit Edge auf Android hält Wake Lock damit den Bildschirm an **[getestet 21.12.2026]**. Eine Webseite kann die Einstellung nicht selbst setzen; die App kann nur anleiten und die Adresse zum Kopieren anbieten **[Einschätzung]**. Pro Gerät einzurichten und an die Adresse gebunden, für Ehrenamtliche kaum zumutbar |
| Geführter Zugriff (iOS) mit eigener Einstellung „Automatische Sperre“ | – | geht | Dort lässt sich die automatische Sperre auf „Nie“ stellen **[getestet 21.12.2026]**; hält zugleich Safari im Vordergrund. Ob die normale Sperrzeit nach dem Beenden wieder gilt, ist **[ungeprüft]** ([Apple Community](https://discussions.apple.com/thread/8565372)) |
| Eigene Android-App als APK ohne Store (Weg F) | geht | – | Beschlossen als Zusatz nach dem ersten Feldtest ([ADR 0018](adrs/0018-android-paket-als-zusatz.md)), als Prototyp vorgezogen. **Gelöst für Android:** Die App hält den Bildschirm an, solange sie im Vordergrund ist **[getestet 21.12.2026]**. Der Eigentümer ist seit 22.12.2026 bei Google verifiziert, `com.runnersdesk` ist registriert. Installation braucht „unbekannte Quellen“; seit 30.09.2026 verlangen zertifizierte Geräte in vier Ländern verifizierte Entwickler, weltweit folgt das; für nicht verifizierte Apps gibt es einen einmaligen „erweiterten Ablauf“ mit 24 Stunden Wartezeit **[belegt durch Fachpresse]** ([9to5Google](https://9to5google.com/2026/08/18/google-gradually-rolling-out-androids-advanced-sideloading-ahead-of-developer-verification/), [Android Authority](https://www.androidauthority.com/google-android-advanced-flow-sideloading-rollout-begins-3700073/)) |
| iOS-App ohne App Store | – | kaum | Außerhalb des Stores nur TestFlight, Ad-hoc (registrierte Geräte) oder in der EU Webvertrieb für zugelassene Entwickler mit Notarisierung; alles mit Apple-Entwicklerkonto **[belegt]** ([Apple: Apps in der EU](https://developer.apple.com/support/apps-in-the-eu/), [Apple Support](https://support.apple.com/en-us/117767)). Für fremde Helfer-Handys nicht praktikabel **[Einschätzung]** |
| HTTPS im Server-Betrieb | geht | geht | Wake Lock im sicheren Kontext, braucht Internet am Ziel; Wake Lock in Safari ab iOS 16.4 im Browser-Tab, in Web-Apps vom Home-Bildschirm erst ab iOS 18.4 **[belegt]**, siehe [https-im-lokalen-netz.md](https-im-lokalen-netz.md) |

### 3.3 Netzwerk am Zielstrich und Discovery

- Optionen: Laptop als Hotspot, Handy-Hotspot eines Helfers oder vorhandenes Vereins-WLAN. Ergänzt am 19.12.2026: ein eigener kleiner Router ist die empfohlene Lösung. Der Windows-Hotspot teilt eine bestehende Verbindung ([Microsoft](https://support.microsoft.com/en-us/windows/use-your-windows-pc-as-a-mobile-hotspot-c89b0fad-72d5-41e8-f7ea-406ad9036b85)) und startet ohne sie oft nicht ([uGetFix](https://ugetfix.com/fix/how-to-fix-we-cant-setup-mobile-hotspot-error-in-windows/)). Nachtrag 23.12.2026: Per Programm gestartet, lief er auf einem Surface Pro 7 auch ohne Verbindung ([https-im-lokalen-netz.md](https-im-lokalen-netz.md), Abschnitt „Hotspot und Router“). Eine Alternative ist Wi-Fi Direct im Legacy Mode ([Microsoft](https://learn.microsoft.com/en-us/uwp/api/windows.devices.wifidirect.wifidirectlegacysettings)), **[ungetestet]**. Ob Handy-Hotspots die Kommunikation zwischen Clients erlauben (Client-Isolation), ist **[ungeprüft]** und sollte früh auf echter Hardware getestet werden.
- **QR-Code-Beitritt:** Laptop zeigt QR mit `http://<IP>:<Port>/t/<Einladungstoken>`. Die Kamera-App des Handys liest den Code (kein Secure Context nötig, weil die System-Kamera scannt). Token bindet Gerät an Veranstaltung und Rolle (Zeit tippen, Startnummern erfassen, Runden zählen).
- Mehrere Netzwerkschnittstellen am Laptop: alle IPv4-Adressen anzeigen und die wahrscheinlich richtige vorauswählen **[Einschätzung]**.

### 3.4 Zeitstempel und Uhrabgleich

Fakten:

- `performance.now()` ist monoton und von Änderungen der Systemuhr unabhängig **[belegt]** ([W3C High Resolution Time](https://www.w3.org/TR/hr-time-3/)). Webscorer rät, den automatischen Uhrzeitabgleich der Geräte während des Rennens abzuschalten, weil sich sonst die Rennuhr verschiebt **[belegt]** ([Webscorer Blog](https://webscorer.com/blog/post/2013/10/20/TURN-OFF-AUTOMATIC-SYSTEM-TIME-SYNC-WHEN-TIMING-A-RACE)) – genau dieses Problem vermeidet ein monotoner Zeitgeber.
- NTP-artiger Abgleich per Ping-Pong mit vier Zeitstempeln, Median/Filter über viele Proben; Asymmetrie im Netz lässt sich nicht herausmitteln **[belegt]** ([@ircam/sync](https://www.npmjs.com/package/@ircam/sync), [arXiv 2011.06713](https://arxiv.org/pdf/2011.06713.pdf)).

Vorschlag **[Einschätzung]**:

1. Jeder Tipp speichert `deviceId`, laufende `seq`, `performance.timeOrigin + performance.now()` (monotone Gerätezeit) und `Date.now()` (nur zur Information).
2. Das Gerät misst regelmäßig (z. B. alle 10 s und nach `visibilitychange`) den Offset zum Server: Probe mit kleinster Laufzeit aus den letzten N Messungen. Jede Messung wird **als Ereignis mitgespeichert**, damit der Server Zeitstempel auch nachträglich umrechnen kann, wenn das Gerät eine Zeit lang offline war (Drift lineare Interpolation zwischen zwei Messungen).
3. Der Server ist die Referenzuhr; der **Startschuss** ist ebenfalls nur ein Ereignis (vom Laptop oder einem Handy). Netto-/Bruttozeit = Zielzeit − Startereignis der Distanz/Welle.
4. Erwartbare Genauigkeit im WLAN: deutlich unter 100 ms **[Einschätzung, ungeprüft]**; bei Handzeitnahme ist die Reaktionszeit des Menschen ohnehin der größere Fehler. Anzeige auf ganze Sekunden; Straßenlauf: Aufrunden auf die volle Sekunde, geprüft in [handzeitnahme.md](handzeitnahme.md).
5. Risiko: `performance.now()` kann bei Gerätesleep stehen bleiben (nicht spezifikationsgarantiert, dass es weiterläuft) **[ungeprüft]** → nach jedem `visibilitychange` neu abgleichen und Zeitsprünge zwischen monotoner und Wanduhr erkennen.

**Handtest am 21.12.2026** (Durchstich, siehe [Spec](specs/2026-12-21-zeitnahme-durchstich-design.md)):

- Ein Android-Handy mit Edge und ein iPhone mit Safari, Bildschirm eine Minute gesperrt, danach getippt. Beide
  Zeiten kamen stimmig an.
- Beide Handys tippten gleichzeitig: Nach der Umrechnung zeigten beide 18:20:02,3, obwohl die Uhr des
  Android-Handys 0,7 s vorging. Die Umrechnung über den Uhrabgleich funktioniert also geräteübergreifend.
- Ob `performance.now()` während der Sperre stehen bleibt, zeigt der Test nicht direkt. Eine Abweichung danach war
  nicht zu sehen.

### 3.5 Offline-Puffer, Synchronisation, Konflikte

**Append-only-Ereignisprotokoll [Einschätzung]:**

```
TimingEvent {
  id           : UUID (auf dem Gerät erzeugt, via getRandomValues)
  eventId      : Veranstaltung
  deviceId     : Gerät
  seq          : fortlaufend je Gerät (Lückenerkennung)
  type         : Tap | Bib | BibAtTap | LapTap | StartSignal | ClockSample | Void | Correct
  payload      : z. B. { bib: 123 } oder { refId: <id>, reason }
  monoTs       : Gerätezeit monoton (ms)
  wallTs       : Gerätezeit Wanduhr (Info)
  receivedAt   : vom Server gesetzt
}
```

- Gerät hält alle Ereignisse in IndexedDB, sendet in Batches, bis der Server die höchste `seq` bestätigt. Server speichert idempotent nach `id`. Damit sind Wiederholungen und Doppel-Uploads harmlos.
- **Keine Updates, keine Deletes.** Korrekturen sind eigene Ereignisse (`Void`, `Correct`), die auf ältere verweisen. Echte Schreibkonflikte gibt es dadurch nicht, nur **fachliche Widersprüche** (dieselbe Startnummer zweimal im Ziel, Anzahl Zeiten ≠ Anzahl Startnummern). Diese landen in einer Prüfliste am Laptop.
- Ergebnisse sind eine **Projektion** über das Protokoll und lassen sich jederzeit neu berechnen – auch nachträglich mit korrigierten Uhr-Offsets.
- **Zwei-Personen-Verfahren** (Zeiten-Tipper + Startnummern-Erfasser): Zuordnung über Reihenfolge, mit Werkzeug zum Einfügen/Entfernen von Lücken. Webscorer macht es genauso („Bib sync“, auf zwei Geräte begrenzt, Anzahl Zeitstempel muss gleich der Anzahl Startnummern sein) **[belegt]** ([Webscorer Bib Sync](https://www.webscorer.com/blog/post/how-to-setup-timing-mode-bib-sync)).
- **Stundenlauf:** Rundentaps je Startnummer (`LapTap`), Ende der Stunde als Ereignis, Reststrecke der letzten Runde manuell erfassen (Markierung durch Streckenposten) **[Einschätzung]**.

**Handtest am 21.12.2026** (Durchstich, Server als fertiges Paket auf dem Laptop, Handys im selben WLAN):

| Gerät | Offline-Start | Speicher dauerhaft | Ohne WLAN tippen, danach senden |
|---|---|---|---|
| Android, Edge mit Flag für die Laptop-Adresse | ja | erst, nachdem die Seite als Lesezeichen gespeichert war | ja, auch mit Neuladen ohne WLAN |
| Android, Edge ohne Flag | nein | nein | ja, solange die Seite offen bleibt |
| iPhone, Safari | nein | nein, auch mit Lesezeichen | ja, solange die Seite offen bleibt |

- Ohne WLAN, aber mit mobilen Daten hält sich das Handy für online; die Anfragen an den Laptop laufen ins Leere.
  Auch dann kamen alle Zeiten nach dem Wiedereinschalten genau einmal und in der richtigen Reihenfolge an.
- Server gestoppt, auf beiden Handys getippt, Server neu gestartet: Alles kam an, die Liste am Laptop zeigte die
  Zeiten ohne Neuladen.
- Ohne sichere Verbindung (Flag oder HTTPS) gibt es keinen Offline-Start und keinen dauerhaften Speicher. Ein
  versehentliches Neuladen ohne Netz verliert dann zwar keine gespeicherte Zeit, aber die Seite lädt nicht mehr, bis
  das WLAN wieder da ist. Für iPhones gibt es kein Flag; dort hilft nur HTTPS (siehe 3.1, 3.2).
- Gefunden und behoben: Die Live-Liste zeigte den Anfang der Gerätekennung. Bei UUID v7 ist das ein Zeitstempel,
  zwei Handys sahen dadurch fast gleich aus (01a29992 und 01a29997). Jetzt steht dort das zufällige Ende.
- Gefunden und behoben: Wurde der Server aus einem anderen Ordner gestartet, lieferte er keine Seiten aus.
- Ein Tipp auf dem Android-Handy fehlte am Laptop. Er stand auch nicht in der Liste auf dem Handy, der Knopf hatte
  also nicht ausgelöst. Eine gespeicherte Zeit ging nicht verloren.

Folgerungen **[Einschätzung]**:

- Die Zeitnahme sollte anzeigen, wenn der Speicher nicht dauerhaft ist, und dazu raten, die Seite als Lesezeichen
  zu speichern.
- Der Knopf „Zeit“ braucht eine deutliche Rückmeldung (z. B. Aufleuchten oder Vibration), damit ein nicht erkannter
  Druck auffällt. Umgesetzt am 22.12.2026: Nach dem Speichern vibriert das Handy kurz und der Knopf leuchtet grün
  auf, eine nicht gespeicherte Zeit vibriert zweimal lang. In der App über `@capacitor/haptics`, im Browser über
  `navigator.vibrate`; Safari auf dem iPhone vibriert nicht, dort bleibt das Aufleuchten.
- Wie iPhones und Handys ohne Flag eine sichere Verbindung zum Laptop bekommen, ist die wichtigste offene Frage für
  die Zeitnahme.

**Handtest der Android-App am 21.12.2026** (Prototyp mit Capacitor, APK mit Testsignatur aus der CI, Server als
fertiges Paket auf dem Laptop, siehe [Spec](specs/2026-12-21-android-prototyp-design.md)):

| Gerät | Offline-Start | Speicher dauerhaft | Ohne WLAN tippen, danach senden |
|---|---|---|---|
| Android, App | ja, auch nach Schließen der App ohne WLAN | Anzeige „nicht dauerhaft“, siehe unten | ja, alle Zeiten kamen an |

- Nach der Eingabe der Server-Adresse kamen alle Zeiten am Laptop an.
- WLAN aus, App geschlossen und neu geöffnet: Sie startete, zeigte alle Zeiten und speicherte neue. Nach dem
  Einschalten des WLANs kamen alle zwischengespeicherten Zeiten an.
- Das WebView der App lehnt die Anfrage nach dauerhaftem Speicher immer ab (laut einer älteren Chromium-Diskussion
  unterstützt es sie nicht **[nicht für heute bestätigt]**). Die Daten liegen im Speicher der App, den nur
  „Speicher löschen“ oder eine Deinstallation entfernt **[Einschätzung]**. Die App zeigt deshalb seit 21.12.2026
  „Speicher in der App“.
- Das Handy sperrte den Bildschirm nach 15 s. Die App hält ihn seit 21.12.2026 an, solange sie im Vordergrund ist.

Folgerungen **[Einschätzung]**:

- Die App löst die Lücke aus dem Browsertest für Android: Offline-Start ohne Flag und ohne Zertifikat.
- Vor echten Vereinstests sollten die Zeiten in der App zusätzlich in einer Datei auf dem Handy liegen (z. B. SQLite
  über ein Capacitor-Plugin), damit nichts vom Speicher des WebViews abhängt.

### 3.6 Wie machen es Webscorer, RaceSplitter, RaceClocker?

| Produkt | Vorgehen | Quelle |
|---|---|---|
| Webscorer | Native App; interne Geräteuhr als Referenz; Uhren mehrerer Geräte werden durch gleichzeitiges Drücken von „Start Race“ synchronisiert (1 s Versatz egal, weil für alle gleich); danach zeitet jedes Gerät unabhängig, ohne Internet; Zusammenführung später. Master/Helper-Modus für volle Ziele (kostenpflichtig, Sync per Bluetooth bzw. über Webscorer). Bib-Sync auf 2 Geräte begrenzt | [Webscorer Multi-Device](https://www.webscorer.com/blog/post/HOW-TO-TIME-A-RACE-WITH-SPLITS-WITH-MULTIPLE-DEVICES), [Bib Sync](https://www.webscorer.com/blog/post/how-to-setup-timing-mode-bib-sync), [Master/Helper](https://www.webscorer.com/blog/post/HOW-TO-USE-MASTER-HELPER-TIMING-MODE) **[belegt über Suchauszüge; Seiten selbst blockierten den Abruf]** |
| RaceSplitter | iOS-App; mehrere Geräte nur für **verschiedene** Messpunkte, kein gemeinsames Ziel auf mehreren Geräten | [RaceSplitter Help](https://support.racesplitter.com/multiple-devices) **[belegt über Suchauszug]** |
| RaceClocker | Reine Web-App im Browser; bei Verbindungsverlust Zeitstempel im Speicher, Upload bei Wiederverbindung; Daten gehen verloren, wenn Browser schließt oder Akku leer ist (laut eigenem Newsletter, Verbesserung angekündigt) | [RaceClocker News 18](https://raceclocker.substack.com/p/raceclocker-news-18) **[belegt, Stand unklar]** |

Folgerung **[Einschätzung]**: Keine der drei Lösungen bietet „mehrere Browser-Handys im lokalen Netz ohne Internet mit gemeinsamem Ziel“. Das bestätigt die Lücke aus `feature-ideen.md` (Idee 2). RaceClockers Schwäche (Datenverlust bei geschlossenem Tab) lässt sich mit IndexedDB-Puffer vermeiden.


## 4. Altersklassen-Standards

### 4.1 Deutschland – DLV, Deutsche Leichtathletik-Ordnung (DLO)

Quelle: [DLO, Stand 25.07.2026](https://www.leichtathletik.de/fileadmin/user_upload/006_Wir-im-DLV/03_Struktur/DLV_Satzung_Ordnungen/Deutsche_Leichtathletik-Ordnung.pdf) **[belegt, aus dem PDF gelesen]**.

- **§ 3 Stichtagsregel:** „Der Übergang von einer Altersklasse zur nächsten vollzieht sich immer mit Beginn des Kalenderjahres, in dem das Lebensjahr vollendet wird, das die Altersklasse bestimmt.“ → **Alter = Wettkampfjahr − Geburtsjahr**. Das Geburtsjahr genügt (Datensparsamkeit, DSGVO).
- **Klassen (§ 3.1–3.4):**
  - Männer/Frauen: 20 Jahre und älter; U 23: 20/21/22 Jahre
  - Masters: **M/W 30 und weiter im 5-Jahres-Rhythmus**
  - Jugend: U 20 (18/19), U 18 (16/17), U 16 (14/15), U 14 (12/13)
  - Kinder: U 12 (10/11), U 10 (8/9), U 8 (6/7)
  - Erläuterung: In U 16, U 14 und U 12 werden Einzelwettbewerbe **jahrgangsweise** ausgeschrieben (M/W 15, M/W 14 …).
- **Geschlecht:** Klassen „weiblich“ und „männlich“. Der DLV **empfiehlt für Breiten- und Freizeitsportveranstaltungen eine zusätzliche Kategorie „nicht-binär“**. → Datenmodell darf Geschlecht nicht auf M/W festlegen.
- **§ 8:** Zuordnung über das Geburtsjahr; Masters dürfen in jüngeren Masters-Klassen oder bei Männern/Frauen starten; U 16/U 14 pro Tag nur ein Laufwettbewerb.
- **§ 9.3:** Mannschaftswertung im Straßen-, Berg-, Trail- und Geländelauf: **drei Teilnehmende pro Verein/LG, Zeitaddition**; § 9.4 Cross: Addition der Platzziffern in der Altersklasse; § 9.5: Mannschaften in der Reihenfolge der Platzierungen (1. Mannschaft = die ersten drei usw.); § 9.7 Gleichstand: entscheidet der dritte Läufer. § 9.8 erlaubt für stadionferne Läufe ergänzende Formen.
- **§ 14 Stadionferne Veranstaltungen:** Vereinsmitgliedschaft nicht erforderlich; Kinder höchstens eine Veranstaltung in acht Tagen und ein Lauf pro Tag.
- **Maximale Streckenlängen je Altersklasse** auf der Straße, für beide Geschlechter gleich **[belegt, am 30.12.2026 im Original als Bild gelesen]**: U 8 2 km, U 10 3 km, U 12 5 km (Seite 41); U 14 7,5 km, U 16 10 km, U 18 25 km, U 20 Marathon (§ 7, Seiten 13 und 17). Die mit `*` markierten Strecken (13-Jährige 10 km, 15-Jährige 15 km) sind nur bei einem Start in der nächsthöheren Klasse zulässig (§ 8.5). Für Cross und Berg gelten eigene Grenzen. → Nützlich als **Hinweis bei der Anmeldung**, nicht als Sperre.
- **Ende der Masters-Klassen:** Die DLO nennt keines. Die [Übersicht des WLV für 2025](https://www.wlv-sport.de/fileadmin/WLV/Breitensport/Laufveranstaltungen/Dokumente/2025/Klassen_Jahrgaenge_und_zulaessige_Streckenlaengen_2025.pdf) fasst ab 85 zusammen.
- **Inhalt der Ergebnisliste** (Anhang 2, Nr. 6.2 und 6.3): siehe [feste-anforderungen.md](feste-anforderungen.md).

### 4.2 Österreich – ÖLV

- Masters-Meisterschaften beginnen bei **W/M 35** in Fünf-Jahres-Schritten, es zählt das Geburtsjahr **[belegt]** ([ÖM 10 km Straßengehen Masters 2024](https://www.k-lv.com/wp-content/uploads/2024/05/OeM-2024-10km-Masters.pdf), Seite 1).
- Offene Läufe machen es unterschiedlich **[belegt, zwei Beispiele]**: Der [Stadtlauf Waidhofen 2026](https://waidhofen.sportunion.at/wp-content/uploads/2026_stadtlauf-waidhofen-ybbs_ausschreibung.pdf) wertet ab 30 in Fünf-Jahres-Schritten bis „70 und älter“, der [Klopeinersee-Lauf 2026](https://www.k-lv.com/wp-content/uploads/2026/05/Klopeinersee_Lauf_Ausschreibung_2026_1.pdf) in Zehn-Jahres-Schritten. Beide nutzen Geburtsjahrgänge und U-Klassen mit denselben Grenzen wie die DLO, soweit sie diese führen.
- Das Regelwerk selbst („ÖLV-Sportprogramm 2026“) wurde auch am 30.12.2026 nicht gefunden. Eine Vorlage mit dem Namen des ÖLV wäre deshalb nicht belegt.

### 4.3 Schweiz – Swiss Athletics

Quelle: [Wettkampfordnung WO 2026](https://www.swiss-athletics.ch/fileadmin/user_upload/www.swiss-athletics.ch/wettkaempfe/Wettkampfsupport/Reglemente_und_Unterlagen/Nationale_Reglemente/WO_2026_d.pdf), Nr. 1.1 und 1.5 **[belegt, aus dem PDF gelesen]**.

- Es zählt das **Kalenderjahr**, wie in Deutschland.
- Klassen: U 10 (9 und jünger), U 12, U 14, U 16, U 18, U 20, **U 23 (20 bis 22) als eigene Klasse**, Männer/Frauen 23 bis 29, Masters ab 30 in Fünf-Jahres-Schritten bis „M 80/W 80, 80 und älter“. Die Klassen überschneiden sich nicht.
- Höchststrecken außerhalb des Stadions: U 10 2 km, U 12 3 km, U 14 5 km, U 16 10 km, U 18 Halbmarathon. Für Volksläufe sind sie eine Empfehlung.
- Bei den [Schweizer Meisterschaften über 10 km](https://www.swiss-athletics.ch/fileadmin/user_upload/www.swiss-athletics.ch/wettkaempfe/Wettkampfsupport/Reglemente_und_Unterlagen/Datenblaetter/DB_ausser_Stadion/10km.pdf) beginnen die Masters erst bei 35.
- Eine nicht-binäre Kategorie nennt die WO nicht.

### 4.4 International – World Masters Athletics (WMA)

Quelle: [WMA Competition and Technical Rules, Oktober 2026](https://world-masters-athletics.org/wp-content/uploads/2026/10/WMA-Competition-and-Technical-Rules-FINAL-October-2026.pdf), Regel 3 **[belegt, aus dem PDF gelesen]**.

- Masters ab **35** in Fünf-Jahres-Schritten, zusammengefasst als „100+“. Für Jüngere gibt es keine Klasse.
- Es zählt das Alter am **ersten Wettkampftag** (Regel 3.1). Das volle Geburtsdatum ist also manchmal nötig.

#### 4.4.1 Polen

- **Offene Straßenläufe** haben keinen einheitlichen Standard. Alle fünf gelesenen Ausschreibungen werten Erwachsene ab 30 in **Zehn-Jahres-Schritten**, die Grenzen darunter weichen ab **[belegt, kleine Stichprobe]**:

| Lauf | Jüngere | Ab 30 |
|---|---|---|
| [Łódź 10 km 2026](https://www.maratonypolskie.pl/dokument/2025/84740_35_regulamin-10km.pdf) | 16–19, 20–29 | Zehnerschritte bis 70+ |
| [Biegi Uliczne 2026](https://b4sportonline.pl/users-folder/1156/files/Regulamin_Biegow_Ulicznych_2026.pdf) | 16–19, 20–29 | Zehnerschritte bis 60–69 |
| [Malanowska Jesień 2017](https://www.maratonypolskie.pl/dokument/2017/41511_18728_regulamin.pdf) | 16–19, 20–29 | Zehnerschritte, Frauen bis 50+, Männer bis 70+ |
| [Posen 5 km 2026](https://marathon.poznan.pl/wp-content/uploads/2026/08/PDF._Regulamin_P5.pdf) | 15, 16–17, 18–29 | Zehnerschritte bis 70+ |
| [Lublin 2026](https://www.maraton.lublin.eu/upload/file/Regulamin%2841%29.pdf) | 16+, 18+, 20+ | Zehnerschritte bis 70+ |

- Der früher gelesene Bieg Miodobrania wertet ab 50 in Fünf-Jahres-Schritten ([vereine-und-cups.md](vereine-und-cups.md)).
- Welches Alter zählt, sagt nur Malanów ausdrücklich: das Geburtsjahr. Die [Polnischen Masters-Meisterschaften über 5 km](https://www.polmaratonpraski.pl/regulamin-mistrzostw-polski-masters/) richten sich nach Tag, Monat und Jahr der Geburt, wie die WMA.
- Drei der Ausschreibungen (Łódź, Lublin, Biegi Uliczne) schließen Preise in Gesamt- und Altersklassenwertung zugleich aus. Das regelt jeder Verein selbst, eine Anforderung wird daraus nicht (Eigentümer, 30.12.2026).

#### 4.4.2 Folgerung für die mitgelieferten Vorlagen

Vom Eigentümer freigegeben und umgesetzt am 30.12.2026.

| Vorlage | Stichtag | Klassen |
|---|---|---|
| DLV | Kalenderjahr | wie zuvor, dazu Höchststrecken für U 14 bis U 20 |
| Swiss Athletics | Kalenderjahr | WO 2026 mit U 23 und Höchststrecken |
| WMA | Wettkampftag | ab 35 bis 100+, sonst keine Klasse |
| Zehn-Jahres-Klassen | Kalenderjahr | 16–19, 20–29, 30–39 … 70 und älter, ohne Namen eines Verbands |

Damit lassen sich auch Läufe in Österreich und Polen abbilden, ohne eine Regel zu behaupten, die nicht belegt ist. Abweichungen legt der Verein in einer Kopie fest (A-23). Klassen für Kinderläufe fehlen in der Zehn-Jahres-Vorlage, weil sie in den gelesenen Ausschreibungen zu unterschiedlich sind.

### 4.5 Datenmodell-Skizze (konfigurierbarer Standard) [Einschätzung]

```
AgeClassStandard                      -- z. B. "DLV/DLO 2026", "WMA", "Swiss Running", "Vereinsregel LTSV"
  id, name, version, validFrom, source (URL), isBuiltIn
  ageReference : CalendarYear | EventDate | FixedDate(MM-DD)
  needsFullBirthDate : bool           -- true nur bei EventDate/FixedDate (DSGVO-Datensparsamkeit)

AgeClassDefinition
  standardId, code ("M35", "WU16"), label (i18n-Schlüssel)
  genderCategory : Female | Male | NonBinary | Any
  minAge, maxAge (null = offen)       -- "M85+" = minAge 85, maxAge null
  group : Children | Youth | Main | Masters
  byBirthYear : bool                  -- Jahrgangswertung U16/U14/U12
  sortOrder

AgeClassDistanceLimit                 -- Plausibilität, z. B. U14 ≤ 7,5 km Straße
  standardId, ageClassCode, terrain (Road | Cross | Mountain), maxDistanceMeters

-- Pro Veranstaltung/Distanz: Snapshot, kein Verweis
EventAgeClassSet
  eventDistanceId, copiedFromStandardId + version
  definitions[] (Kopie, editierbar: Klassen zusammenlegen, z. B. "M70+")
  allowStartInYoungerMastersClass : bool   -- DLO § 8.2
```

Wichtige Entscheidungen im Modell:

1. **Snapshot statt Referenz:** Spätere Änderungen eines Standards ändern keine veröffentlichten Ergebnisse.
2. **Zusammenlegen** von Klassen bei wenig Teilnehmenden (häufig bei Volksläufen) als Bearbeitung des Snapshots.
3. **Cup/Serie** (Stufe 2) bekommt einen **eigenen** Standard-Snapshot, weil die beteiligten Vereine abweichende Klassen haben können; die Cup-Altersklasse wird aus Geburtsjahr und Cup-Jahr berechnet, nicht aus der Altersklasse des Einzellaufs.
4. Geschlecht als erweiterbare Kategorie (DLV-Empfehlung „nicht-binär“).


## 5. Vorlagen für Urkunden und Ergebnislisten

### 5.1 Optionen

| Option | Art | Lizenz | Für Nutzer editierbar? | Bewertung |
|---|---|---|---|---|
| **QuestPDF** (.NET) | Fluent C#-API | Community License: kostenlos unter 1 Mio. USD Jahresumsatz, öffentliche Stellen ausgenommen, **keine OSI-Lizenz**; OSS-Projekte frei, sofern nicht nur Firmen Gebühren sparen sollen **[belegt]** ([QuestPDF Pricing](https://questpdf.com/pricing.html), [License Guide](https://www.questpdf.com/license/guide.html)) | Nein (Code) | Sehr gut für Ergebnislisten; Lizenz verhindert ggf. SignPath-Foundation-Signatur und ist für Dritte erklärungsbedürftig **[Einschätzung]** |
| **PDFsharp/MigraDoc** (.NET) | Low-Level-Zeichnen bzw. Dokumentmodell | MIT, plattformunabhängig ab v6 (Core-Build), v7-Preview 2026 **[belegt]** ([PDFsharp Licensing](https://pdfsharp.net/Licensing.ashx), [NuGet](https://www.nuget.org/packages/PDFsharp-MigraDoc/)) | Indirekt | Ideal für „Hintergrund-PDF + Textfelder“ (Urkunden) **[Einschätzung]** |
| **Typst** | Satzsprache, Rust-Compiler | Apache-2.0 **[belegt]** ([typst/typst](https://github.com/typst/typst)); auch im Browser per WASM (typst.ts, Apache-2.0 laut Cargo.toml) **[belegt]** ([typst.ts](https://myriad-dreamin.github.io/typst.ts/)) | Ja, für Fortgeschrittene (Textvorlage) | Beste Typografie, schnelle Ausgabe, Vorlagen als Textdateien versionierbar; für Vereinsmitglieder ohne Technikbezug zu abstrakt **[Einschätzung]** |
| **HTML/CSS → PDF** (Chromium/Puppeteer/Playwright, Gotenberg) | Browser-Rendering | Chromium BSD | Ja (HTML/CSS) | Bekannte Technik, aber Chromium mitliefern (+150 MB) oder im Docker-Betrieb nur serverseitig **[Einschätzung]** |
| **Browser-Druck** (`window.print()` mit Print-CSS) | Clientseitig | – | Ja | Null Abhängigkeiten, aber kein Einfluss auf Druckdialog, Ränder und Kopfzeilen; für Urkunden zu unzuverlässig **[Einschätzung]** |
| **Word-Serienbrief / DOCX-Vorlage** | DOCX mit Platzhaltern füllen | z. B. OpenXML SDK (MIT) **[ungeprüft]** | Ja, in Word | Vertraut für Vereine; PDF-Konvertierung braucht LibreOffice oder Word **[Einschätzung]** |

### 5.2 Empfehlung [Einschätzung]

- **Urkunden:** Der Verein gestaltet den Hintergrund dort, wo er es kann (Word, Canva, Grafikprogramm) und lädt ihn als **PDF oder Bild** hoch. Im Browser werden Felder (Name, Platz, Altersklasse, Zeit, Distanz, Datum, Unterschrift) per Drag & Drop platziert, mit Schrift, Größe, Ausrichtung. Gespeichert wird das als JSON. Gerendert wird serverseitig mit PDFsharp (MIT): Seite des Hintergrund-PDFs importieren, Texte darüberlegen. Das entspricht dem „Designer“-Gefühl ohne einen echten Layout-Designer zu bauen und vermeidet Lizenzfragen.
- **Ergebnislisten:** feste, gut gestaltete Vorlagen im Code (Logo, Kopfzeile, Spaltenauswahl, Namensdarstellung voll/gekürzt/nur Startnummer für DSGVO). Technisch Typst (als Sidecar-Binary oder WASM) oder QuestPDF; bei geplanter Open-Source-Veröffentlichung mit SignPath-Signierung eher **Typst oder MigraDoc** wegen der Lizenzen.
- Schriftarten mit passender Lizenz (z. B. SIL OFL) mitliefern; Umlaute und Sonderzeichen in Namen (ß, é, ł) in Tests abdecken.


## 6. Server-Betrieb (Docker, Helm)

- Multi-Arch-Image (linux/amd64, linux/arm64) per `docker buildx`. .NET kann für arm64 ohne Emulation cross-publishen **[ungeprüft]**.
- **SQLite im Cluster:** ein Pod, ein PersistentVolume (ReadWriteOnce), Deployment-Strategie `Recreate`, keine horizontale Skalierung. Für einen Verein oder eine Laufserie ausreichend **[Einschätzung]**. Backups per Sidecar/CronJob (SQLite-Backup-API) oder Litestream **[ungeprüft: Lizenz, Pflegestatus]**.
- **Optional PostgreSQL** im Server-Modus: mit EF Core über Provider-Wechsel machbar, verdoppelt aber Migrations- und Testaufwand **[Einschätzung]**. Empfehlung: erst einführen, wenn Mandantenfähigkeit (Stufe 2, viele Vereine) es verlangt. Alternative: eine SQLite-Datei pro Mandant.
- Helm-Chart: Ingress mit TLS (cert-manager), Secret für Admin-Zugang, PVC, Liveness/Readiness-Endpunkte.
- Synchronisation Laptop ↔ Server (Stufe 2, Cup): Export/Import des Ereignisprotokolls oder der Ergebnisse als signierte Datei bzw. Upload per API, sobald Internet da ist. Gleiche Append-only-Idee wie in 3.5 **[Einschätzung]**.


## 7. Risiken und offene Entscheidungen

### 7.1 Risiken

| # | Risiko | Wirkung | Gegenmaßnahme |
|---|---|---|---|
| R1 | Handy-Browser lädt die Zeitnahme-Seite neu, während der Server nicht erreichbar ist (kein Service Worker über HTTP) | Gerät fällt am Ziel aus | Daten in IndexedDB; Laptop als Rückfallstation; Zwei-Personen-Verfahren mit Redundanz; später Capacitor |
| R2 | Display geht aus, Browser friert Tab ein (kein Wake Lock über HTTP) | Verpasste Tipps | Hinweis in der App, die automatische Sperre auszuschalten; im Server-Betrieb Wake Lock. Test vom 21.12.2026: über HTTP hält weder Wake Lock noch der Video-Trick den Bildschirm an |
| R3 | WLAN am Ziel: Hotspot ohne Internet, Client-Isolation, Funkabdeckung | Kein Sync | Offline-Puffer; früher Feldtest bei einem echten Lauf |
| R4 | Code-Signing-Kosten/Verfügbarkeit (Azure nicht für Einzelpersonen in der EU, Apple 99 $/Jahr) | SmartScreen-/Gatekeeper-Hürden | Verein als Organisation; SignPath bei OSS; Docker/Server-Modus als Alternative |
| R5 | Lizenzkonflikte (QuestPDF nicht OSI; GPL bei Übernahme aus Ready2Race) | Eingeschränkte OSS-Optionen | Lizenzentscheidung vor Wahl der PDF-Bibliothek; Abhängigkeits-Lizenzprüfung in CI |
| R6 | Uhrabgleich ungenau (Gerätesleep, asymmetrisches WLAN) | Falsche Zeiten | Offset-Proben als Ereignisse speichern, Neuberechnung; Plausibilitätsprüfungen |
| R7 | Altersklassenregeln variieren (DLV vs. WMA vs. Schweiz, Veranstalterwünsche) | Falsche Wertungen | Konfigurierbare Standards mit Snapshot; Testfälle aus den Regelwerken |
| R8 | DSGVO: Ergebnislisten mit Namen und Jahrgang, Datenhaltung auf privaten Laptops | Rechtliche Risiken für Vereine | Verschlüsselte DB-Datei oder Betriebssystem-Verschlüsselung, Löschfristen, Anzeigeoptionen; **rechtliche Prüfung nicht Teil dieser Analyse** |
| R9 | Datenverlust auf dem Laptop (Absturz, Akku) | Ergebnisse weg | SQLite WAL, regelmäßige Sicherung auf USB/zweites Gerät; Handys halten Rohdaten zusätzlich |
| R10 | Umfang: Stufe 1 + Stufe 2 sind zusammen ein großes Produkt | Lange bis zum ersten Einsatz | Vertikaler Schnitt: zuerst ein echter Lauf mit Anmeldung → Zeitnahme → Ergebnisliste |

### 7.2 Offene Entscheidungen (als ADR-Kandidaten)

1. **Lizenzmodell** (Open Source ja/nein, welche Lizenz) – beeinflusst PDF-Bibliothek und Signierweg. *Vor* der Stack-Festlegung klären.
2. **Backend-Stack:** .NET (empfohlen) vs. Go.
3. **Frontend-Framework** für Verwaltung (Vue/React/Svelte) und ob die Zeitnahme-App eine eigene, minimale Codebasis wird.
4. **ORM:** EF Core vs. Dapper (relevant, falls Native AOT gewünscht).
5. **Zeitnahme-Transport:** HTTP-Polling vs. WebSocket/SSE (WebSocket erleichtert Offset-Messung und Live-Anzeige).
6. **HTTPS-Strategie im LAN:** bewusst „HTTP ohne Service Worker“ in Stufe 1, mit Kriterien für den Wechsel zu Capacitor oder Plex-Modell.
7. **PDF-Technik:** PDFsharp für Urkunden + Typst oder QuestPDF für Listen.
8. **Datenbank im Server-Modus:** nur SQLite oder zusätzlich PostgreSQL.
9. **Desktop-Hülle:** keine in Stufe 1 (Empfehlung) vs. Tauri/Photino.
10. **Plattform-Reihenfolge:** Windows zuerst, macOS nur notarisiert, Linux über Docker/Tarball.
11. **Altersklassen-Vorlagen:** welche Standards mitgeliefert werden entschieden am 30.12.2026, Abschnitt 4.4.2.

### 7.3 Nächste Prüfschritte (Recherche bzw. Feldtest)

- Hotspot-Test mit 3–4 typischen Handys (iOS Safari, Android Chrome, Samsung Internet): Erreichbarkeit, Tab-Verhalten bei Displaysperre, IndexedDB-Erhalt.
- ÖLV-Sportprogramm 2026 beschaffen (nicht gefunden). Die Kategorien von Swiss Athletics sind geklärt (Abschnitt 4.3).
- Rundungsregel Handzeitnahme Straßenlauf: erledigt am 23.12.2026, siehe [handzeitnahme.md](handzeitnahme.md).
- Signierweg klären: Verein als Organisation für Azure Artifact Signing? SignPath-Voraussetzungen?


## Quellen

**Plattform, Stack, Lizenzen**

- [.NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [.NET sample image size report](https://github.com/dotnet/dotnet-docker/blob/main/documentation/sample-image-size-report.md)
- [.NET container images](https://learn.microsoft.com/dotnet/core/docker/container-images)
- [EF Core: NativeAOT and precompiled queries](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries)
- [Go SQLite Benchmark (cvilsmeier)](https://github.com/cvilsmeier/go-sqlite-bench)
- [Node.js sqlite docs](https://beta.docs.nodejs.org/sqlite)
- [Bun Single-file executables](https://bun.com/docs/compiler/executables), [Bun: Smaller executables](https://bun.com/docs/compiler/size)
- [Ready2Race Repository](https://github.com/lambda9-gmbh/ready2race), [backend/build.gradle.kts](https://raw.githubusercontent.com/lambda9-gmbh/ready2race/main/backend/build.gradle.kts), [frontend/package.json](https://raw.githubusercontent.com/lambda9-gmbh/ready2race/main/frontend/package.json)
- [Typst](https://github.com/typst/typst), [typst-pdf](https://docs.rs/crate/typst-pdf/0.15.1/source/README.md), [typst.ts](https://myriad-dreamin.github.io/typst.ts/)
- [QuestPDF Pricing](https://questpdf.com/pricing.html), [QuestPDF License Guide](https://www.questpdf.com/license/guide.html), [QuestPDF Community License](https://www.questpdf.com/license/community.html)
- [PDFsharp & MigraDoc Licensing](https://pdfsharp.net/Licensing.ashx), [PDFsharp-MigraDoc auf NuGet](https://www.nuget.org/packages/PDFsharp-MigraDoc/)

**Desktop, Signierung**

- [Tauri Sidecar](https://v2.tauri.app/develop/sidecar), [Tauri Windows Code Signing](https://v2.tauri.app/distribute/sign/windows/), [Tauri macOS Code Signing](https://v2.tauri.app/distribute/sign/macos/)
- [Microsoft: Code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)
- [SignPath Foundation](https://signpath.org/), [SignPath für Open Source](https://about.signpath.io/product/open-source)
- [Apple: Updates to runtime protection in macOS Sequoia](https://developer.apple.com/news/?id=saqachfa)
- [PhotinoX auf NuGet](https://packages.nuget.org/packages/PhotinoX)
- [Wails Changelog](https://docs-preview.wails.io/changelog/)

**Secure Context, HTTPS im LAN, Native**

- [MDN: Secure contexts](https://developer.mozilla.org/docs/Web/Security/Secure_Contexts), [MDN: Features restricted to secure contexts](https://developer.mozilla.org/en-US/docs/Web/Security/Secure_Contexts/features_restricted_to_secure_contexts)
- [web.dev: When to use HTTPS for local development](https://web.dev/articles/when-to-use-local-https)
- [Chrome: Local Network Access](https://developer.chrome.com/blog/local-network-access)
- [Filippo Valsorda: How Plex is doing HTTPS for all its users](https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/), [Plex: Secure Connections](https://support.plex.tv/articles/206225077-how-to-use-secure-server-connections/)
- [local-ip.sh](https://github.com/m5r/local-ip.sh), [sslip.io Wildcard-Doku](https://github.com/cunnie/sslip.io/blob/master/docs/wildcard.md)
- [Let's Encrypt: From 90 to 45 days](https://letsencrypt.org/2025/12/02/from-90-to-45.html)
- [Apple Support: Trust manually installed certificate profiles](https://support.apple.com/102390), [Apple Forum: iOS 18 Certificate Trust Settings](https://developer.apple.com/forums/thread/764673)
- [Apple Forum: „Local network prohibited“ 2025](https://developer.apple.com/forums/thread/788044)

**Zeitnahme, Uhrabgleich**

- [W3C High Resolution Time](https://www.w3.org/TR/hr-time-3/)
- [@ircam/sync](https://www.npmjs.com/package/@ircam/sync), [arXiv 2011.06713 (Asymmetrie-Fehler)](https://arxiv.org/pdf/2011.06713.pdf)
- [Webscorer: Multi-Device Splits](https://www.webscorer.com/blog/post/HOW-TO-TIME-A-RACE-WITH-SPLITS-WITH-MULTIPLE-DEVICES), [Webscorer: Bib Sync](https://www.webscorer.com/blog/post/how-to-setup-timing-mode-bib-sync), [Webscorer: Master/Helper](https://www.webscorer.com/blog/post/HOW-TO-USE-MASTER-HELPER-TIMING-MODE), [Webscorer: Systemzeit-Sync abschalten](https://webscorer.com/blog/post/2013/10/20/TURN-OFF-AUTOMATIC-SYSTEM-TIME-SYNC-WHEN-TIMING-A-RACE)
- [RaceSplitter: Timing with multiple devices](https://support.racesplitter.com/multiple-devices)
- [RaceClocker News 18](https://raceclocker.substack.com/p/raceclocker-news-18)

**Altersklassen**

- [DLV: Deutsche Leichtathletik-Ordnung, Stand 25.07.2026](https://www.leichtathletik.de/fileadmin/user_upload/006_Wir-im-DLV/03_Struktur/DLV_Satzung_Ordnungen/Deutsche_Leichtathletik-Ordnung.pdf)
- [WLV: Klassen, Jahrgänge und zulässige Streckenlängen 2025](https://www.wlv-sport.de/fileadmin/WLV/Breitensport/Laufveranstaltungen/Dokumente/2025/Klassen_Jahrgaenge_und_zulaessige_Streckenlaengen_2025.pdf)
- [ÖM Marathon Linz 2026 Ausschreibung](https://www.linzmarathon.at/redx/tools/mb_download.php/ct.aMkoXg/sst.1/mid.y70401b6e7639364e/Ausschreibung%20%C3%96M%202026%20Linz-M.pdf), [ÖM 10 km Masters 2024](https://www.k-lv.com/wp-content/uploads/2024/05/OeM-2024-10km-Masters.pdf)
- [Swiss Athletics: Wettkampfordnung WO 2026](https://www.swiss-athletics.ch/fileadmin/user_upload/www.swiss-athletics.ch/wettkaempfe/Wettkampfsupport/Reglemente_und_Unterlagen/Nationale_Reglemente/WO_2026_d.pdf)
- [WMA: Competition and Technical Rules, Oktober 2026](https://world-masters-athletics.org/wp-content/uploads/2026/10/WMA-Competition-and-Technical-Rules-FINAL-October-2026.pdf)
- Ausschreibungen aus Österreich und Polen: Links in den Abschnitten 4.2 und 4.4.1
