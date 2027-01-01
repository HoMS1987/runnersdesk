# Oberfläche

Stand: 01.01.2027. Anforderungen an Aufbau und Verhalten der Verwaltungsoberfläche und der Zeitnahme am Handy und Tablet. Farben, Icon und Animation stehen in
[erscheinungsbild.md](erscheinungsbild.md). Kennzeichnung: **[E]** vom Eigentümer entschieden oder bestätigt,
**[V]** Vorschlag, **[O]** offen.

## Auf einen Blick

- Die Oberfläche ist schlicht und gut strukturiert, zeigt je nach Rolle nur, was gebraucht wird, und dreht sich um die
  geöffnete Veranstaltung **[E]** (Abschnitte „Grundsätze“ und „Aufbau“).
- Ein „?“ erklärt jede Seite, und jede Oberfläche hat einen Dialog „Über RunnersDesk“ mit Version, Lizenz und Link
  zum Quellcode **[E]**.
- Anzeige-Einstellungen gibt der Verein vor, jede Person kann abweichen; was Ergebnisse oder Daten betrifft, stellt nur
  der Verein ein **[E]**.
- Die Zeitnahme am Handy zeigt nur Startnummern und Zeiten: Nummern werden zu Kacheln, ein Tipp nimmt die Zeit, mehrere
  Geräte teilen sich eine Warteliste **[E]**.
- Der Aufbau des Zeitnahme-Bildschirms bleibt fest, damit kein Knopf unter dem Finger wandert **[E]**; in der
  Android-App bleibt der Bildschirm an, über HTTPS soll er es auch im Browser.
- Beim Stundenlauf zählt jedes Handy eine feste Nummerngruppe, die der Verein am Laptop zuweist **[E]**; die Details
  warten auf die Rückmeldung des Vereins.
- Der Start erfolgt am Laptop ohne Rückfrage, mit „Rückgängig“ und „Startzeit korrigieren“ **[V]**.
- Im Übungsmodus probiert der Verein alles mit erfundenen Läufern aus; er lässt sich ganz ausschalten **[E]**
  (Abschnitt „Übungsmodus und Online-Demo“).
- Ein Demo-Modus für den Server setzt sich alle paar Stunden zurück und sagt das auf jeder Seite; er kommt später
  (Abschnitt „Übungsmodus und Online-Demo“).
- Am Ende stehen die Begriffe, die überall gleich verwendet werden, und Skizzen.

## Grundsätze

- Modern heißt: nicht bunt, nicht überladen, gut strukturiert. Man behält immer den Überblick über das Angezeigte **[E]**.
- Einfach zu bedienen und möglichst selbsterklärend, unterstützt durch Hilfetexte und ein integriertes Handbuch **[E]**.
- Eine Tabelle pro Ansicht. Ausnahme ist der direkte Vergleich zweier Datensätze, z. B. Zeiten und Startnummern **[E]**.
- Je nach Rolle ist nur sichtbar, was gebraucht wird **[E]**. Eine Person kann mehrere Rollen haben und sieht dann alles,
  was dazugehört. Die Hilfe nennt die Rolle, die eine ausgeblendete Funktion sehen darf **[V]**.
- Farbe steht nur dort, wo sie etwas bedeutet oder wo man klicken soll. Rot bleibt der Marke vorbehalten, Schaltflächen
  sind dunkelblau, Hinweise gelb mit Symbol und Text **[V]**.

## Aufbau

- Alles dreht sich um die geöffnete Veranstaltung **[E]**. Links steht der Ablauf: Übersicht, Vorbereiten, Anmeldung,
  Lauftag, Auswertung, Abschluss. Er dient der Orientierung, man kann jederzeit springen.
- Die Übersicht zeigt, was noch zu tun ist, und führt mit einem Klick dorthin. Außerhalb einer Veranstaltung steht oben die nächste, die ansteht, sonst die letzte nicht abgeschlossene **[V]**.
- Wer von dort in eine Liste springt, sieht sie gleich passend gefiltert: „Nummern vergeben“ zeigt die Meldungen ohne
  Startnummer, „Liste ansehen“ die offenen Zahlungen **[E]**. Der gesetzte Filter ist sichtbar und lässt sich abwählen.
- Läuferdatei und Einstellungen liegen außerhalb der Veranstaltung.
- Verbundene Handys, noch nicht übertragene Zeiten und die letzte Sicherung sind immer sichtbar **[V]**; die Sicherung nur für Angemeldete. In der Kopfzeile führt ein Klick darauf zur passenden Seite.
- Bricht die Verbindung zum Server ab, steht das auf jeder Seite, bis sie wieder da ist **[V]**. Sonst sähen alte Zeiten so aus, als käme niemand mehr ins Ziel.
- Das Icon von RunnersDesk steht immer ganz oben links. Das Vereinslogo kommt direkt daneben, mit dem Vereinsnamen anstelle des Schriftzugs „RunnersDesk“ **[E]**, 24.12.2026. Es kommt zusammen mit den Vereinsfarben (A-67):
  - Das Logo ist höchstens so hoch wie das Icon, breite Logos werden verkleinert. In schmalen Fenstern entfällt der Vereinsname.
  - Im dunklen Design bekommt es eine weiße Fläche, damit es immer zu erkennen ist.
  - „RunnersDesk“ bleibt im Fenstertitel und im Dialog „Über RunnersDesk“.
  - Auf Listen und der Live-Anzeige steht das Vereinslogo groß und das Icon von RunnersDesk klein am Rand.
