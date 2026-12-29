# Sicherer Kontext für Helfer-Handys im lokalen Netz

Stand: 29.12.2026, Recherche und Ergebnisse des Spikes, keine Entscheidung

## Auf einen Blick

- **Ergebnis des Spikes:** Mit echtem Zertifikat hält die Zeitnahme auf Android und iPhone den Bildschirm an, und als Web-App startet sie auf dem iPhone ohne Verbindung und bekommt dauerhaften Speicher **[getestet]** (Abschnitt „Ergebnisse des Spikes“).
- **WLAN ohne Internet:** Das iPhone erreicht den Laptop über einfaches HTTP immer, über HTTPS mit mobilen Daten oder wenn der Laptop als Hotspot den Namen selbst beantwortet. Das Android-Testhandy verliert ihn mit eingeschalteten mobilen Daten, im Browser und in der App, auch über HTTP **[getestet]**. Die App bindet sich deshalb jetzt an das WLAN und bleibt damit auf dem Testhandy auch mit mobilen Daten verbunden **[getestet]**.
- Einen sicheren Kontext ohne Zutun des Helfers gibt es auf dem iPhone nur mit einem öffentlich vertrauenswürdigen Zertifikat für einen echten Domainnamen; das ist das Plex-Modell aus ADR 0007 (Abschnitt „Plex-Modell“) **[Einschätzung]**.
- Das Plex-Modell braucht am Ziel keine Internetverbindung für das Zertifikat, wohl aber eine **Namensauflösung (DNS)** für den Namen des Laptops; ohne DNS findet das Handy den Laptop nicht, auch wenn der Service Worker die Seite offline startet **[Einschätzung]**. Ohne Internet am Ziel geht das nur über den Router des Vereins oder den Laptop als DNS-Server; auf dem iPhone übernehmen mobile Daten die Auflösung, auf dem Android-Testhandy nicht **[getestet]**.
- Öffentliche Zertifikate laufen immer kürzer: höchstens 200 Tage seit 15.03.2026, 100 Tage ab 15.03.2027, 47 Tage ab 15.03.2029; Let's Encrypt stellt ab 10.02.2027 nur noch 64 Tage aus. Der Laptop muss also wenige Wochen vor jedem Lauf online gewesen sein **[belegt]**.
- Wake Lock gibt es in Safari seit 16.4, in Web-Apps vom Home-Bildschirm erst seit iOS 18.4; dauerhafter Speicher wird auf iOS vor allem Home-Bildschirm-Web-Apps gewährt, und seit iOS 26 öffnet jedes Lesezeichen auf dem Home-Bildschirm standardmäßig als Web-App **[belegt]**.
- **Empfehlung [Einschätzung]:** HTTP bleibt die Basis. Ist der Laptop selbst der Hotspot, kann er den Namen beantworten, und HTTPS geht ganz ohne Internet **[getestet]**. Ein Surface Pro 7 startete den Hotspot ohne Internet und ohne Zusatzgerät und hielt ihn auch 7 Minuten ohne Handy, nachdem die Abschaltung von Windows ausgesetzt war **[getestet]**; offen ist, ob er mit Handys über Stunden stabil bleibt (Abschnitt „Offene Fragen“).
- Vorgabe des Eigentümers: Am Handy soll das Scannen des QR-Codes reichen; die Seite als Lesezeichen oder Web-App abzulegen ist gerade noch zumutbar, mehr nicht **[E]** (Abschnitt „Vorgabe: am Handy nur der QR-Code“).

## Vorgabe: am Handy nur der QR-Code

Der Eigentümer hat am 22.12.2026 festgelegt **[E]**: Am Handy soll es einfach bleiben. Am besten reicht das Scannen des
QR-Codes. Die angezeigte Seite als Lesezeichen oder als Web-App auf dem Home-Bildschirm abzulegen, ist noch in Ordnung.
Alles, was darüber hinausgeht, ist für die meisten Helfer zu kompliziert.

Damit scheiden aus: die eigene Zertifizierungsstelle (D), weil sie Schritte in den Einstellungen verlangt, und das
selbst signierte Zertifikat (E), weil jede Warnung weggeklickt werden muss. Was bleibt **[Einschätzung]**:

| Weg | Am Handy | Voraussetzung am Ziel | Stand |
|---|---|---|---|
| A. HTTP wie heute | QR-Code | keine | funktioniert, aber auf dem iPhone ohne Offline-Start, dauerhaften Speicher und Wake Lock |
| B. Plex-Modell, Namensauflösung über mobile Daten | QR-Code, optional Home-Bildschirm | Handys mit mobilen Daten | iPhone: geht; Android-Testhandy: geht nicht **[getestet]** |
| B′. Plex-Modell, Namensauflösung am Router des Vereins | QR-Code, optional Home-Bildschirm | eigener Router mit lokalem DNS-Eintrag, einmal eingerichtet | scheidet aus, Router-Einrichtung zu kompliziert **[E]** |
| B″. Plex-Modell, Laptop als Hotspot und DNS | QR-Code, optional Home-Bildschirm | Hotspot läuft ohne Internet | Laptop als DNS: geht; Hotspot ohne Internet: startet per Skript **[getestet]** |
| H′. App Clip für iOS (Mini-App, die ein QR-Code ohne Installation öffnet) | QR-Code | keine | Idee, nicht recherchiert; braucht eine vollständige App im App Store, macOS zum Bauen und 99 USD im Jahr **[ungeprüft]** |

Weitere Festlegungen des Eigentümers vom 22.12.2026 **[E]**:

- **Keine eigene Router-Einrichtung:** Bringt der Verein einen Router mit, reicht es, alle Geräte ins selbe WLAN zu
  bringen. Ein lokaler DNS-Eintrag am Router (B′) ist zu kompliziert und scheidet damit aus.
- **Laptop als Hotspot prüfen (B″):** Ob der Windows-Hotspot ohne Internet startet und den Namen des Laptops
  beantwortet, wird mit dem Surface des Eigentümers geprüft, eventuell auch mit seinem PC mit WLAN.
- **iOS-App nur als Option:** Eine App für iOS (H, H′) kommt erst in Frage, wenn genug Spenden dafür zusammenkommen
  oder Apple ein günstigeres Angebot für Open-Source-Projekte macht.

Die Android-App (ADR 0018) erfüllt die Vorgabe nur, wenn die Installation aus dem QR-Code heraus einfach genug ist;
das ist eigens zu prüfen.

## Ergebnisse des Spikes vom 22.12.2026

**Aufbau.** Ein Wildcard-Zertifikat von Let's Encrypt für eine Testdomain (DNS-01, von Hand), A-Einträge auf private
Adressen, Kestrel auf dem PC des Eigentümers. Gemessen mit einer Prüfseite und der Zeitnahme selbst auf einem iPhone 13
(iOS 27.2.1, Safari) und einem Honor Magic5 Pro (Android 16, Edge 159). Es ist je ein Gerät; andere Hersteller und
Browser können sich anders verhalten.

