# Feature-Ideen: was es so noch nicht gibt

Stand: 01.01.2027. Die Ideen beruhen auf der [Marktanalyse](marktanalyse.md). „Gibt es noch nicht“
heißt: in den recherchierten Lösungen nicht gefunden. Ein Nachweis, dass es das nirgends gibt, ist
das nicht, und ob Vereine dafür Bedarf haben, ist ungeprüft.

## Auf einen Blick

- Gesammelt sind Ideen, die in den recherchierten Lösungen fehlen; ob Vereine dafür Bedarf haben, ist ungeprüft.
- Zielgruppe sind Vereine, die einmal im Jahr einen Lauf mit 50 bis 500 Teilnehmenden ohne Chip-Zeitmessung ausrichten.
- Die stärksten Kandidaten sind Cupwertung als Kernfunktion, Offline-Zeitnahme mit Handys im lokalen WLAN und
  Datenschutz von Anfang an (Abschnitt A).
- Sinnvolle Ergänzungen reichen von Nachmeldung und Kasse am Lauftag bis zu Startwellen und dem Start am Handy
  (Abschnitt B).
- Urkunden, Online-Anmeldung mit Bezahlung, Helferplanung und Chip-Zeitmessung decken andere Lösungen schon gut ab
  (Abschnitt C).
- Für später notiert sind die Ankündigung von Läufern vor dem Ziel, Streckenposten, die Planung mit KI über MCP, direkt
  angebundene Zeitmesssysteme, die Nachmeldung am eigenen Handy, der Hotspot per Knopf, das Protokoll in der Oberfläche, die Neuerungen nach einem Update mit Hinweis auf Spenden, ein Generator für Testdaten, eine Rechteverwaltung und eine geparkte Idee für Volleyballturniere (Abschnitte D bis M).
- Offen sind die Fragen an Vereine und Serien am Ende des Dokuments.

## Leitgedanke

Die etablierten Lösungen setzen auf Cloud, Konten, Gebühren pro Teilnehmer oder Zeitmess-Hardware.
Eine Lücke könnte bei Vereinen liegen, die **einmal im Jahr** einen Lauf mit 50 bis 500
Teilnehmenden ausrichten, **ohne Chip-Zeitmessung**, mit Ehrenamtlichen, die das Werkzeug nur an
diesem einen Tag bedienen.

## Ideen nach Einschätzung

### A. Stärkste Kandidaten

1. **Laufserie/Cup als Kernfunktion statt als Workaround**
   - Mehrere Vereine richten je einen Lauf aus, die Cupwertung entsteht zentral.
   - Regeln konfigurierbar: Punkteschema je Platz in der Altersklasse, beste N aus M Läufen,
     Mindestanzahl Teilnahmen, Doppelstart zählt nur die längere Strecke, Teamwertung.
   - Teilnehmer über Läufe hinweg erkennen (Name, Geburtsjahr, Verein) mit Prüfliste für
     unsichere Treffer.
   - Einspruchsfrist und Versionen des Zwischenstands.
   - Ergebnisse jedes Laufs importierbar, egal womit sie entstanden (CSV/Excel aus RACE RESULT,
     Webscorer usw.).
   - *Warum:* Bei RACE RESULT geht es nur über Importe und Namensabgleich. Viele Serien
     veröffentlichen ihre Wertung offenbar als manuell erstellte PDFs (Beobachtung aus den
     Suchergebnissen, nicht systematisch geprüft).

2. **Offline-Zeitnahme im lokalen WLAN ohne Hardware und Internet**
   - Ein Laptop als Zentrale, beliebig viele Smartphones als Erfassungsstationen über den
     Browser, ohne App-Installation.
   - Zwei-Personen-Verfahren: eine Person tippt Zeiten, eine andere erfasst die Reihenfolge der
     Startnummern. Das System führt beides zusammen und zeigt Abweichungen.
   - Fällt ein Gerät aus, bleiben die Daten auf den anderen erhalten.
   - *Warum:* Die Apps (Webscorer, RaceSplitter) sind auf ein Gerät oder die Cloud ausgelegt,
     RACE RESULT ist nur mit eigener Hardware kostenlos.