- In schmalen Fenstern stehen Logo, Vereinsname und die Knöpfe zum Sperren, für Menü und Hilfe in der ersten Zeile, die Knöpfe rechts wie am Laptop **[E]**, 25.12.2026. Der Zustand (Geräte, Sicherung, Uhrzeit) steht darunter.
- Als Knöpfe stehen oben rechts nur Schloss, Menü ☰ und „?“ **[E]**, 24.12.2026. Das Schloss sperrt sofort. Im Menü stehen die angemeldete Person mit ihren Aufgaben, Einstellungen (Zahnrad), „Über RunnersDesk“ und Abmelden ([Entwurf zur Anmeldung](specs/2026-12-24-anmeldung-design.md)). Am Laptop selbst steht darunter „RunnersDesk beenden“ **[E]**, 25.12.2026.
- Gesperrt zeigt die Seite oben eine Leiste „Gesperrt. Zeiten laufen weiter, Namen sind ausgeblendet.“ mit dem Knopf „Entsperren“. Übersicht und Zeitnahme bleiben, Einstellungen und alles zum Ändern verschwinden **[E]**, 24.12.2026. Entsperrt dieselbe Person, steht sie wieder auf der Seite von vorher, und eine halb eingetippte Meldung ist noch da **[V]**.
- Eine Meldung über etwas Erledigtes verschwindet nach einigen Sekunden von selbst **[E]**, 01.01.2027. Wie lange sie steht, hängt von der Länge des Textes ab: bei „Kim ist gespeichert.“ knapp 6 Sekunden. Solange die Maus darauf zeigt oder ihre Taste den Fokus hat, bleibt sie **[V]**. Sie verschwindet auch mit der Seite, zu der sie gehört, und beim Sperren **[V]**.
- Was nicht geklappt hat oder worauf jemand reagieren muss, bleibt stehen, bis es geschlossen wird **[E]**, 01.01.2027.
- Zwischen hell und dunkel wechselt ein Eintrag mit Sonne oder Mond im Menü **[E]**, 24.12.2026. Er zeigt, wohin er wechselt. Ohne eigene Wahl gilt die Einstellung des Geräts ([ADR 0021](adrs/0021-helles-und-dunkles-design.md)).
- Die Navigation zeigt nur Seiten, die es schon gibt **[E]**, 24.12.2026. Außerhalb einer Veranstaltung sind das Übersicht, Veranstaltungen und Zeitnahme, in einer Veranstaltung bisher Übersicht, Vorbereiten und Anmeldung ([ADR 0042](adrs/0042-rahmen-der-verwaltung.md), [Entwurf zu den Seiten](specs/2026-12-30-seiten-testlauf-design.md)).

## Bildschirmgrößen

Die Software läuft vor Ort auf einem Notebook, später vielleicht auch auf einem Tablet. Auf großen Monitoren sollen keine
großen leeren Flächen entstehen **[E]**. Umsetzung **[V]**:

| Gerät | Verhalten |
|---|---|
| Notebook | Maßstab für jede Ansicht: nutzbar sind etwa 1280 × 590 Bildpunkte (Full HD bei 150 % Skalierung, abzüglich Taskleiste und Browserleisten, geschätzt) |
| Tablet | gleiche Ansichten mit größeren Tippflächen, Details klappen wie am Notebook auf |
| Großer Monitor | mehr Spalten und Zeilen, Details stehen fest neben der Liste |

Auf dem Notebook klappen Details unter der angeklickten Zeile auf, statt die Liste zu verdecken **[E]**.

## Listen

- Die Meldeliste lässt sich nach offener Bezahlung filtern **[E]**, außerdem nach Strecke und fehlender Startnummer. Die Filter
  sind kombinierbar **[V]**.
- Ein Klick auf eine Spaltenüberschrift sortiert, der zweite kehrt die Reihenfolge um, der dritte stellt die
  Standardsortierung wieder her **[E]**.
- Die Standardsortierung ist der Name, einstellbar nach Nachname oder Vorname. Jede Person stellt das für sich ein **[E]**.
- Der Verein kann dafür einen Ausgangswert festlegen (Idee des Eigentümers). Er gilt für alle, die selbst nichts eingestellt haben.
  Ausgeliefert wird die Software mit „Nachname“ **[V]**.