### Was der Browser über HTTPS erlaubt

Alle Angaben **[getestet]**. Zum Vergleich: Über HTTP gab es am 21.12.2026 weder Wake Lock noch Offline-Start.

| Prüfung | Android, Edge | iPhone, Safari-Tab | iPhone, Web-App |
|---|---|---|---|
| Zertifikatswarnung | keine | keine gemeldet | keine gemeldet |
| Sicherer Kontext, Service Worker | ja | ja | nicht eigens abgelesen |
| Bildschirm bleibt an, Zeitnahme | ja, auch nach App-Wechsel | ja, auch nach App-Wechsel | ja |
| Neu laden ohne Verbindung, Prüfseite | ja, als Web-App | ja; ob Tab oder Web-App, ist nicht festgehalten | siehe links |
| Dauerhafter Speicher | abgelehnt, auch als Web-App | abgelehnt | **ja** |
| Installieren | ja | – | über „Teilen“ → „Zum Home-Bildschirm“ |

- **Getrennte Speicher auf dem iPhone:** Die Web-App startete mit leerer Liste, obwohl im Safari-Tab schon Zeiten
  erfasst waren **[getestet]**. Wer umsteigt, sollte das vor der ersten Zeit tun.
- **Die Adresse gehört zum Netz des Laptops:** Wechselt er das WLAN, ist die Zeitnahme für das Handy eine neue Seite mit
  leerem Speicher **[getestet]**. Nicht übertragene Zeiten bleiben unter der alten Adresse, bis diese wieder erreichbar
  und die Seite offen ist **[Einschätzung]**.

### WLAN ohne Internet

Der PC war der Hotspot, sein LAN-Adapter abgeschaltet. Damit das Handy keine gespeicherte DNS-Antwort nutzt, bekam jeder
Versuch mit HTTPS einen neuen Namen. Alle Angaben **[getestet]**.

| Handy | Mobile Daten | HTTPS mit Namen | HTTP mit IP-Adresse |
|---|---|---|---|
| iPhone | an | **geht** | geht |
| iPhone | aus | geht nicht, außer der Laptop beantwortet den Namen | geht |
| Android | an | geht nicht | **geht nicht** |
| Android | aus | geht nicht | geht |

- **iPhone:** Es löst den Namen über mobile Daten auf und erreicht den Laptop über das WLAN. Der Mobilfunkanbieter
  liefert die private Adresse aus.
- **iPhone mit HTTP (23.12.2026):** Mit und ohne mobile Daten kamen nach jeweils rund 5 Minuten alle Zeiten sofort an, zusammen 5 von 5. Auch das Neuladen ging. Anders als Android wechselt das iPhone also nicht zum Mobilfunk.
- **Laptop beantwortet den Namen selbst (23.12.2026):** Mit einem Eintrag in der `hosts`-Datei des PCs, der selbst der Hotspot war, ging HTTPS auf dem iPhone ohne mobile Daten und ohne Internet. Ein Name ohne Eintrag ging zur Gegenprobe nicht auf.
- **Web-App ohne Verbindung (23.12.2026):** Unter diesem Namen vom Home-Bildschirm gestartet, nahm die Zeitnahme bei ausgeschaltetem WLAN 3 Zeiten auf. Nach dem Schließen startete sie ohne Verbindung und zeigte alle 5 Zeiten. Mit WLAN kamen die 3 offenen mit ihrer ursprünglichen Uhrzeit an.
- **iPhone ohne mobile Daten:** In einem früheren Durchgang kamen 3 von 3 Zeiten an, solange die DNS-Antwort vermutlich
  noch gespeichert war. Mit einem neuen Namen ging es nicht.
- **Android mit mobilen Daten:** Auch die IP-Adresse ohne Namen war nicht erreichbar, obwohl das Handy mit dem WLAN
  verbunden war. Der Browser schickt die Anfragen also offenbar über das Mobilfunknetz **[Einschätzung]**. **Das trifft
  auch die Zeitnahme über einfaches HTTP.**
- **Android-App (HTTP), mobile Daten an:** Kurz nach dem Verbinden kamen 8 von 8 Zeiten an. Etwa eine Minute später
  kam nichts mehr durch: 3 Zeiten blieben gut 17 Minuten auf dem Handy, obwohl es im Hotspot per Ping erreichbar war.
  Kurz nachdem nur die mobilen Daten aus waren, kamen alle 3 mit ihrer ursprünglichen Uhrzeit an. Android stellt also
  offenbar auch die App auf das Mobilfunknetz um **[Einschätzung]**; ein Test direkt nach dem Verbinden zeigt das nicht.
- **Android-App mit WLAN-Bindung, mobile Daten an (23.12.2026):** Gut 5 Minuten nach dem Öffnen kamen 3 von 3 Zeiten
  sofort an, und gut 5 Minuten nach WLAN aus und an 2 von 2. Der Uhrabgleich lief dazwischen alle 10 Sekunden ohne
  größere Lücke.
- **Android ohne mobile Daten:** HTTP geht, für HTTPS fehlt nur die Namensauflösung **[Einschätzung]**.
- **Android fragt nach (29.12.2026):** Ein Realme X50 Pro mit Android 12 ohne SIM-Karte, dem der Router das Internet sperrte, fragte, ob es das WLAN ohne Internetzugang verwenden soll. Nach der Zustimmung kamen Zeiten aus App und Browser sofort an, über HTTP **[getestet]**. Das galt auch mit eingeschaltetem privatem DNS und festem Anbieter, das Handy war da schon gekoppelt **[getestet]**. Beim ersten Mal hatte Android verlangt, das private DNS auszuschalten. Offen ist, was beim Ablehnen passiert und ob auch das erste Koppeln mit privatem DNS geht.

### Hotspot und Router

- **Windows-Hotspot:** Über die LAN-Verbindung gestartet, ging er mit ihr aus. Über einen anderen aktiven Adapter ohne
  Internet gestartet (per Skript über die Windows-Schnittstelle, hier ein Xbox-Funkadapter), lief er ohne Internet weiter
  **[getestet]**.