3. **Datenschutz von Anfang an**
   - Löschfristen für inaktive Läufer, Einwilligungen pro Zweck (Ergebnisliste, Fotos,
     Cupwertung), Auskunft auf Knopfdruck.
   - Ergebnislisten wahlweise mit Namen, gekürzten Namen oder nur Startnummern.
   - Alle Daten bleiben beim Verein.
   - *Warum:* Steht schon im Lastenheft von 2019 und kommt in keiner recherchierten Lösung als
     eigenes Thema vor.

### B. Sinnvolle Ergänzungen

4. **Nachmeldung und Kasse am Veranstaltungstag**: Nachmeldung per QR-Code am eigenen Handy (Abschnitt I),
   Barzahlung erfassen, Kassenbericht für die Vereinskasse.
5. **Lokale Live-Ergebnisse** über QR-Code im WLAN der Veranstaltung, ohne Internet.
6. **Export für Bestenlisten**: Ergebnisse im Format für LADV oder Landesverbände, damit
   Ergebnisse auf vermessenen Strecken gemeldet werden können. *Bedarf und Formate ungeprüft.*
7. **Plausibilitätsprüfung mit Erklärung**: unrealistische Zeiten, fehlende Zieleinläufe,
   doppelte Startnummern, Läufer in falscher Distanz, jeweils mit Korrekturvorschlag.
8. **Vereinsvorlagen**: Veranstaltung aus dem Vorjahr samt Distanzen, Altersklassen, Gebühren und
   Urkundenlayout mit einem Klick übernehmen.
9. **Start am Handy** (Stand 21.12.2026, eventuell später): eine eigene Rolle in der Zeitnahme-App, mit der die Person am
   Start die Uhr startet. In Stufe 1 startet der Laptop (A-43).
10. **Startwellen** (Stand 21.12.2026, nicht in der ersten Version): ein Wettbewerb startet in mehreren Gruppen mit
    eigener Startzeit, jede Meldung gehört zu einer Welle. Bei kleinen Veranstaltungen selten; bis dahin lassen sich
    Gruppen als eigene Wettbewerbe anlegen.

### C. Eher nicht, weil schon gut abgedeckt

- Urkunden inklusive Download (RACE RESULT, Ready2Race)
- Online-Anmeldung mit Bezahlung (RACE RESULT, WeRace, Ready2Race)
- Helfer- und Schichtplanung (Ready2Race)
- Chip-Zeitmessung (Hardware-Anbieter und Dienstleister); als Möglichkeit für später siehe Abschnitt H

### D. Spätere Idee: Läufer vor dem Ziel ankündigen

Stand 19.12.2026, keine feste Anforderung. Der Eigentümer möchte die Kameraerkennung später testen
und findet den Vorposten interessant. Die Zeitnahme zeigt vorab, welche Startnummern
gleich ankommen. Eine Ankündigung ist nur ein Hinweis und erzeugt nie selbst eine Zeit.
Die Einschätzungen sind technisch begründet, aber noch nicht geprüft.

| Variante | Zusätzliche Hardware | Einschätzung |
|---|---|---|
| Vorposten: Helfer tippt Startnummern einige hundert Meter vor dem Ziel | keine | Favorit, nur eine weitere Rolle in der Zeitnahme-App; braucht dort eine Verbindung. Seit 21.12.2026 Anforderung A-104 in Stufe 1, Teil der gemeinsamen Warteliste (Gesamtdesign 6.4) |
| Prognose aus Rundenzeiten oder Zwischenzeiten | keine | Favorit für Rundenläufe und Stundenlauf |
| Startnummern per Handykamera erkennen | keine | Test in einer späteren Stufe vorgesehen; verdeckte Nummern, Licht und Datenschutz sind offen |
| Bluetooth-Tags | Tag pro Läufer | ungenau bei der Entfernung, Kosten und Aufwand für Ausgabe, Rückgabe und Batterien; Empfang nur mit der Android-App |
| App für Garmin-Uhren | Uhr beim Läufer | erreicht nur einen Teil der Läufer, eigene Entwicklung je Hersteller |