- Die Schreibweise folgt der Einstellung: „Mertens, Anna“ oder „Anna Mertens“ **[V]**.
- Der Abgleich am Ziel bleibt in der Reihenfolge des Einlaufs, weil Zeiten und Startnummern darüber zusammenfinden **[V]**.

## Hilfe

- Ein anklickbares „?“ erklärt die jeweilige Seite und einzelne Begriffe, auch auf Geräten ohne Maus **[E]**.
  Tooltips gibt es nur als Ergänzung, Wichtiges steht sichtbar da.
- Das Handbuch ist ohne Internet verfügbar und öffnet sich an der passenden Stelle **[V]**.
- Jede Oberfläche, also Laptop, Server und Zeitnahme am Handy, hat einen Dialog „Über RunnersDesk“ mit Version, Lizenz
  und einem Link zum Quellcode **[E]**, 21.12.2026. Die AGPL verlangt den Link für Nutzer, die die Software über das
  Netz verwenden (`LICENSING.md`, ADR 0033). Eingebaut am 24.12.2026.
  Inhalt **[E]**, 22.12.2026: Logo und Name, Version, in der Zeitnahme zusätzlich die Version des Servers;
  „© 2026 The RunnersDesk authors“ wie in `LICENSING.md`; „Freie Software unter der Lizenz AGPL-3.0-or-later. Ohne
  jede Gewährleistung, siehe Lizenz.“; der Hinweis, dass Name und Logo nicht unter der Lizenz stehen; Knöpfe
  „Quellcode ansehen“ (Seite zur Version), „Lizenztext“ (mitgeliefert, auch offline) und „Verwendete Bibliotheken“
  (Liste mit Lizenzen, beim Bauen erzeugt). Er öffnet sich überall über das Menü ☰ und nie von selbst **[V]**. Skizze im Artifact „RunnersDesk Oberfläche Skizzen“.
- Einzelheiten zum Dialog „Über RunnersDesk“ **[V]**, 24.12.2026:
  - Lizenztext und Bibliotheken öffnen sich im selben Dialog, mit „Zurück“. „Schließen“ ist in jeder Ansicht zu sehen, ein Tipp genügt.
  - In der Zeitnahme läuft das Senden weiter, während der Dialog offen ist. Die Version des Servers fehlt einfach, wenn er nicht erreichbar ist.
  - „Quellcode ansehen“ führt bei einem Release zum Tag dieser Version, bei jedem anderen Stand zum genauen Commit. Die Adresse steht nur in `Directory.Build.props` (`SourceCodeUrl`). Wer eine geänderte Fassung betreibt, trägt dort die eigene ein.
  - Die Liste der Bibliotheken nennt nur, was ausgeliefert wird: in der Verwaltung die Pakete der Seite und des Servers, in der Zeitnahme die der Seite und in der Android-App auch deren Bibliotheken. Fehlt zu einer Bibliothek der Lizenztext, bricht der Bau ab.

## Verhalten

Vorschläge **[V]**:

- Änderungen werden sofort gespeichert und lassen sich rückgängig machen. Nachgefragt wird nur, wenn etwas endgültig ist.
- Fehlermeldungen sagen, was zu tun ist.
- Barrierefrei von Anfang an, Maßstab [WCAG 2.2](https://www.w3.org/TR/WCAG22/) Stufe AA **[E]**, 23.12.2026 (A-119): ausreichender Kontrast, alles mit der Tastatur erreichbar, Beschriftungen für Bildschirmleser. Einzelheiten **[V]**, 30.12.2026:
  - Der erste Druck auf Tab bietet in der Verwaltung „Zum Inhalt“ an und überspringt damit Kopfzeile und Navigation.
  - Der Fokus geht nie verloren: Nach dem Schließen eines Dialogs oder Felds steht er wieder auf dem Knopf, der es geöffnet hat, nach einem Seitenwechsel auf der neuen Seite, nach einer falschen Eingabe im falschen Feld.
  - Knöpfe, die sich in einer Liste wiederholen, nennen Bildschirmlesern auch den Eintrag, zum Beispiel „Umbenennen: Gerät 1“.
  - Die Zeitnahme sagt Bildschirmlesern jede gespeicherte Zeit an.
  - Auch bei 400 % Vergrößerung muss niemand seitlich scrollen, und der Kontrastmodus von Windows wird unterstützt.
  - Browsertests messen jede Seite mit axe-core in hellem und dunklem Design. Was sie nicht sehen, steht in den [Handtests zur Bedienung](handtests/bedienung.md).
- Für draußen: große Tasten, starker Kontrast, Schnelleingabe am Laptop komplett per Tastatur.

## Einstellungen

- Anzeige-Einstellungen wie Sortierung, Design und Sprache: Der Verein gibt einen Ausgangswert vor, jede Person kann für sich
  abweichen **[E]**. Ändert der Verein den Ausgangswert, bleibt eine eigene Wahl erhalten.
- Was Ergebnisse oder Daten betrifft, z. B. Altersklassen, Startgebühren und Löschfristen, stellt nur der Verein ein **[E]**.
- Unter „Wertung“ stellt der Verein ein, wie Zeiten gerundet werden. Voreingestellt ist die Leichtathletikregel, das „?“ daneben erklärt sie **[E]** ([ADR 0037](adrs/0037-zeiten-runden-und-plaetze.md)).
- Aufbau **[V]**: Die Einstellungen erreicht man oben rechts über das Menü ☰ **[E]**, 24.12.2026, weil sie außerhalb der Veranstaltung
  liegen. Links stehen die Bereiche „Für mich“, „Verein“, „Anzeige für alle“, „Wertung“, „Datenschutz“, „Benutzer“, „Sicherung“ und
  „Betrieb“. Je nach Rolle sind nur die passenden Bereiche zu sehen.
- Ein Bereich kann Unterpunkte haben **[E]**, 24.12.2026. Sie klappen unter dem gewählten Bereich auf, immer nur in einem Bereich zugleich, damit die Spalte kurz bleibt. Ein Bereich mit nur einer Seite hat keine Unterpunkte.
- „Für mich“ bietet je Wert „Wie Verein (…)“ und die eigenen Möglichkeiten an. Unter „Anzeige für alle“ steht bei jedem
  Ausgangswert, wie viele Personen eine eigene Wahl haben **[V]**.
- „Benutzer“ hat die Unterpunkte „Benutzer“ und „Passwörter und Sperren“. Auf der zweiten Seite steht der Schalter, ob ein gesperrter Computer neue Geräte verbindet. Hier erhöht die Vereinsverwaltung die Mindestlänge für Passwörter und kann Vorgaben zu Groß- und Kleinbuchstaben, Zahlen und Sonderzeichen sowie einen regelmäßigen Wechsel einschalten. Daneben steht, warum beides nicht empfohlen ist **[E]** (A-112).
- „Verein“: Name und Logo, Hauptfarbe und optional eine Zweitfarbe, je mit Farbwähler und genauem Farbwert, dazu „Aus Logo
  übernehmen“. Daneben eine Vorschau der Ergebnisliste **[E]**. Die Schrift auf der Vereinsfarbe wählt die Software
  selbst (Weiß oder Dunkel), eine freie Textfarbe gibt es nicht **[E]**. Gebaut sind Name, Logo und Hauptfarbe, die Zweitfarbe kommt
  später **[E]**, 01.01.2027.
- „Urkunden“ steht unter „Verein“ und verwaltet die eigenen Vorlagen **[E]**, 01.01.2027. Gestaltet wird auf einer eigenen Seite, Einzelheiten stehen im [Entwurf zu den Seiten](specs/2026-12-30-seiten-testlauf-design.md), Abschnitt „Eigene Urkunden“.
- Was zu einer einzelnen Veranstaltung gehört, z. B. Wettbewerbe, Startzeiten und Gebühren, steht unter „Vorbereiten“ in
  der Veranstaltung, nicht in den Einstellungen **[V]**.
- Betriebswerte aus `runnersdesk.toml` (Port, Adresse, Ordner) stehen unter „Betrieb“: lokal änderbar mit dem Hinweis
  „Neustart nötig“, wo das zutrifft, auf dem Server nur zur Ansicht mit Herkunft der Werte **[E]**
  ([ADR 0024](adrs/0024-konfigurationsdateien-in-toml.md)).

## Übungsmodus und Online-Demo

### Übungsmodus

Skizzen 16 und 17 angenommen am 01.01.2027 **[E]**, gebaut. Ein Übungslauf mit 40 erfundenen Läufern in zwei Wettbewerben, um Meldungen, Zeiten, Listen und Urkunden vorher durchzuspielen.

- **Nur einer [E]:** Es gibt höchstens einen Übungslauf. „Von vorn beginnen“ legt ihn neu an.
- **Im normalen Betrieb unsichtbar [E]:** Erfundene Läufer stehen nicht in der Läuferdatei und werden nirgends vorgeschlagen, auch nicht ihre Vereine. Umgekehrt schlägt der Übungslauf keine echten Personen vor. Auch wer im Übungslauf von Hand eingetippt wird, bleibt dort.
- **Gekennzeichnet [E]:** Über jeder Seite des Übungslaufs steht „Übung. Alle Läufer sind erfunden.“ Listen und Urkunden tragen auf jeder Seite schräg das Wort „Übung“.
- **Abschaltbar [E]:** Unter „Einstellungen“, „Übungsmodus“ verschwindet er ganz aus der Oberfläche. Gibt es dann noch einen Übungslauf, wird er nach einer Rückfrage gelöscht **[E]**, 01.01.2027.
- **Zeiten:** „Erfundene Zeiten eintragen“ füllt sie sofort ein. Wer das Einlesen üben möchte, lädt die Übungsdatei herunter. Zwei Läufer haben keine Zeit und zwei dieselbe, damit es offene Fälle zu klären gibt.
- **Wer was darf [V]:** Anlegen, neu beginnen, löschen und ausschalten kann die Vereinsverwaltung. Zeiten eintragen kann auch die Auswertung.
- **Nebenbei [V]:** Die allgemeine Übersicht führt nie zum Übungslauf, und er allein ist kein Grund, an eine Sicherung auf einem USB-Stick zu erinnern. In Sicherungen ist er enthalten.
- **Zeitnahme mit dem Handy:** Sie gehört noch zu keiner Veranstaltung. Üben lässt sie sich deshalb nur getrennt vom Übungslauf.

### Demo-Modus auf dem Server

Idee des Eigentümers vom 23.12.2026, zum Vorstellen der Software. Er kommt später und nutzt dieselben erfundenen Daten wie der Übungsmodus.

- Wer den Server betreibt, schaltet den Demo-Modus ein und legt Benutzer und Passwort für die Besucher fest **[E]**.
- Das geht nur in der Konfiguration des Servers: in `runnersdesk.toml`, über Umgebungsvariablen oder in den Werten des Helm-Charts. Das gilt für den Schalter und alle zugehörigen Werte. Die Oberfläche und ihre Schnittstellen bieten keinen Weg, sie zu ändern, für keine Rolle **[E]**.
- Eine Änderung gilt erst nach einem Neustart des Servers. Unter „Betrieb“ steht nur, dass der Demo-Modus an ist **[V]**.
- Der Server setzt sich alle paar Stunden selbst zurück **[E]**. Vorschlag: alle 4 Stunden, in der Konfiguration änderbar **[V]**.
- Jede Seite zeigt, dass es eine Demo ist und nichts dauerhaft gespeichert wird **[E]**. Dazu stehen dort die Uhrzeit des nächsten Zurücksetzens und die Bitte, keine echten Namen einzugeben **[V]**. Die Anmeldeseite zeigt Benutzer und Passwort gleich an **[V]**.
- Beim Zurücksetzen wird alles gelöscht und mit den erfundenen Daten neu angelegt, auch die Zeiten auf den verbundenen Handys. Wer gerade arbeitet, sieht kurz vorher einen Hinweis **[V]**.
- **Schutz echter Daten [V]:** Der Demo-Modus hat eine eigene Datenbank und startet nicht, wenn darin Daten liegen, die er nicht selbst angelegt hat.
- **Gesperrt [V]:** Passwort und Benutzer ändern, Dateien und Logos hochladen, E-Mails verschicken. Sonst sperrt ein Besucher die anderen aus oder hinterlässt unerwünschte Inhalte.
- **Gemeinsam genutzt [V]:** Alle Besucher sehen dieselben Daten, auch was andere eintippen. Für eine Vorführung reicht das. Ein eigener Bereich je Besucher wäre angenehmer, ist aber deutlich mehr Aufwand und kommt nur bei Bedarf.
- Weil Besucher trotz des Hinweises echte Namen eintippen können, braucht eine öffentliche Demo eine Datenschutzerklärung. Sicherungen der Demo-Datenbank werden nicht angelegt **[V]**.

## Zeitnahme am Handy und Tablet

Die Zeitnahme ist eine eigene, schlichte Web-App ([ADR 0006](adrs/0006-zeitnahme-als-eigene-web-app.md)) für Handy und
Tablet. Sie zeigt keine Namen, nur Startnummern und Zeiten.

- Startnummern lassen sich eintippen, sobald die Läufer in Sicht sind. Jede Nummer steht dann als Kachel bereit; ein Tipp
  auf die Kachel nimmt die Zeit **[E]**.
- Die bisherigen Einträge stehen mit Startnummer und Zeit in einer Liste. Dort lässt sich eine falsche Nummer korrigieren
  **[E]**. Weitere Korrekturen: Eintrag streichen, zwei Einträge tauschen, letzten Tipp rückgängig machen. Jede Korrektur ist
  ein eigener Eintrag, nichts wird gelöscht **[V]**.
- Die Taste „Zeit ohne Nummer“ nimmt sofort eine Zeit, auch wenn die Nummer noch nicht eingetippt oder nicht lesbar ist.
  Die Nummer wird in der Liste nachgetragen **[V]**.
- Ein Bildschirm für alle Verfahren **[E]**: Wer allein arbeitet, tippt Nummern und Kacheln. Beim Zwei-Personen-Verfahren
  tippt eine Person nur „Zeit ohne Nummer“, die andere nur die Nummern in Einlaufreihenfolge.
- Mehrere Geräte teilen sich eine Warteliste **[E]**: Was ein Vorposten oder ein Zeitnehmer eintippt, erscheint auf allen
  Handys am Ziel in der Reihenfolge der Eingabe. Wird eine Kachel angetippt, verschwindet sie auf allen Geräten. Ohne
  Verbindung arbeitet jedes Handy mit seiner eigenen Liste weiter.
- Ein Handy kann auf einen oder mehrere Wettbewerbe beschränkt werden und zeigt dann nur deren Kacheln **[E]**. Die
  Auswahl nennt je Wettbewerb, wie viele Läufer noch unterwegs sind. Ohne Einstellung sieht jeder alle **[V]**.
- Sind alle gestarteten Läufer eines Wettbewerbs erfasst, melden die Geräte das. Ein Gerät, das auf diesen Wettbewerb
  beschränkt ist, bietet an, bei allen zu helfen oder gezielt einen weiteren Wettbewerb dazuzunehmen **[E]**.
  Als gestartet gilt jede Meldung mit Startnummer ohne den Status „nicht angetreten“ oder „aufgegeben“ **[V]**.
- Statt eines Handys kann auch ein Tablet die Zeiten nehmen **[E]**. Im Querformat stehen die Warteliste mit größeren
  Kacheln links, Einträge und Zahlenfeld rechts **[V]**.
- Kacheln bleiben an ihrem Platz, bis eine Lücke gefahrlos geschlossen werden kann, damit bei dichtem Einlauf kein Tipp die
  falsche Nummer trifft. Im Feldtest zu prüfen **[V]**.
- Der Aufbau des Bildschirms bleibt fest: Der Platz für die Kacheln wächst und schrumpft nicht mit ihrer Zahl, damit kein
  Knopf unter dem Finger wandert **[E]**. Wer mehr Einträge sehen will, öffnet die Liste mit „Alle zeigen“ in einer
  Vollansicht über der Warteliste **[E]**. „Zeit ohne Nummer“ und das Zahlenfeld bleiben dabei erreichbar, der Knopf zurück
  nennt die Zahl der wartenden Kacheln **[V]**. Auf dem Tablet ist genug Platz, dort gibt es keine Vollansicht **[V]**.
- Warnung schon beim Eintippen: Nummer nicht vergeben (A-56) oder schon im Ziel **[V]**.
- Eigenes, großes Zahlenfeld statt der Handy-Tastatur, Hochformat, mit einer Hand bedienbar, starker Kontrast für die
  Sonne **[V]**.
- Selten Gebrauchtes steht im Menü ☰ oben rechts, wie in der Verwaltung: „Protokoll zur Fehlersuche“ und „Über RunnersDesk“ **[V]**, 30.12.2026. Beides liegt als Fenster über der Seite, Zeiten werden währenddessen weiter gesendet.
- Statuszeile: verbunden oder nicht, Zahl der noch nicht übertragenen Zeiten, Uhr abgeglichen **[V]**.
- Unter der Kopfzeile läuft die gelaufene Zeit jedes gestarteten Wettbewerbs, nur zur Information **[E]**. Ist das Gerät
  auf einen Wettbewerb beschränkt, steht dort nur dessen Zeit, größer **[V]**. Wettbewerbe, deren Läufer alle im Ziel
  sind, fallen weg; vor dem Start steht nichts **[V]**. Die Uhrzeit zeigt das Gerät ohnehin selbst.
- Ein Stoppuhr-Knopf in der Kopfzeile klappt die Zeile ein und aus **[E]**; das Gerät merkt sich die Wahl **[V]**.
- Einträge zeigen die gelaufene Zeit, nicht die Uhrzeit **[E]**. Ist der Wettbewerb noch unbekannt, etwa bei „Nummer
  fehlt“ und mehreren laufenden Wettbewerben, steht dort die Uhrzeit mit dem Zusatz „Uhr“ **[V]**.
- Der Bildschirm darf sich während der Zeitnahme nicht sperren. In der Android-App bleibt er an, solange sie im
  Vordergrund ist (Handtest 21.12.2026). Über einfaches HTTP im WLAN kann der Browser das nicht
  verhindern (Test vom 21.12.2026 mit Edge auf Android und Safari auf iOS: weder Wake Lock noch stummes Video). Für
  Handys ohne App, also vor allem iPhones, erscheint am Laptop ohne Internet deshalb vor Beginn ein Hinweis, die automatische Sperre so lang wie möglich zu stellen **[V]**.
  Manche Android-Handys erlauben kein „Nie“, sondern z. B. höchstens 1 Stunde. Weil jeder Tipp die Zeit neu startet,
  zählen nur ruhige Phasen. Der Hinweis nennt auch den Stromsparmodus, der die Sperrzeit verkürzt, und für iPhones den
  Geführten Zugriff als Ausweg bei Diensthandys mit fester Sperrzeit **[V]**. War der Bildschirm doch aus, sagt das Handy danach Bescheid und erinnert an die Einstellung
  **[V]**.
- Kommt die Seite über HTTPS, hält sie den Bildschirm selbst an, auch im normalen Browser-Tab. Der Browser
  hebt das beim Wechsel in eine andere App auf, deshalb fordert die Seite es bei der Rückkehr und beim nächsten Tippen
  neu an. Die Statuszeile sagt, ob der Bildschirm an bleibt; sonst nennt sie die automatische Sperre **[V]**. Auf einer Prüfseite
  blieb der Bildschirm so an (Edge auf Android, 22.12.2026), in der Zeitnahme selbst und auf dem iPhone ist es noch
  nicht getestet **[O]**.
- Über HTTPS lässt sich die Zeitnahme als Web-App installieren („Zeitnahme“ auf dem Startbildschirm). Das ist
  freiwillig, der QR-Code genügt **[V]**.
- Die Zeit entsteht, sobald der Finger den großen Knopf berührt, nicht erst beim Loslassen **[E]**, 29.12.2026. So geht kein Tipp verloren, wenn der Finger verrutscht. Wer auf dem Knopf zu scrollen beginnt, nimmt dafür eine Zeit zu viel; die Seite bewegt sich dabei nicht.
- In Safari auf iPhone und iPad schlägt ein Hinweis unter dem Knopf vor, die Seite auf den Home-Bildschirm zu legen
  **[E]**. Nur dort speichert das iPhone die Zeiten dauerhaft, und nur mit eigenem Speicher: Zeiten aus Safari sind in
  der Web-App nicht zu sehen (Handtest 22.12.2026). Der Hinweis erscheint deshalb nur vor der ersten Zeit, nur über
  HTTPS, lässt sich schließen und hält niemanden auf.
- Auf Android fragt die Zeitnahme nach dem Scannen: „Im Browser starten“, „App installieren“ oder „In der App öffnen“ **[V]**. Der Browser steht oben, weil er sofort geht. Die Seite ist dahinter schon verbunden. Die Wahl kommt nur beim Öffnen über den QR-Code und nicht, wenn in diesem Tab schon Zeiten genommen wurden oder noch Zeiten warten. Eine halbe Sekunde nach dem Schließen zählt ein Tipp auf „Zeit“ nicht, damit ein Doppeltipp keine Zeit erzeugt; sobald auf dem Gerät Zeiten gespeichert sind, zählt jeder Tipp sofort **[V]**. Später geht es über den Hinweis unter dem Knopf.
- Die Android-App braucht ab Android 17 die Erlaubnis für Geräte im WLAN. Fehlt sie und liegt der Server im lokalen Netz,
  erklärt ein Hinweis unter dem Knopf den Grund; erst nach „Weiter“ fragt das Handy **[E]**. Nach einer Ablehnung bietet
  der Hinweis „Noch einmal fragen“ oder „Einstellungen öffnen“ an **[V]**. Zeiten nehmen geht immer, auch ohne Erlaubnis.
- Die Rundenzählung beim Stundenlauf hat einen eigenen Abschnitt, siehe unten.

## Runden zählen beim Stundenlauf

- Ein Handy zählt einen festen Teil der Läufer, z. B. 401 bis 422. Jeder Läufer ist eine Kachel mit Nummer, Zahl der
  Runden und der Zeit seit der letzten Runde; ein Tipp zählt eine Runde **[V]**.
- Alle Läufer eines Handys stehen gleichzeitig auf dem Bildschirm, in vier Spalten, bis 22 Läufer pro Handy. Keine
  Reiter für mehrere Bereiche, weil ein Wechsel die Nummern unter dem Finger austauscht **[E]**. Mehr Läufer bedeuten
  ein weiteres Handy. Beim letzten Stundenlauf des ersten Vereins starteten 44, also zwei Handys
  ([vereine-und-cups.md](vereine-und-cups.md)).
- „Andere Nummer …“ öffnet ein Zahlenfeld für Läufer, die ein anderes Handy zählt; die Runde zählt wie jede andere
  **[E]**. Zählen zwei Handys dieselbe Nummer kurz hintereinander, gilt das als eine Runde **[V]**.
- Die Kacheln bleiben in fester Reihenfolge nach Nummer und verschieben sich nie, wie bei der Zeitnahme **[V]**.
- Wer vor weniger als einer Minute gezählt wurde, ist hell. Ein Tipp darauf zählt erst nach „Trotzdem zählen“, damit ein
  versehentlicher Doppeltipp keine Runde erzeugt **[V]**. Jede gezählte Runde lässt sich rückgängig machen **[V]**.
- „Zuletzt gezählt“ listet die letzten Runden mit gelaufener Zeit **[V]**. Jede Runde wird mit ihrer Zeit gespeichert,
  so lassen sich Zählungen später nachprüfen **[V]**.
- Nach dem Ende stehen die Läufer still. Das Handy zeigt dann „Reststrecke“: Zeile antippen, Meter seit der letzten
  vollen Runde eintippen, das Handy springt zur nächsten Zeile ohne Eintrag. Mehr als eine Runde wird abgelehnt **[V]**.
- Eine Markierung „aufgehört“ gibt es nicht: Wer vor Ablauf der Stunde aufhört, behält seine bisher gelaufenen Runden
  **[E]**. Eine nicht eingetragene Reststrecke zählt als 0 m **[V]**.
- Die Nummerngruppen legt der Verein zentral am Laptop fest, und jedes Handy bekommt seine Gruppe zugewiesen, nicht auf
  Zuruf zwischen den Helfern **[E]**, 22.12.2026. Wie der Laptop die Gruppen vorschlägt, z. B. in gleich großen Blöcken
  beim Verbinden, ist offen **[O]**.
- Ergebnis einer Recherche vom 22.12.2026, als Vorschlag bis zur Rückmeldung des Vereins **[V]**:
  - Feste Gruppen je Zähler sind üblich. Das Formular zur Rundenkontrolle von Swiss Athletics hat eine Spalte je
    Startnummer, ein Zähler ist für feste Nummern zuständig
    ([Swiss Athletics](https://www.swiss-athletics.ch/fileadmin/user_upload/www.swiss-athletics.ch/wettkaempfe/Wettkampfsupport/Reglemente_und_Unterlagen/Datenblaetter/DB_Stadion_Protokolle/Rundenkontrolle_Stadion__08.01.2026_.pdf)).
  - „Andere Nummer“ bleibt auf jedem Handy möglich. Erfassen zwei Handys dieselbe Nummer kurz hintereinander, zählt das
    als eine Runde. RaceSplitter zählt im Rundenmodus jede Erfassung als neue Runde und warnt selbst, dass eine doppelte
    Erfassung so eine falsche Runde erzeugt ([RaceSplitter](https://support.racesplitter.com/?p=226)). Die Zeitspanne
    könnte aus der kürzesten möglichen Rundenzeit folgen **[Einschätzung]**.
  - Eine Strichliste auf Papier als Rückfall empfiehlt auch Webscorer für Rundenformate
    ([Webscorer](https://www.webscorer.com/blog/post/how-to-time-a-backyard-ultra-race)).
  - Ein fertiges Verfahren genau für einen Stundenlauf mit mehreren Zählern hat die Recherche nicht gefunden.

## Start am Laptop

- Der Lauftag hat zwei Reiter: „Start“ und „Abgleich am Ziel“ **[V]**.
- „Start“ listet die Wettbewerbe mit geplanter Zeit, Stand und laufender Uhr. Was gemeinsam startet, wird angekreuzt; der
  Knopf nennt, was er startet, z. B. „5 km und 10 km gemeinsam starten“ **[V]**. Vorausgewählt ist der Wettbewerb mit der
  nächsten geplanten Zeit **[V]**.
- Keine Rückfrage vor dem Start, weil sie den Moment verzögert. Stattdessen „Rückgängig“ und „Startzeit korrigieren“
  **[V]**.
- Startwellen, also ein Wettbewerb in mehreren Gruppen, kommen nicht in die erste Version **[E]**; siehe
  [feature-ideen.md](feature-ideen.md).

## Begriffe

In der Oberfläche steht für dieselbe Sache immer dasselbe Wort **[E]**:

| Begriff | Bedeutung |
|---|---|
| Läufer | Person in der Läuferdatei, unabhängig von einem Lauf |
| Teilnehmer | wer bei dieser Veranstaltung gemeldet ist |
| Meldung | einzelner Eintrag für eine Strecke; wer zwei Strecken läuft, hat zwei Meldungen |
| Nachmeldung | Meldung am Veranstaltungstag |
| Wettbewerb | z. B. der 10-km-Lauf innerhalb der Veranstaltung |
| Server | der Rechner, auf dem RunnersDesk läuft und bei dem alle Daten zusammenlaufen; im lokalen Betrieb der Laptop am Ziel, sonst ein Server im Internet. Die Handys verbinden sich immer mit dem Server **[E]**, 21.12.2026 |
| Laptop | nur das Gerät, an dem jemand sitzt und bedient, z. B. „Start am Laptop“; nie für die Rolle des Servers **[E]**, 21.12.2026 |
| Port | die Nummer, unter der der Server erreichbar ist, z. B. 5080; nicht „Anschluss“ **[E]**, 25.12.2026 |

Teilnehmer und Meldungen werden getrennt gezählt.

## Skizzen

[Klickbare Wegwerf-Skizzen](https://claude.ai/artifact/AP9EX1Dw9Yb8AxfZACDZPE) (nur für den Eigentümer sichtbar) zeigen den Rahmen mit der Seite „Sicherung“, Übersicht, Meldeliste,
Start und Abgleich am Ziel, hell und dunkel, für Notebook und großen Monitor. Sie sind kein Produktcode. Die Rückmeldungen dazu laufen noch. Die Seite „Handy“ zeigt
die Zeitnahme am Ziel (Handy und Tablet), den Vorposten und das Rundenzählen beim Stundenlauf, die Seite „Einstellungen“ die Bereiche „Für mich“, „Verein“
und „Betrieb“ (Laptop und Server).