- **Hotspot auf einem normalen Laptop (23.12.2026):** Ein Surface Pro 7 mit nur einem WLAN-Adapter bestand beide Fälle **[getestet]**: Mit Internet gestartet, blieb der Hotspot nach dem Trennen des WLANs an. Ganz ohne Internet startete er per Skript über das Profil des Bluetooth-Adapters, der nicht verbunden war. Beobachtet wurden jeweils 40 Sekunden, ohne verbundene Handys.
- **Quelle für den Start ohne Internet (23.12.2026):** Windows verlangt beim Start ein Verbindungsprofil als Quelle, es muss aber nicht verbunden sein. Auf dem Surface gingen der Bluetooth-Adapter, ein gespeichertes WLAN außer Reichweite und ein virtueller Adapter (Microsoft KM-TEST Loopbackadapter), jeweils 20 Sekunden beobachtet **[getestet]**. Bluetooth und das gespeicherte WLAN brauchen keine Administratorrechte. Ein neu angelegtes, nie verbundenes WLAN-Profil führte Windows auf dem PC nicht als Quelle auf. Eine LAN-Buchse ohne Kabel ist nicht geprüft.
- **Virtueller Adapter:** Ein Skript mit Administratorrechten legte ihn in einer Sekunde an und entfernte ihn wieder **[getestet]**. Solange er da war und das WLAN getrennt, nannte Windows ihn als Internetverbindung, obwohl es keine gab.
- **Abschaltung ohne Handy:** Windows schaltete den Hotspot nach 5 Minuten ohne verbundenes Gerät ab **[getestet]**, wie von [Microsoft](https://learn.microsoft.com/en-us/uwp/api/windows.networking.networkoperators.networkoperatortetheringmanager.isnoconnectionstimeoutenabled) beschrieben. Mit [`DisableNoConnectionsTimeout`](https://learn.microsoft.com/en-us/uwp/api/windows.networking.networkoperators.networkoperatortetheringmanager.disablenoconnectionstimeout) (ab Windows 10, Version 2004) blieb er die ganzen beobachteten 7 Minuten an, ohne Administratorrechte **[getestet]**. Ob die Einstellung einen Neustart übersteht, ist nicht geprüft.
- **WLAN kommt zurück:** Verband sich das Surface bei laufendem Hotspot wieder mit dem WLAN mit Internet, blieb der Hotspot an, 20 Sekunden beobachtet **[getestet]**.
- **FRITZ!Box:** Der Rebind-Schutz blockierte den Namen, bis eine Ausnahme eingetragen war **[getestet]**.

### Folgerungen

**[Einschätzung]**

1. HTTPS lohnt sich auf dem iPhone. Im WLAN ohne Internet braucht es dort eingeschaltete mobile Daten oder den Laptop als Hotspot mit eigenem Namenseintrag.
2. HTTPS allein deckt den Lauf ohne Internet nur mit dem Laptop als Hotspot ab, nicht am Router des Vereins. HTTP bleibt die Basis (ADR 0007), für Android zusätzlich die App.
3. Der Hinweis für Helfer ist je Handy verschieden: im WLAN ohne Internet auf Android mobile Daten **aus**, auf dem
   iPhone mit HTTPS mobile Daten **an**. Mit HTTP ist es auf dem iPhone egal **[getestet]**. Für die Android-App mit WLAN-Bindung
   entfällt er; geprüft ist das bisher auf einem Gerät.
4. Die Android-App bindet sich an das WLAN, solange die IP-Adresse des Servers im Netz dieses WLANs liegt. Für Server im
   Internet oder hinter einem VPN bleibt der normale Weg des Handys. Android bietet dafür
   [`bindProcessToNetwork`](https://developer.android.com/reference/android/net/ConnectivityManager) **[belegt]**, und
   auf dem Testhandy hält die Verbindung damit **[getestet]**. Eine Webseite im Browser hat diese Möglichkeit nicht.
5. Startet RunnersDesk den Hotspot später selbst, bietet sich als Quelle diese Reihenfolge an: Bluetooth-Adapter, gespeichertes WLAN, virtueller Adapter. Der virtuelle Adapter ist die Reserve, weil er Administratorrechte braucht, dauerhaft in Windows bleibt und wie eine Internetverbindung aussieht. Die Abschaltung nach 5 Minuten sollte die Software für die Veranstaltung aussetzen und danach wieder einschalten.
6. Die Software soll den Hotspot während der Veranstaltung überwachen, weil er auch aus anderen Gründen ausgehen kann, etwa durch Standby oder von Hand **[E]**. Den Zustand liefert dieselbe Windows-Schnittstelle, mit der die Testskripte ihn gelesen haben **[getestet]**. Ein automatischer Neustart nach einem Ausfall ist noch nicht geprüft und gehört in die Generalprobe.
5. Beantwortet der Laptop den Namen selbst (B″), entfällt die Abhängigkeit von mobilen Daten **[getestet]**. Die `hosts`-Datei zu ändern verlangt Administratorrechte. Die Software müsste das einmalig bei der Installation erledigen.

## Vergleich

| Weg | Sicherer Kontext iOS | Android ohne App | Internet am Ziel nötig | Aufwand Helfer | Aufwand Projekt | Kosten | Risiken |
|---|---|---|---|---|---|---|---|
| A. HTTP (heute) | nein | nein (nur mit Browser-Flag) | nein | keiner | keiner | keine | Kein Offline-Start, kein Wake Lock, kein dauerhafter Speicher |
| B. Plex-Modell: öffentliche Domain, Zertifikat je Installation | ja | ja | Zertifikat: nein; DNS: ja, außer mit lokalem DNS am Router | keiner (QR-Code) | hoch: Domain, autoritativer DNS, ACME-Schnittstelle, Betrieb | Domain im Jahr, Server; Let's Encrypt kostenlos | DNS-Rebind-Schutz, Ablauf des Zertifikats, Ausfall des Projektdienstes, Namen öffentlich im CT-Log |
| B′. Wie B, Name per lokalem DNS am Vereinsrouter | ja | ja | nein (nur vor dem Lauf für Verlängerung) | keiner | wie B, dazu Anleitung für den Router | wie B, dazu Router | Router-Einrichtung durch den Verein, feste IP des Laptops |
| C. Gemeinsames Wildcard-Zertifikat (local-ip.sh-Prinzip) | ja, bis zum Widerruf | ja | DNS wie B | keiner | gering | gering | **Nicht tragfähig:** privater Schlüssel öffentlich, Widerruf |
| D. Eigene CA, Wurzel auf dem Handy installiert | ja | ja (Chrome vertraut Nutzer-CAs) | nein | hoch: Profil laden, installieren, Vertrauen einschalten; danach entfernen | mittel | keine | Wurzel-CA auf Privatgeräten, Schlüssel auf dem Laptop |
| E. Selbst signiert, „trotzdem fortfahren“ | **[ungeprüft]**, Service Worker eher nein | Service Worker eher nein | nein | Warnung wegklicken, je Gerät und Sitzung | gering | keine | Helfer lernen, Warnungen wegzuklicken |
| F. mDNS-Name `.local` | nur mit eigener CA (D) | nur mit eigener CA | nein | wie D | wie D | keine | Öffentliche CAs stellen für `.local` nicht aus |
| G. Captive Portal / Laptop als Hotspot | löst das Problem nicht allein | löst das Problem nicht allein | nein | gering | mittel | keine | Hotspot unter Windows startet ohne Internet oft nicht |
| H. Native iOS-App | entfällt (App) | Android-App gibt es | nein | App installieren | hoch: Mac-Build, Prüfung, Pflege | 99 USD im Jahr | Prüfung durch Apple, Installation auf fremden Handys |

## A. HTTP ohne sicheren Kontext (heutiger Stand)

- `http://192.168.x.y` ist kein sicherer Kontext; Service Worker, Wake Lock und `navigator.storage` brauchen einen **[belegt]** ([MDN: Features restricted to secure contexts](https://developer.mozilla.org/en-US/docs/Web/Security/Secure_Contexts/features_restricted_to_secure_contexts)).
- Handtest vom 21.12.2026: kein Offline-Start, kein dauerhafter Speicher, aber getippte Zeiten kommen an, solange die Seite offen bleibt (tech-analyse 3.5).
- Folge für iOS: Eine Seite in einem Safari-Tab unterliegt der 7-Tage-Regel von ITP. Nach sieben Tagen Safari-Nutzung ohne Interaktion mit der Seite löscht Safari allen per Skript beschreibbaren Speicher, auch IndexedDB **[belegt]** ([WebKit: Full Third-Party Cookie Blocking and More](https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/)). Für einen Lauftag spielt das kaum eine Rolle, weil die Zeiten früh synchronisiert werden **[Einschätzung]**.
- Web-Apps vom Home-Bildschirm haben einen eigenen Tageszähler und fallen nicht unter die Safari-Zählung **[belegt]** (gleiche Quelle). Das gilt nach dem Text auch für HTTP-Seiten; geprüft ist es nicht **[ungeprüft]**.

## B. Plex-Modell: öffentliche Domain mit Zertifikat je Installation

**Wie es funktioniert.** Jede Installation bekommt eine zufällige Kennung und ein Wildcard-Zertifikat für `*.<id>.<domain>`. Ein DNS-Dienst des Projekts beantwortet `192-168-1-10.<id>.<domain>` mit `192.168.1.10`. Das Handy öffnet `https://192-168-1-10.<id>.<domain>:5080`. Plex macht das mit `*.plex.direct` und Wildcard-Zertifikaten von DigiCert je Nutzer bzw. Server **[belegt]** ([Filippo Valsorda: How Plex is doing HTTPS for all its users](https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/)). Tailscale macht etwas Ähnliches mit Let's Encrypt: Der Knoten erzeugt seine Schlüssel selbst, die Steuerzentrale von Tailscale setzt nur den TXT-Eintrag für die DNS-01-Prüfung **[belegt]** ([Tailscale: Enabling HTTPS](https://tailscale.com/docs/how-to/set-up-https-certificates)).

**Sicherer Kontext.** Ein gültiges öffentliches Zertifikat für einen echten Namen ergibt einen normalen HTTPS-Ursprung. Damit gehen Service Worker, Wake Lock und `navigator.storage` in Safari und Chrome wie auf jeder Website **[Einschätzung, auf Basis MDN]**. Chromes „Local Network Access“ regelt Anfragen von öffentlichen Seiten ins lokale Netz **[belegt]** ([Chrome: Local Network Access](https://developer.chrome.com/blog/local-network-access)). Hier lädt das Handy die Seite selbst aus dem lokalen Netz, die Anfragen gehen an denselben Ursprung. Ob Chrome trotzdem nachfragt, ist **[ungeprüft]**.

**Was am Ziel nötig ist.**

- **Zertifikat:** Es liegt auf dem Laptop und wird offline geprüft. Let's Encrypt hat OCSP am 06.08.2025 abgeschaltet und nutzt Sperrlisten (CRL) **[belegt]** ([Let's Encrypt: OCSP Service Has Reached End of Life](https://letsencrypt.org/2025/08/06/ocsp-service-has-reached-end-of-life.html)). Eine Online-Prüfung durch das Handy entfällt damit **[Einschätzung]**.
- **Gültigkeit:** Höchstgrenzen nach CA/B-Forum-Beschluss SC-081v3: 200 Tage ab 15.03.2026, 100 Tage ab 15.03.2027, 47 Tage ab 15.03.2029 **[belegt]** ([CA/B Forum: Ballot SC-081v3](https://cabforum.org/2025/04/11/ballot-sc081v3-introduce-schedule-of-reducing-validity-and-data-reuse-periods/) für Beschluss und Eckwerte, [DigiCert](https://www.digicert.com/faq/tls-ssl-certificate-validity) für die Zwischenstufen). Let's Encrypt: heute 90 Tage, ab 10.02.2027 64 Tage, ab 16.02.2028 45 Tage **[belegt]** ([Let's Encrypt: From 90 to 45](https://letsencrypt.org/2025/12/02/from-90-to-45.html)). Folge: Der Laptop muss im Zeitraum der Gültigkeit vor dem Lauf einmal online gewesen sein, ab 2028 also höchstens rund sechs Wochen vorher. Ein Verein, der den Laptop nur einmal im Jahr startet, muss ihn vor dem Lauf bewusst einmal ins Internet bringen **[Einschätzung]**.
- **DNS:** Das Handy muss den Namen auflösen. Ohne Internet am Ziel gibt es keinen Weg zum DNS des Projekts. Ein Service Worker startet die Seite zwar ohne Netz, aber jede Anfrage an den Laptop braucht die IP-Adresse aus dem DNS **[Einschätzung]**. Siehe B′.
- **DNS-Rebind-Schutz:** Viele Router verwerfen DNS-Antworten, die auf private Adressen zeigen. Plex nennt das als bekannte Ursache für fehlende sichere Verbindungen; die übliche Abhilfe ist eine Ausnahme für die Domain **[belegt über Suchauszug und Forum]** ([Plex Support](https://support.plex.tv/articles/206225077-how-to-use-secure-server-connections/), Seite blockierte den Abruf; [Plex Forum](https://forums.plex.tv/t/adding-plex-direct-to-dns-rebinding-protection-whitelist/754355)). Die FRITZ!Box hat diesen Schutz; Ausnahmen trägt man als vollständige Hostnamen ein **[belegt über Suchauszug]** ([AVM/FRITZ! Wissensdatenbank 3565](https://en.fritz.com/service/knowledge-base/dok/FRITZ-Box-7590/3565_The-FRITZ-Box-reports-Your-DNS-rebind-protection-rejected-your-query-for-reasons-of-security), Seite lieferte beim Abruf 404). Ob ein Domain-Eintrag alle Unternamen abdeckt, ist **[ungeprüft]**. Im Vereinsheim mit FRITZ!Box wäre das eine Einstellung pro Router; im Plex-Modell mit IP im Namen ändert sich der Hostname mit jeder IP **[Einschätzung]**.

**Was der Helfer tut.** Nichts außer QR-Code scannen **[Einschätzung]**.

**Aufwand für das Projekt [Einschätzung].**

- Domain registrieren.
- Autoritativen DNS-Server betreiben, der Namen mit eingebetteter IP beantwortet (mindestens zwei Nameserver für Ausfallsicherheit). sslip.io zeigt, dass das geht; Lizenz und Eignung des Codes sind **[ungeprüft]**.
- Eine Schnittstelle, über die eine Installation ihren TXT-Eintrag für DNS-01 setzt, mit Anmeldung je Installation und Missbrauchsschutz.
- Wildcard-Zertifikate verlangen bei Let's Encrypt DNS-01 **[Einschätzung, Kenntnisstand]**.
- Dauerbetrieb: Fällt der Dienst aus, kann keine Installation verlängern. Laufende Läufe sind nicht betroffen, solange das Zertifikat gilt.

**Ausstellungslimits bei Let's Encrypt** **[belegt]** ([Let's Encrypt: Rate Limits](https://letsencrypt.org/docs/rate-limits/)):

- 50 neue Zertifikate je registrierter Domain in 7 Tagen, über alle Konten. Die registrierte Domain bestimmt die Public Suffix List.
- Verlängerungen mit derselben Namensmenge sind von diesem Limit ausgenommen; Verlängerungen über ARI von allen Limits.
- 5 Zertifikate je identischer Namensmenge in 7 Tagen, ohne Ausnahme.
- Höhere Limits auf Antrag, Bearbeitung „einige Wochen“.
- Folge: Bis zu 50 neue Installationen pro Woche reichen lange **[Einschätzung]**. Wer neu installiert, sollte die Kennung behalten, sonst zählt es als neues Zertifikat **[Einschätzung]**.

**Risiken [Einschätzung, wo nicht anders vermerkt].**

- Der private Schlüssel bleibt auf dem Laptop und gilt nur für `*.<id>.<domain>`. Wird ein Laptop gestohlen, kann der Dieb nur diese eine Kennung vortäuschen. Das ist deutlich besser als Weg C.
- Alle Zertifikate stehen öffentlich in den Certificate-Transparency-Logs, mit vollständigem Namen **[belegt]** ([Tailscale](https://tailscale.com/docs/how-to/set-up-https-certificates)). Die Kennung darf deshalb keinen Vereinsnamen enthalten.
- Ein DNS-Dienst, der jede eingebettete private IP beantwortet, ist genau das, was ein DNS-Rebinding-Angriff braucht **[belegt]** ([Filippo Valsorda](https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/)). Abhilfe: nur für registrierte Kennungen antworten. Ganz verhindern lässt sich der Missbrauch nicht.
- Let's-Encrypt-Konto je Installation; die Nutzungsbedingungen akzeptiert dann der Verein **[ungeprüft]**.

**Variante ohne eigenen DNS-Server [Einschätzung].** Statt der IP im Namen setzt der Laptop, solange er online ist, über eine Schnittstelle des Projekts einen festen Namen `zeit.<id>.<domain>` auf seine aktuelle LAN-IP. Das spart den eigenen Nameserver, nicht aber DNS am Ziel. Es scheitert, wenn der Laptop am Ziel eine andere IP bekommt als beim letzten Online-Sein.

**Kommerzielle CA statt Let's Encrypt.** Plex nutzt DigiCert **[belegt]**. Vorteil heute: bis 199 Tage Gültigkeit. Der Vorteil schrumpft bis 2029 auf dieselben 47 Tage **[Einschätzung]**. Kosten und Bedingungen für ein solches Partnerprogramm sind **[ungeprüft]**.

## B′. Plex-Modell mit lokalem DNS am Vereinsrouter

Die tech-analyse empfiehlt seit 19.12.2026 einen eigenen kleinen Router am Ziel (3.3). Beantwortet dieser Router den Namen des Laptops selbst, braucht am Ziel niemand Internet **[Einschätzung]**.

- Mit dnsmasq (z. B. OpenWrt-basierte Reiserouter) lässt sich eine ganze Domain auf eine feste IP legen (`address=/<id>.<domain>/192.168.8.10`) **[ungeprüft, Kenntnisstand; die OpenWrt-Doku blockierte den Abruf]**. Der Laptop braucht dann eine feste Adresse über eine DHCP-Reservierung.
- OpenWrt hat einen Rebind-Schutz für Antworten von außen; lokale Einträge betrifft er nach meinem Kenntnisstand nicht **[ungeprüft]**.
- Ob die FRITZ!Box eigene DNS-Einträge für fremde Domains erlaubt, ist **[ungeprüft]**; nach meinem Kenntnisstand nur für Gerätenamen unter `fritz.box`.
- Aufwand: einmalige Einrichtung des Routers durch eine technisch versierte Person im Verein, nach einer Anleitung des Projekts. Für Helfer bleibt es beim QR-Code.
- Der Laptop als Windows-Hotspot wäre ein eigener DNS-Server über die Internetverbindungsfreigabe. Er beantwortet auch ohne Internet Einträge aus der `hosts`-Datei **[getestet]** (Abschnitt „Ergebnisse des Spikes“). Der Hotspot startet ohne bestehende Verbindung oft nicht (tech-analyse 3.3).

**Mobile Daten statt lokalem DNS.** Hat das Handy mobile Daten und das WLAN kein Internet, könnte das Handy den Namen über das Mobilfunknetz auflösen und den Laptop dann über das WLAN erreichen. Das iPhone tut das, das Android-Testhandy nicht **[getestet]** (Abschnitt „Ergebnisse des Spikes“). Ein strenger „Privater DNS“ unter Android oder ein DNS-over-HTTPS-Anbieter ohne Rückfall würde offline scheitern **[ungeprüft]**.

## C. Gemeinsames Wildcard-Zertifikat

Ein Zertifikat für `*.local-ip.sh` mit öffentlich verteiltem Schlüssel. Jeder kann damit jeden Server dieser Domain vortäuschen **[belegt]** ([local-ip.sh](https://github.com/m5r/local-ip.sh)). Eine CA muss ein Zertifikat mit bekanntem privatem Schlüssel widerrufen **[Einschätzung, Kenntnisstand Baseline Requirements]**. Nicht tragfähig, wie schon in ADR 0007 festgehalten.

## D. Eigene Zertifizierungsstelle

**iOS.** Profil in Safari laden, unter Einstellungen installieren (Code eingeben), dann unter *Allgemein → Info → Zertifikatsvertrauenseinstellungen* „Volles Vertrauen“ einschalten. Profile aus dem Netz sind für TLS erst nach diesem letzten Schritt vertrauenswürdig **[belegt]** ([Apple Support 102390](https://support.apple.com/102390)). Probleme damit unter iOS 18 sind berichtet **[belegt]** ([Apple Developer Forum](https://developer.apple.com/forums/thread/764673)).

**Android.** Seit Android 11 können weder Browser noch Apps die Installation einer CA anstoßen; es bleibt der Weg über *Einstellungen → Sicherheit → Verschlüsselung und Anmeldedaten → Zertifikat installieren → CA-Zertifikat* **[belegt]** ([HTTP Toolkit: Android 11 trust CA certificates](https://httptoolkit.com/blog/android-11-trust-ca-certificates/)). Chrome vertraut so installierten CAs **[belegt, Test einer Uni-Anleitung]** ([MIT KB](https://kb.mit.edu/confluence/display/istcontrib/Installing+Certificates+on+Android)). Menüs unterscheiden sich je Hersteller.

**Regeln für Zertifikate.** Die 398-Tage-Grenze von Apple gilt nicht für Zertifikate aus selbst hinzugefügten Wurzeln **[belegt]** ([Apple Support 102028](https://support.apple.com/102028)). Die Anforderungen aus iOS 13 (Name im SAN, EKU serverAuth, höchstens 825 Tage, RSA ab 2048 Bit, SHA-2) gelten laut Apple für „alle TLS-Serverzertifikate“; ob ausdrücklich auch für private CAs, sagt die Seite nicht **[belegt mit Lücke]** ([Apple Support 103769](https://support.apple.com/103769)). Ein Zertifikat von 825 Tagen würde mehrere Laufjahre abdecken **[Einschätzung]**.

**Bewertung [Einschätzung].** Funktioniert offline und ohne Projektdienst. Für fremde Helfer-Handys zu aufwendig, und eine fremde Wurzel-CA auf dem Privathandy ist ein Sicherheitsrisiko, auch weil viele sie nach dem Lauf nicht entfernen. Eine Namensbeschränkung (X.509 Name Constraints) auf eine Domain würde das Risiko senken; ob iOS und Android sie bei Nutzer-CAs durchsetzen, ist **[ungeprüft]**. Passt, wie in ADR 0007 vorgesehen, nur für vereinseigene Geräte.

## E. Selbst signiertes Zertifikat mit „trotzdem fortfahren“

- Safari auf iOS erlaubt, eine Zertifikatswarnung zu übergehen („Details einblenden → Diese Website besuchen“) **[ungeprüft, Kenntnisstand]**.
- Service Worker scheitern bei Zertifikatsfehlern mit „An SSL certificate error occurred when fetching the script“; das ist für Chrome in Entwicklerberichten dokumentiert **[belegt über Sekundärquelle]** ([Mock Service Worker: Using local HTTPS](https://v1.mswjs.io/docs/recipes/using-local-https)). Chromium empfiehlt dafür nur Startparameter wie `--ignore-certificate-errors` **[belegt]** ([Chromium Service Worker FAQ](https://www.chromium.org/blink/serviceworker/service-worker-faq/)). Für Safari habe ich keine Primärquelle gefunden **[ungeprüft]**.
- Ob `window.isSecureContext` nach der Ausnahme wahr ist und Wake Lock dann geht, ist **[ungeprüft]**. Nach der Spezifikation hängt der sichere Kontext am Schema `https`, nicht an der Gültigkeit des Zertifikats **[Einschätzung, nicht nachgelesen]**. Wenn das stimmt, bekäme das iPhone Wake Lock, aber keinen Offline-Start.
- Nachteil: Helfer lernen, Sicherheitswarnungen wegzuklicken; die Warnung kommt auf jedem Gerät und vermutlich nach jedem Neustart von Safari wieder **[Einschätzung]**.

## F. mDNS-Namen (`.local`)

Seit 11.11.2015 dürfen öffentliche CAs keine Zertifikate für interne Namen wie `.local` oder für reservierte (private) IP-Adressen ausstellen **[belegt]** ([CA/B Forum: Internal Names](https://cabforum.org/working-groups/server/internal-names/)). Let's Encrypt stellt inzwischen Zertifikate für IP-Adressen aus, nur mit dem 6-Tage-Profil und nur per HTTP-01 oder TLS-ALPN-01, also für öffentlich erreichbare Adressen **[belegt]** ([Let's Encrypt: 6-day and IP general availability](https://letsencrypt.org/2026/01/15/6day-and-ip-general-availability.html)). Ein `.local`-Name hilft deshalb nur zusammen mit einer eigenen CA (Weg D). Ob Chrome auf Android `.local` auflöst, ist **[ungeprüft]**.

## G. Captive Portal und Laptop als Hotspot

Ein Captive Portal kann den Helfer automatisch auf die Seite führen. Einen sicheren Kontext schafft es nicht; das Mini-Fenster von iOS für Captive Portals ist eine eingeschränkte Ansicht, in der Service Worker vermutlich nicht laufen **[ungeprüft]**. Interessant ist der Laptop als Hotspot nur als DNS-Quelle für B′ (siehe dort).

## H. Native iOS-App

- Apple-Entwicklerprogramm 99 USD im Jahr. Gebührenbefreiung gibt es nur für juristische Personen (gemeinnützige Organisationen, Bildungseinrichtungen, Behörden), nicht für Einzelpersonen **[belegt]** ([Apple: Fee waivers](https://developer.apple.com/help/account/membership/fee-waivers/)).
- Verteilung außerhalb des Stores nur über TestFlight, Ad-hoc oder in der EU über Webvertrieb mit Notarisierung (tech-analyse 3.2, mit Quellen).
- Build braucht macOS; Prüfung durch Apple; die iOS-Fassung bräuchte die Ausnahmen für lokale Netze (`NSAllowsLocalNetworking`, Berechtigungsabfrage) wie in tech-analyse 3.2 beschrieben.
- Andere Browser auf iOS nutzen außerhalb der EU die Engine von Safari; Ausnahmen innerhalb der EU sind seit iOS 17.4 erlaubt, ob ein großer Browser sie ausliefert, ist **[ungeprüft]**. Für die Frage hier verhalten sich iOS-Browser deshalb wie Safari **[Einschätzung]**.
- Bewertung **[Einschätzung]**: Löst das Problem für Helfer, die die App vorher installieren. Für den spontanen Helfer am Lauftag hilft es nicht, und es bindet dauerhaft Geld und Pflege.

## iOS im Einzelnen

| Punkt | Stand | Beleg |
|---|---|---|
| Wake Lock im Safari-Tab | ab Safari 16.4 (27.03.2023) | **[belegt]** [WebKit: Safari 16.4](https://webkit.org/blog/13966/webkit-features-in-safari-16-4/), [web-features](https://web-platform-dx.github.io/web-features-explorer/features/screen-wake-lock) |
| Wake Lock in Home-Bildschirm-Web-Apps | erst ab iOS 18.4 (31.03.2025); web-features führt deshalb „Safari on iOS 18.4“ | **[belegt]** [WebKit Bug 254545](https://bugs.webkit.org/show_bug.cgi?id=254545), [web-features](https://web-platform-dx.github.io/web-features-explorer/features/screen-wake-lock) |
| Storage API (`persist()`, `estimate()`) | vollständig ab Safari 17.0 / iOS 17 | **[belegt]** [WebKit: Updates to Storage Policy](https://webkit.org/blog/14403/updates-to-storage-policy/) |
| Wann `persist()` gewährt wird | nach Heuristik, z. B. ob die Seite als Home-Bildschirm-Web-App läuft | **[belegt]** gleiche Quelle |
| 7-Tage-Regel | löscht skriptbeschreibbaren Speicher nach 7 Tagen Safari-Nutzung ohne Interaktion; Home-Bildschirm-Web-Apps haben eigenen Zähler | **[belegt]** [WebKit: Full Third-Party Cookie Blocking](https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/) |
| Lesezeichen auf dem Home-Bildschirm | ab iOS 26 öffnet jede so abgelegte Seite standardmäßig als Web-App (Schalter „Als Web-App öffnen“) | **[belegt]** [WebKit: Safari 26.0](https://webkit.org/blog/17333/webkit-features-in-safari-26-0/) |
| Speichergrenzen | Browser bis 60 % des Speichers je Ursprung; Web-Apps gleich | **[belegt]** [WebKit: Updates to Storage Policy](https://webkit.org/blog/14403/updates-to-storage-policy/) |

Die tech-analyse schreibt in 3.2 „Unterstützung in Safari ab iOS 16.4 [ungeprüft]“. Das stimmt für den Safari-Tab; für Home-Bildschirm-Web-Apps gilt iOS 18.4. Die Angabe sollte entsprechend ergänzt werden **[Einschätzung]**.

Folge für RunnersDesk **[Einschätzung]**: Mit HTTPS sollte die Zeitnahme auf iOS als Web-App vom Home-Bildschirm laufen. Dort sind Wake Lock (ab 18.4), Offline-Start und dauerhafter Speicher am wahrscheinlichsten. Ab iOS 26 reicht dafür „Zum Home-Bildschirm“ ohne weitere Einstellung.

## Vergleichbare Produkte

| Produkt | Vorgehen | Beleg |
|---|---|---|
| Plex | `*.<hash>.plex.direct`, Wildcard von DigiCert je Nutzer/Server, DNS mit IP im Namen; Probleme mit DNS-Rebind-Schutz | **[belegt]** [Filippo Valsorda](https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/), [Plex Forum](https://forums.plex.tv/t/adding-plex-direct-to-dns-rebinding-protection-whitelist/754355) |
| Tailscale | `<gerät>.<tailnet>.ts.net`, Let's Encrypt per DNS-01, Schlüssel bleiben auf dem Gerät, Namen im CT-Log | **[belegt]** [Tailscale](https://tailscale.com/docs/how-to/set-up-https-certificates) |
| Home Assistant | Fernzugriff über bezahlten Dienst Nabu Casa oder eigene Domain mit Let's Encrypt; zum lokalen HTTPS sagt die Seite nichts | **[belegt]** [Home Assistant: Remote access](https://www.home-assistant.io/docs/configuration/remote/) |
| Jellyfin | HTTPS standardmäßig aus; empfohlen ist ein Reverse Proxy mit vertrauenswürdigem Zertifikat; selbst signiert „strongly discouraged“ | **[belegt]** [Jellyfin: Networking](https://jellyfin.org/docs/general/post-install/networking/) |
| Syncthing | erzeugt für die Oberfläche ein selbst signiertes Zertifikat; Browser warnen | **[belegt über Forum/Manpage]** [syncthing-config(5)](https://man.archlinux.org/man/syncthing-config.5.en.txt) |
| UniFi, Omada | selbst signiertes Zertifikat lokal, Warnung im Browser; Abhilfe eigenes Zertifikat | **[belegt über Hersteller (Omada) und Anleitungen]** [Omada](https://support.omadanetworks.com/co/document/135604/), [Scott Helme zu UniFi](https://scotthelme.co.uk/setting-up-https-on-the-udm-pro/) |
| Nextcloud | eigene Domain und Zertifikat des Betreibers | **[ungeprüft]** |
| Webscorer, RaceSplitter | native Apps, kein Browser im lokalen Netz | **[belegt]** tech-analyse 3.6 |

Folgerung **[Einschätzung]**: Nur Plex und Tailscale lösen „HTTPS im lokalen Netz ohne Zutun des Nutzers“, beide mit einem zentralen Dienst und mit DNS aus dem Internet. Alle anderen nehmen Warnungen in Kauf oder verlangen eine eigene Domain.

## Empfehlung

**[Einschätzung]**

1. HTTP bleibt die Basis, die Android-App bleibt der Weg für Android (ADR 0007, ADR 0018).
2. Für iPhones ist das Plex-Modell der einzige Weg, der ohne Handgriffe am Handy einen vollen sicheren Kontext liefert. Die Schwachstelle ist nicht das Zertifikat, sondern DNS ohne Internet. ADR 0007 nennt „Handys brauchen Internet für DNS“ bereits als Konsequenz; B′ (lokaler DNS am Vereinsrouter) würde das umgehen, scheidet aber aus **[E]**.
3. Weg D (eigene CA) und Weg E (Warnung wegklicken) nur als Notbehelf für vereinseigene Geräte bzw. als Zwischenlösung für Wake Lock, falls der Spike das bestätigt.
4. Die Ablaufzeiten sprechen dafür, dass die Software vor jedem Lauf deutlich anzeigt, wie lange das Zertifikat noch gilt, und rechtzeitig zum Online-Gehen auffordert.

**Vorschlag für den Spike (ohne eigenen DNS-Dienst), durchgeführt am 22.12.2026.** Nicht gemessen wurden Chrome, ein
Router mit eigenem DNS-Eintrag und das selbst signierte Zertifikat.

- Eine Testdomain bei einem DNS-Anbieter mit API. Von Hand ein Let's-Encrypt-Zertifikat per DNS-01 für `*.test1.<domain>` holen (Staging zuerst, dann einmal Produktion).
- Statische A-Einträge, z. B. `192-168-8-10.test1.<domain>` → `192.168.8.10`, dazu ein Eintrag für die IP des Laptops im Testnetz.
- Kestrel mit diesem Zertifikat starten. Auf dem iPhone (Safari-Tab und Home-Bildschirm-Web-App) und auf Android (Chrome, Edge ohne Flag) messen: `isSecureContext`, Service Worker, Offline-Start, `navigator.storage.persist()`, Wake Lock.
- Netzvarianten: (1) WLAN mit Internet, (2) WLAN ohne Internet, mobile Daten an, (3) WLAN ohne Internet, mobile Daten aus, Router mit lokalem DNS-Eintrag (dnsmasq), (4) FRITZ!Box mit Rebind-Schutz, mit und ohne Ausnahme.
- Nebenbei, fünf Minuten: selbst signiertes Zertifikat, auf dem iPhone „Diese Website besuchen“, dann `isSecureContext`, Wake Lock und Service Worker prüfen.
- Ergebnis: Tabelle wie in tech-analyse 3.5. Erst danach lohnt es sich, den DNS-Dienst des Projekts zu bauen.

## Offene Fragen

- Hält die **WLAN-Bindung der Android-App** die Verbindung auch auf Handys anderer Hersteller und über mehrere Stunden? Beim Test mindestens 5 Minuten nach dem Verbinden tippen, weil es kurz danach auch ohne Bindung geht.
- **Android 17:** Apps, die für Android 17 gebaut sind, brauchen für das lokale Netz die Erlaubnis `ACCESS_LOCAL_NETWORK` und müssen den Nutzer danach fragen, auch für die Seite in der App **[belegt]** ([Android: Local network permission](https://developer.android.com/privacy-and-security/local-network-permission)). Unsere App ist für Android 17 gebaut (`targetSdkVersion = 37`) und fragt danach, wenn der Server im lokalen Netz liegt. Zu prüfen auf einem Handy mit Android 17: Kommt ohne Erlaubnis wirklich keine Verbindung zustande, und steht sie nach dem Zustimmen sofort **[ungeprüft]**?
- Verhalten sich andere Android-Handys wie das Testhandy? Hilft es, bei „kein Internet“ dauerhaft „trotzdem verbinden“ zu wählen?
- Liefern alle Mobilfunkanbieter Antworten mit privaten Adressen aus? Beim Anbieter des Test-iPhones ging es.
- Ist `isSecureContext` in Safari nach einer übergangenen Zertifikatswarnung wahr, und geht dann Wake Lock?
- Fragt Chrome mit Local Network Access nach, wenn eine Seite von einer privaten IP unter öffentlichem Namen an denselben Ursprung sendet?
- Welchen Router bringen Vereine mit, und kann er einen lokalen DNS-Eintrag für eine fremde Domain? Kann die FRITZ!Box eine ganze Domain vom Rebind-Schutz ausnehmen?
- Bleibt der Hotspot eines **normalen Laptops** ohne Internet auch über mehrere Stunden und mit mehreren Handys an, und übersteht er Zuklappen und Standby? Auf dem Surface Pro 7 startet er und bleibt 7 Minuten ohne Handy an **[getestet]**. Geplant ist eine Generalprobe über etwa eine Stunde, mit Server, Zertifikat und Namenseintrag auf dem Surface.
- Geht HTTPS mit dem Laptop als DNS auch im Browser auf Android, wenn mobile Daten aus sind?
- Lizenz und Eignung eines vorhandenen DNS-Servers für Namen mit eingebetteter IP (sslip.io o. ä.); OSI-Lizenz ist Bedingung.
- Wer akzeptiert die Nutzungsbedingungen von Let's Encrypt, wenn jede Installation ein eigenes Konto hat?
- Setzen iOS und Android Namensbeschränkungen bei selbst installierten CAs durch?

## Quellen

- MDN: Features restricted to secure contexts, https://developer.mozilla.org/en-US/docs/Web/Security/Secure_Contexts/features_restricted_to_secure_contexts
- WebKit: Updates to Storage Policy (10.08.2023), https://webkit.org/blog/14403/updates-to-storage-policy/
- WebKit: Full Third-Party Cookie Blocking and More (2020), https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/
- WebKit: Features in Safari 16.4, https://webkit.org/blog/13966/webkit-features-in-safari-16-4/
- WebKit: Features in Safari 26.0, https://webkit.org/blog/17333/webkit-features-in-safari-26-0/
- WebKit Bug 254545 (Wake Lock in Home-Screen-Web-Apps), https://bugs.webkit.org/show_bug.cgi?id=254545
- Web Features Explorer: Screen Wake Lock, https://web-platform-dx.github.io/web-features-explorer/features/screen-wake-lock
- Chromium: Service Worker FAQ, https://www.chromium.org/blink/serviceworker/service-worker-faq/
- Mock Service Worker: Using local HTTPS, https://v1.mswjs.io/docs/recipes/using-local-https
- Chrome: Local Network Access, https://developer.chrome.com/blog/local-network-access
- Let's Encrypt: Rate Limits, https://letsencrypt.org/docs/rate-limits/
- Let's Encrypt: From 90 to 45 (02.12.2025), https://letsencrypt.org/2025/12/02/from-90-to-45.html
- Let's Encrypt: OCSP Service Has Reached End of Life (06.08.2025), https://letsencrypt.org/2025/08/06/ocsp-service-has-reached-end-of-life.html
- Let's Encrypt: 6-day and IP general availability (15.01.2026), https://letsencrypt.org/2026/01/15/6day-and-ip-general-availability.html
- CA/B Forum: Ballot SC-081v3, https://cabforum.org/2025/04/11/ballot-sc081v3-introduce-schedule-of-reducing-validity-and-data-reuse-periods/
- DigiCert: TLS certificate validity FAQ, https://www.digicert.com/faq/tls-ssl-certificate-validity
- CA/B Forum: Internal Names, https://cabforum.org/working-groups/server/internal-names/
- Filippo Valsorda: How Plex is doing HTTPS for all its users, https://words.filippo.io/how-plex-is-doing-https-for-all-its-users/
- Plex Support: Secure Connections (Abruf blockiert), https://support.plex.tv/articles/206225077-how-to-use-secure-server-connections/
- Plex Forum: plex.direct und DNS-Rebind-Schutz, https://forums.plex.tv/t/adding-plex-direct-to-dns-rebinding-protection-whitelist/754355
- FRITZ! Wissensdatenbank 3565 (Abruf 404, Inhalt über Suchauszug), https://en.fritz.com/service/knowledge-base/dok/FRITZ-Box-7590/3565_The-FRITZ-Box-reports-Your-DNS-rebind-protection-rejected-your-query-for-reasons-of-security
- Tailscale: Enabling HTTPS, https://tailscale.com/docs/how-to/set-up-https-certificates
- local-ip.sh, https://github.com/m5r/local-ip.sh
- Apple Support 102390 (Vertrauen für Wurzelzertifikate), https://support.apple.com/102390
- Apple Support 102028 (398 Tage), https://support.apple.com/102028
- Apple Support 103769 (Anforderungen iOS 13), https://support.apple.com/103769
- Apple Developer Forum (Zertifikatsvertrauen iOS 18), https://developer.apple.com/forums/thread/764673
- Apple: Fee waivers, https://developer.apple.com/help/account/membership/fee-waivers/
- HTTP Toolkit: Android 11 CA certificates, https://httptoolkit.com/blog/android-11-trust-ca-certificates/
- MIT KB: Installing Certificates on Android, https://kb.mit.edu/confluence/display/istcontrib/Installing+Certificates+on+Android
- Home Assistant: Remote access, https://www.home-assistant.io/docs/configuration/remote/
- Jellyfin: Networking, https://jellyfin.org/docs/general/post-install/networking/
- syncthing-config(5), https://man.archlinux.org/man/syncthing-config.5.en.txt
- Omada: HTTPS-Zertifikatswarnungen, https://support.omadanetworks.com/co/document/135604/
- Scott Helme: HTTPS on the UDM Pro, https://scotthelme.co.uk/setting-up-https-on-the-udm-pro/
- Projekt: docs/tech-analyse.md (3.1–3.6), docs/adrs/0007-https-im-lokalen-netz.md, docs/adrs/0018-android-paket-als-zusatz.md, docs/specs/2026-12-18-gesamtdesign-design.md (6.5)