### E. Geparkte Idee: Volleyballturniere

Stand 19.12.2026, spontane Idee mit niedriger Priorität. Erste Einschätzung ohne Recherche: Der
fachliche Kern ist zu verschieden für dieselbe Anwendung. Ein Turnier braucht Mannschaften,
Gruppen, Spielplan, Feldbelegung, Sätze und K.-o.-Runden statt Startnummern, Zeiten und
Altersklassenplätzen. Wiederverwendbar wären Anmeldung und Startgeld, Vereinsverwaltung,
Verschlüsselung, Urkunden, Live-Anzeige, Datensicherung und Auslieferung.

Falls die Idee wieder aufkommt: als separate Turnier-Anwendung, nicht als Teil der
Laufsoftware. Vorher vorhandene Turniersoftware prüfen. Bis dahin keine Verallgemeinerung auf Vorrat.

### F. Spätere Idee: Streckenposten

Stand 21.12.2026, Idee des Eigentümers, keine feste Anforderung. Frühestens nach Stufe 1. Helfer stehen an
Punkten der Strecke, etwa „km 5“, und tippen die Startnummern, die vorbeikommen. Technisch ist das dieselbe
Rolle wie der Vorposten (A-104), nur mit einem Ort. Die Einschätzungen sind technisch begründet, aber nicht geprüft.

- **Wofür:** Zwischenzeiten in der Ergebnisliste, Streckenkontrolle (wer fehlt an einem Posten, hat vermutlich
  abgekürzt), Sicherheit (wer ist noch draußen, wo ist der letzte Läufer, wer hat aufgegeben).
- **Offline zuerst:** Das Handy sammelt ohne Netz und gibt alles ab, sobald der Posten zurück im WLAN am Ziel ist.
  Das kann die Zeitnahme seit dem Durchstich schon. Zwischenzeiten und Kontrolle sind dann erst nach der Rückkehr
  der Posten vollständig; dafür reicht das.
- **Live nur im Serverbetrieb:** „Wer ist noch auf der Strecke?“ geht nur, wenn die Handys über Mobilfunk einen
  Server im Internet erreichen. Der Serverbetrieb ist ohnehin vorgesehen. Im lokalen Betrieb am Laptop gibt es
  diese Variante nicht.
- **Aufwand am Lauftag:** ein Helfer mit Handy je Posten. Startnummern in einer Gruppe abzulesen ist schwierig;
  Lücken an einem Posten dürfen deshalb nie allein zur Disqualifikation führen.

### G. Spätere Idee: Wettkampf mit KI planen (MCP)

Idee des Eigentümers vom 23.12.2026: RunnersDesk bekommt einen Zugang über MCP (Model Context Protocol), eine offene Schnittstelle, über die KI-Assistenten andere Programme bedienen. Wer möchte, plant seinen Wettkampf dann im Gespräch mit einer KI. Die Punkte darunter sind Vorschläge.

- **Freiwillig:** Der Zugang ist ausgeschaltet, bis der Verein ihn einschaltet. Ohne KI fehlt keine Funktion.
- **Mögliche Aufgaben:** Veranstaltung aus dem Vorjahr übernehmen, Wettbewerbe, Startzeiten und Startgelder vorschlagen, Altersklassen prüfen, Ablaufplan und Aushänge entwerfen.
- **Datenschutz:** Was die KI liest, geht in der Regel an deren Anbieter. Der Zugang sollte deshalb keine Personendaten liefern, nur Planung und Summen, zum Beispiel „42 Meldungen über 10 km“.
- **Kontrolle:** Änderungen zeigt die Software zuerst als Vorschlag, ein Mensch bestätigt sie. Während des Laufs bleibt der Zugang zu Zeiten und Ergebnissen lesend oder ganz aus.
- **Voraussetzung:** klar getrennte Schnittstellen für Planung und Zeitnahme. Extra vorbereitet wird dafür jetzt nichts.

### H. Spätere Idee: Zeitmesssysteme direkt anbinden

Gedanke des Eigentümers vom 23.12.2026: Der Weg zu direkt angebundenen Zeitmesssystemen soll offen bleiben, vielleicht irgendwann auch zu einem eigenen System. Beides ist nicht beschlossen.

- **Der Grundsatz bleibt:** Ein Lauf lässt sich immer ohne zusätzliche Hardware mit Handys zeitnehmen. Hardware ist nur ein Angebot für Vereine, die mehr wollen.
- **Heute:** Zeiten aus anderen Systemen kommen als Datei (A-54, [ADR 0020](adrs/0020-fremde-zeiten-per-dateiimport.md)).
- **Möglicher Zwischenschritt:** Der Import von Hand entfällt, wenn RunnersDesk einen Ordner beobachtet und neue Zeiten daraus laufend übernimmt. Ob gängige Systeme laufend in eine Datei schreiben, ist ungeprüft.
- **Direkte Anbindung:** Ein kleiner Baustein je System liefert Zeiten an dieselbe Stelle wie die Handys. Welche Hersteller ihre Schnittstelle offenlegen, ist ungeprüft.
- **Startzeit je Läufer:** Ein elektronisches System muss für jeden Läufer auch die Startzeit erfassen, etwa mit einer Matte an der Startlinie. Daraus ergeben sich zwei Zeiten: brutto ab dem Startschuss, netto ab dem Überqueren der Startlinie. Offiziell ist nach den IWR die Bruttozeit, die Nettozeit darf zusätzlich genannt werden (TR19.25). RunnersDesk bräuchte dafür zu jeder Zeit den Messpunkt (Start, Ziel, unterwegs) und beide Spalten in der Ergebnisliste. Auch beim Dateiimport (A-54) muss klar sein, welche der beiden Zeiten in der Datei steht.
- **Eigenes System:** wäre ein eigenes Projekt mit Hardware, Kosten, Zulassung und Haftung. Vorher müsste klar sein, dass Vereine es brauchen.
- **Was den Weg offen hält:** Zeiten sind Ereignisse mit einer Quelle, und die Auswertung fragt nicht, woher sie kommen (ADR 0006, ADR 0020). Mehr wird dafür jetzt nicht vorbereitet.

### I. Idee: Nachmeldung am eigenen Handy

Gedanke des Eigentümers vom 23.12.2026, noch nicht beschlossen: Läufer scannen am Veranstaltungstag einen QR-Code und geben ihre Daten selbst ein. Die Meldestelle weist nur noch die Startnummer zu und kassiert.

**Ablauf (Vorschlag):**

1. Am Aushang steht ein QR-Code. Der Läufer füllt das Formular aus und schickt es ab.
2. Die Meldung erscheint an der Meldestelle in einer Liste „Angemeldet, noch nicht bezahlt“.
3. Der Läufer nennt dort seinen Namen. Die Meldestelle prüft die Angaben, kassiert und weist die Startnummer zu. Erst dann zählt die Meldung.

Das entspricht dem Ablauf mit Zetteln, nur ohne Abtippen. Wer kein Handy dabeihat, meldet sich weiter direkt an der Meldestelle.

**Wie die Daten zum Laptop kommen.** Der Eigentümer möchte Weg 1, Weg 2 oder beide. Formular und Liste wären gleich, nur die Adresse im QR-Code unterscheidet sich:

| Weg | Dafür | Zu beachten |
|---|---|---|
| **1. WLAN zum Laptop** | Kein Internet nötig, die Daten gehen direkt zum Verein | Läufer müssen erst ins WLAN. Ein Android-Handy erreichte den Laptop im Browser nur mit ausgeschalteten mobilen Daten (Test vom 22.12.2026, ein Gerät). Der Hotspot von Windows erlaubt 8 Geräte (abgefragt am 23.12.2026 auf einem PC), gebraucht wird deshalb ein Router. |
| **2. Server im Internet** | Für Läufer am einfachsten: scannen und ausfüllen | Der Verein braucht einen Server, Läufer und Laptop brauchen Internet. |

- **Geräte des Vereins als Ergänzung zu Weg 1:** Ein Tablet oder Handy liegt an der Meldestelle, schon mit dem WLAN verbunden. Läufer tippen ihre Daten dort ein. So entfallen WLAN-Beitritt und mobile Daten.
- **RunnersDesk-App auf dem Gerät des Vereins** (Gedanke des Eigentümers vom 23.12.2026): Auf einem Android-Tablet kann der Verein die App installieren, die es für die Zeitnahme schon gibt. Sie bekäme dafür eine eigene Aufgabe „Anmeldung“.
  - Die App bindet sich schon heute an das WLAN, auch bei eingeschalteten mobilen Daten (getestet auf einem Handy).
  - Der QR-Code der Meldestelle könnte der App einen Fingerabdruck des Laptop-Zertifikats mitgeben. Dann ginge HTTPS auch mit einem selbst erzeugten Zertifikat, ohne Domain und ohne vorher online zu sein. Das ist ungeprüft.
  - Nach dem Absenden leert sich das Formular, damit der Nächste keine fremden Daten sieht. Das Tablet sollte sich auf die App beschränken lassen, Android bietet dafür das Anheften von Apps.
  - Für das iPad gibt es keine App. Dort bliebe der Browser.
- **Zeitnahme geht vor:** Viele Läufer im WLAN dürfen die Zeitnahme nicht stören. Zu prüfen ist, ob ein zweites WLAN am Router nötig ist.
- **Nur über HTTPS** (Vorschlag des Eigentümers vom 23.12.2026): Das Formular überträgt Namen und Geburtsdatum. Ohne HTTPS bietet die Software die Funktion nicht an und sagt an der Meldestelle, warum. Die Zeitnahme läuft weiter auch über HTTP.
- **Folge für Weg 1:** HTTPS braucht am Laptop ein gültiges Zertifikat und einen Namen, den die Handys auflösen können. Ohne Internet ging das im Test nur mit dem Laptop als Hotspot, also mit höchstens 8 Geräten. Den Namen im Router des Vereins einzutragen, hat der Eigentümer als zu kompliziert ausgeschlossen. Eigene Handys vieler Läufer passen deshalb eher zu Weg 2, für den Laptop bleibt vor allem das Gerät des Vereins. Einzelheiten: [https-im-lokalen-netz.md](https-im-lokalen-netz.md).
- **QR-Codes bei Weg 1:** WLAN-Zugang und Internetadresse passen nicht zusammen in einen Code, den jede Handykamera versteht. Geplant wären zwei Codes nebeneinander: „1. WLAN verbinden“ und „2. Anmelden“. Eine Anmeldeseite, die sich nach dem WLAN-Beitritt von selbst öffnet wie im Hotel, würde den zweiten Code sparen; ob das zuverlässig klappt, ist ungeprüft. Bei Weg 2 reicht ein Code.
- **Weg 2 bei ausgeliehener Veranstaltung:** Das Postfach auf dem Server ([ADR 0025](adrs/0025-server-als-weiterleitung-fuer-zeiten.md)) nimmt bisher bewusst keine Personendaten an. Meldungen müssten dort verschlüsselt liegen, das braucht eine Ergänzung des ADR.
- **Noch zu klären:** Datenschutzhinweis im Formular, Meldung von Kindern durch die Eltern, Schutz vor Scherzmeldungen und wann nicht abgeholte Meldungen gelöscht werden.

Verworfen ist ein Weg, bei dem das Handy des Läufers einen QR-Code zeigt und die Meldestelle ihn scannt. Er weicht nach Einschätzung des Eigentümers zu stark vom gewohnten Ablauf ab.

### J. Spätere Idee: Hotspot des Laptops per Knopf starten

Gedanke des Eigentümers, notiert am 29.12.2026, noch nicht beschlossen: Fehlen Router und WLAN am Ziel, startet ein Knopf in RunnersDesk den Hotspot des Laptops. Ein eigener kleiner Router bleibt die Empfehlung.

| System | Per Knopf möglich? | Stand |
|---|---|---|
| **Windows** | ja | Auf einem Surface Pro 7 startete der Hotspot per Skript ohne Internet und ohne Administratorrechte (Test vom 23.12.2026). Er erlaubt 8 Geräte (abgefragt am 23.12.2026 auf einem PC). |
| **Linux** | wahrscheinlich | Mit NetworkManager reicht [ein Befehl](https://docs.redhat.com/en/documentation/red_hat_enterprise_linux/9/html/configuring_and_managing_networking/proc_configuring-rhel-as-a-wpa2-or-wpa3-personal-access-point_configuring-and-managing-networking), wenn die WLAN-Karte es unterstützt. Welche Rechte nötig sind, ist je nach System verschieden. Nicht getestet. |
| **macOS** | nicht zuverlässig | Laut einer Antwort im [Entwicklerforum von Apple](https://developer.apple.com/forums/thread/759297) gibt es keinen unterstützten Weg, und die Internetfreigabe braucht eine echte Internetverbindung. Nicht getestet. Dort bleibt der Router. |

- **Reihenfolge (Vorschlag):** zuerst nur Windows, und frühestens, wenn der Hotspot in der Generalprobe mit mehreren Handys durchhält (G-01 in den [Handtests](handtests/generalprobe.md)).
- **Überwachen:** Startet RunnersDesk den Hotspot selbst, achtet es auch darauf, dass er an bleibt. Das hat der Eigentümer schon entschieden ([Gesamtdesign](specs/2026-12-18-gesamtdesign-design.md)).
- **Name des Netzes:** Windows nennt den Hotspot zum Beispiel „LAN-Verbindung* 2“, und so steht er auch in der Auswahl „Netzwerk“ beim QR-Code. Hat RunnersDesk ihn selbst gestartet, ließe er sich vermutlich verständlich benennen.
- **Einzelheiten:** Welche Quelle Windows zum Start braucht und wie sich die Abschaltung nach 5 Minuten aussetzen lässt, steht in [https-im-lokalen-netz.md](https-im-lokalen-netz.md), Abschnitt „Hotspot und Router“.

### K. Spätere Idee: Protokoll in der Oberfläche ansehen

Gedanke des Eigentümers, notiert am 30.12.2026, noch nicht beschlossen: Wer den Server betreibt, sieht das Protokoll des Programms direkt in der Oberfläche. Heute steht es nur in Dateien, auf einem Server in der Ausgabe des Containers.

- **Für wen:** eher für das Betreiberkonto als für die Vereinsverwaltung. Das Protokoll gilt für den ganzen Server und enthält auch IP-Adressen; bei mehreren Vereinen dürfte keiner die Einträge der anderen sehen. Das Betreiberkonto ist im [Gesamtdesign](specs/2026-12-18-gesamtdesign-design.md) schon vorgesehen, gehört zu keinem Verein und kann keine Personendaten öffnen. Gebaut ist es noch nicht.

- **Nutzen:** Man sieht zum Beispiel, ob jemand Passwörter durchprobiert, und kann bei einem Fehler nachschauen, ohne Dateien zu suchen.
- **Offen:** wie weit zurück, und wer das Protokoll am Laptop sieht. Dort gibt es kein Betreiberkonto, und der Verein betreibt das Programm selbst.

### L. Spätere Idee: Neuerungen nach einem Update, mit Hinweis auf Spenden

Gedanke des Eigentümers vom 01.01.2027, noch nicht beschlossen: Nach dem Einrichten des Vereins und nach jedem Update zeigt ein Fenster, was neu ist. Es sagt auch, dass RunnersDesk freie Software ist, und erinnert an die Möglichkeit zu spenden. Das soll nicht aufdringlich sein.

- **Nach dem Einrichten:** ein kurzer Willkommenstext mit dem Hinweis auf freie Software und Spenden.
- **Nach einem Update:** alle Neuerungen seit der vorher installierten Version, auch wenn jemand Versionen übersprungen hat. Darunter steht derselbe Hinweis.

Vorschläge dazu:

- **Nicht aufdringlich:** einmal je Version, mit einem Klick geschlossen, der Hinweis auf Spenden in ein bis zwei Sätzen. Keine Wartezeit, keine Wiederholung, und keine Funktion hängt davon ab.
- **Nie im Weg:** nur für die Vereinsverwaltung, nicht am Tag einer Veranstaltung und nie in der Zeitnahme auf dem Handy.
- **Nicht gleich nach dem Einrichten um Spenden bitten:** Dann kennt noch niemand das Programm. Dort steht nur, dass es freie Software ist. Die Bitte kommt mit dem ersten Update oder nach der ersten abgeschlossenen Veranstaltung.
- **Später nachlesen:** Neuerungen und Hinweis stehen dauerhaft unter „Über RunnersDesk“.
- **Ohne Internet:** Der Text kommt mit dem Programm. Nur der Link zum Spenden braucht Internet.
- **Verständlicher Text:** nicht das technische CHANGELOG, sondern kurze Sätze für Ehrenamtliche auf Deutsch und Englisch. CHANGELOG und Release Notes beginnen erst mit der ersten Version, die nicht nur zum Testen gedacht ist ([ADR 0034](adrs/0034-releases-aus-main-per-ci.md)).

Offen:

- Der Link zum Spenden kann zu [GitHub Sponsors](https://github.com/sponsors/HoMS1987) führen, dort ist der Eigentümer schon angemeldet. Ob das für Vereine reicht, ist offen: Wer spendet, braucht ein GitHub-Konto. Was rechtlich und steuerlich gilt, ist ungeprüft.
- Wer sieht das Fenster auf einem Server, den jemand für mehrere Vereine betreibt?

So machen es andere freie Programme (nachgelesen am 01.01.2027):

| Programm | Wann und wie | Was wir daraus lernen |
|---|---|---|
| [KDE Plasma](https://pointieststick.com/2024/08/28/asking-for-donations-in-plasma/) | einmal im Jahr eine kleine Meldung, nach dem Schließen ein Jahr Ruhe, ganz abschaltbar | Die Bitte im Begrüßungsfenster hatte dort laut KDE nichts bewirkt, weil gleich nach dem Einrichten der falsche Zeitpunkt ist. |
| [Arduino IDE](https://github.com/arduino/arduino-ide/pull/2581) | ein Fenster beim ersten Start jeder neuen Version, dazu ein Link im Fenster für das Update | Das kommt der Idee am nächsten. Ein Nutzer beschwerte sich darüber. |
| [Datovka](https://gitlab.nic.cz/datovka/mobile-datovka/-/merge_requests/379) (App) | nach dem Update ein Fenster mit den Neuerungen und einem Link zum Spenden | Beides passt in ein Fenster. |
| [LibreOffice](https://itsfoss.com/news/libreoffice-donation-banner/) | geplant war im März 2026 ein Banner auf der Startseite, nach jedem Update oder einmal im Monat | Einmal im Monat wäre für uns zu oft. |

### M. Spätere Idee: Generator für Testdaten

Gedanke des Eigentümers vom 01.01.2027, noch nicht beschlossen: Zum Testen, zum Beispiel der Geschwindigkeit, legt RunnersDesk auch mehr Teilnehmende und mehr Wettbewerbe an als die 40 Läufer in zwei Wettbewerben des Übungslaufs. Dafür wäre ein Generator gut, den auch der Demo-Modus nutzt.

Vorschläge dazu:

- **Ein Generator für alles:** Übungslauf, Demo-Modus und Geschwindigkeitstests bekommen ihre erfundenen Läufer aus derselben Quelle.
- **Einstellbar:** Anzahl der Teilnehmenden und der Wettbewerbe, dazu der Anteil schwieriger Fälle, etwa fehlende oder gleiche Zeiten, fehlende Jahrgänge und lange Namen.
- **Wiederholbar:** Dieselbe Startzahl ergibt dieselben Daten. Nur so lassen sich zwei Messungen vergleichen und Fehler nachstellen.
- **Eindeutig erfunden:** Die Namen sind aus Vornamen und Wörtern wie „Muster“ oder „Beispiel“ zusammengesetzt, nie aus echten Listen.
- **Auch als Datei:** Der Generator schreibt Meldungen und Zeiten als CSV oder Excel. So lässt sich auch das Einlesen großer Dateien testen.
- **Für Vereine einfach halten:** Der Übungslauf bleibt bei 40 Läufern ohne weitere Fragen. Die Größe wählt nur, wer testet oder den Server betreibt.

Offen:

- Wo startet man ihn: als Befehl des Servers, in der Konfiguration des Demo-Modus oder als Auswahl beim Anlegen des Übungslaufs?
- Welche Größe ist die Obergrenze? Gedacht ist RunnersDesk für Läufe mit 50 bis 500 Teilnehmenden, ein Test darf deutlich darüber liegen.

### N. Spätere Idee: Rechteverwaltung

Idee des Eigentümers vom 01.01.2027, nicht entschieden. Bisher legt das Programm fest, was jede Aufgabe darf ([moderne-funktionen.md](moderne-funktionen.md) hielt vier feste Rollen für ausreichend). Auf einer eigenen Seite könnte der Verein das später selbst ändern, zum Beispiel der Auswertung das Gestalten der Urkunden erlauben.

- **Vorarbeit ist da:** Im Code hat jede Tätigkeit schon ihr eigenes Recht, zum Beispiel Vereine zusammenführen, Name und Logo ändern oder Urkunden gestalten.
- **Einfach halten:** Die Vorgaben passen ohne Zutun. Wer nichts ändert, sieht nur eine Liste der Aufgaben mit ihren Rechten.
- **Niemand sperrt sich aus:** Mindestens eine Person behält alle Rechte.

Offen:

- Gelten eigene Einstellungen für eine Aufgabe oder für eine einzelne Person?
- Brauchen kleine Vereine das überhaupt, oder reicht eine weitere feste Aufgabe?

## Mögliche Positionierung

Eine Option wäre ein Werkzeug für **regionale Laufserien plus Offline-Zeitnahme für kleine
Vereine**: Die Vereine einer Serie nutzen es kostenlos für ihren Lauf, und die Cupwertung entsteht
daraus automatisch. Das wäre ein klarer Unterschied zu den bestehenden Lösungen.

Eine Alternative wäre, die Cupwertung als Beitrag zu Ready2Race umzusetzen. Dagegen spricht, dass
Ready2Race auf Regatten und Vereinsmeldungen ausgelegt ist.

## Offene Fragen an Vereine und Serien

- Womit wird heute gemessen und ausgewertet, und was kostet es?
- Wie entsteht die Cupwertung heute, und wie viel Handarbeit steckt darin?
- Gibt es Internet am Ziel?
- Wer bedient die Software am Veranstaltungstag?
