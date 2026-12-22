# Marktanalyse: Software für Laufveranstaltungen kleiner Vereine

Stand: 18.12.2026, Abschnitt zu Tria ergänzt am 19.12.2026, Run-Desk am 21.12.2026. Grundlage ist eine Websuche. Die meisten Angaben stammen von Herstellerseiten
oder App-Store-Einträgen und sind nicht durch eigene Tests geprüft.

## Auf einen Blick

- Für die Kernfunktionen ist der Markt gut besetzt; RACE RESULT ist im deutschsprachigen Raum der De-facto-Standard.
- Kostenlos sind die Lösungen für kleine Vereine meist nur mit Einschränkung: mit eigener Hardware, mit eigenem Server
  oder für sehr wenige Läufer.
- Tria ist beim ersten Verein sehr wahrscheinlich im Einsatz und die Messlatte für die Auswertung (Abschnitt „Tria und
  TriaZeit“).
- Mögliche Lücken sind Einfachheit ohne Hardware, Daten lokal beim Verein, Cupwertung über mehrere Läufe und einfache
  Urkunden; sie sind noch nicht gegen die Produkte geprüft.
- Die meisten Angaben stammen von Herstellerseiten und App-Store-Einträgen, nicht aus eigenen Tests.
- Offen ist die Befragung von Vereinen und Serien, womit sie heute arbeiten und was ihnen fehlt.

## Zielgruppe

Kleinere Vereine, die Volks- und Stadtläufe ausrichten: einige Dutzend bis wenige Hundert
Teilnehmende, ehrenamtliche Helfer, oft keine Chip-Zeitmessung, kleines oder kein Budget.

## Vorhandene Lösungen

### Kommerziell

| Lösung | Art | Kosten (laut Anbieter) | Bezug zu den Anforderungen |
|---|---|---|---|
| RACE RESULT 14 | Web-Software für Zeitnahme und Veranstaltungsverwaltung, im DACH-Raum stark verbreitet | Bezahlung pro Teilnehmer; kostenlos offline, laut Doku zu Version 14 nur in Verbindung mit RACE-RESULT-Hardware (ältere Seiten nennen offline allgemein kostenlos) | Deckt praktisch alles ab: Altersklassen, Ergebnislisten (PDF/Excel), Urkunden, Online-Anmeldung |
| Webscorer | App (iOS, Android, Windows) für Zeitnahme, Anmeldung, Ergebnisse | kostenlos bis 5 Läufer, PRO ca. 60 $/Jahr für ein Gerät | Zeitnahme per Tablet mit Startnummern, Ergebnisse online |
| RaceSplitter | iOS-App für Zeitnahme | ca. 45 $ einmalig | nur Zeitnahme und Ergebnisse |
| RaceTimePro, SplitX und andere | Smartphone-Apps für Zeitnahme | verschieden | Start- und Ergebnislisten, teils Live-Ergebnisse |
| WeRace (Dresden) | Web-Plattform für Anmeldung, Bezahlung und Ergebnisse | kostenlos für Veranstaltungen ohne Startgeld, sonst Gebühren | Anmeldung, Ergebnisse |
| WinLaufen (winlaufen.de) | Windows-Desktop-Programm, Schwerpunkt Wintersport (Langlauf, Biathlon, Skigaue), auch Laufen | Vereinslizenz, Preis laut Bestellseite | **Aktiv:** jährliche Version im Dezember, zuletzt 21.0 (12/2026) mit Live-Ergebnissen im Browser (lokales Netz oder Internet, Zusatzmodul als Open Source); nur Windows; Altersklassen, Serienwertungen, Transponder-Anbindung |
| Winlauf (runningsoft.de) | Windows-Desktop-Programm für Laufveranstaltungen | 150 € Vereinslizenz, Shareware-Testversion | **Vermutlich nicht mehr aktiv:** Version 10, Produktseite zuletzt geändert 12/2022, Startseite 04/2009 |
| Run-Desk (run-desk.de, meier.media, Köln) | Web-Abo für die Verwaltung von Lauf- und Wandervereinen, ohne App, laut Anbieter in der Einführungsphase (Stand 21.12.2026) | 9,90 € bis 30,90 € im Monat nach Zahl der Verwaltungszugänge, 4 Wochen kostenlos | **Andere Aufgabe:** Mitglieder, SEPA-Beiträge, Trainingsgruppen, Helferplanung, Rundschreiben, Veranstaltungskalender. Keine Zeitnahme, keine Ergebnisse, keine Urkunden, keine Anmeldung zu Läufen. Ergänzt RunnersDesk eher, als dass es konkurriert. Name sehr ähnlich, siehe `namensideen.md` |
| Zeitnahme-Dienstleister | Dienstleistung inkl. Chip-Zeitmessung | pro Veranstaltung | Vollservice; *Vermutung, nicht recherchiert: für viele Vereine der übliche Weg ab mittlerer Größe* |

### Open Source

| Lösung | Art | Status | Bezug zu den Anforderungen |
|---|---|---|---|
| Ready2Race (lambda9 GmbH) | Web-Anwendung (Kotlin) für Anmeldung, Wettkampfdurchführung und Nachbereitung, entstanden für Regatten (Küstenrudern) | GPL-3.0, Deutsch/Englisch, 2024 mit Landesmitteln gefördert, aktiv (letzter Push 10/2026), keine Releases | Großer Funktionsumfang, aber auf Vereinsmeldungen und Teams ausgerichtet und als Server zu betreiben, siehe Abgleich |
| laufprog (SourceForge) | Programm zur Durchführung und Auswertung von Laufveranstaltungen | GPLv3, Aktualität unklar | passt thematisch genau, Umfang unbekannt |
| PikaTimer | Windows-Software für Zeitnahme und Auswertung | aktiv (Version 1.6), eigene Altersklassen und Wertungen | eher auf RFID-Zeitmessung ausgerichtet |
| resulter | Ergebnisse und Urkunden | Cupwertung laut Beschreibung geplant | Urkunden-Download pro Teilnehmer |

### Tria und TriaZeit

Kostenlose Windows-Programme für Auswertung (Tria) und Zeitnahme (TriaZeit), Quellcode unter GPL-3.0. Der
LTSV nutzt Tria sehr wahrscheinlich: Drei geprüfte Ergebnislisten aus 2026 tragen Namen und Logo. Die
letzte Version ist von 2018, der Entwickler ist verstorben. Ein Nachfolgeteam möchte die Programme pflegen.
Damit ist Tria beim LTSV die Messlatte für die Auswertung. Einzelheiten: [tria-analyse.md](tria-analyse.md).

## Abgleich mit den Anforderungen

Verglichen werden die drei Lösungen, die für kleine Vereine am ehesten in Frage kommen.

Legende: ✅ belegt (Doku, Quellcode) · 🔸 wahrscheinlich, nicht geprüft · ❓ unbekannt · ➖ nicht
vorhanden laut Quellen

| Anforderung | RACE RESULT 14 | Ready2Race | Webscorer |
|---|---|---|---|
| Läuferdatenbank über mehrere Veranstaltungen | 🔸 Datei pro Veranstaltung, Import aus Vorjahr | 🔸 Teilnehmer- und Vereinsdaten im System | ❓ |
| Vorschläge beim Tippen | ❓ | ❓ | ❓ |
| Startnummern zuordnen | ✅ | 🔸 Startlisten-Konfiguration | ✅ |
| Mehrere Distanzen, Startgebühr je Distanz | ✅ | ✅ Wettkämpfe mit Meldegebühren, Rechnungen | 🔸 |
| Altersklasse automatisch nach Geburtsjahr | ✅ | ❓ | 🔸 |
| Zeitnahme per Stoppuhr und Startnummer | ✅ über kostenlose Apps | 🔸 Anbindung an RaceClocker und Timecodes | ✅ Kernfunktion |
| Anzeige noch fehlender Läufer | 🔸 | ❓ | 🔸 |
| Ergebnislisten PDF (gesamt, M/W, AK) | ✅ | 🔸 Ergebnis-Modul | ✅ |
| Passwortschutz, ohne Passwort nur Startnummern | 🔸 Benutzerrollen; Anzeige nur mit Startnummern ❓ | 🔸 Rollen | ❓ |
| Bereinigung inaktiver Läufer (DSGVO) | ❓ | ❓ | ❓ |
| Excel-Import/-Export | ✅ | ❓ | 🔸 |
| Urkunden gestalten und erzeugen | ✅ inkl. Online-Download und Druck-Terminal | ✅ Urkunden-Modul, Vorlagen | ❓ |
| Deutsch/Englisch | ✅ | ✅ | ❓ |
| Mannschaften, Staffel | 🔸 | ✅ Teams sind Kernkonzept | 🔸 |
| Cupwertung | ✅ drei Varianten, bei getrennten Läufen per Import und Namensabgleich | ❓ | ❓ |
| Betrieb | Web, Konto beim Anbieter | eigener Server (Web-App) | App plus Cloud |
| Kosten für kleine Vereine | Gebühr pro Teilnehmer; kostenlos nur offline **und** mit RACE-RESULT-Hardware | kostenlos, aber Hosting und IT-Wissen nötig | kostenlos bis 5 Läufer, sonst ca. 60 $/Jahr |

Angaben zu Ready2Race stammen aus den Modulnamen im Quellcode (`certificate`, `awardCeremony`,
`raceclocker`, `timecode`, `workShift`, `caterer`, `invoice` …), nicht aus einem Test.

**Ergebnis:** Alle Grundfunktionen aus dem Lastenheft von 2019 gibt es schon, am vollständigsten
bei RACE RESULT. Offen sind fast nur die Datenschutz-Punkte (Bereinigung, Anzeige nur mit
Startnummern). Diese sind zu klein, um allein ein eigenes Produkt zu tragen.

## Einschätzung

Der Markt ist für die Kernfunktionen **gut besetzt**: Läuferverwaltung, Startnummern,
Altersklassen, Zeitnahme und Ergebnislisten bieten mehrere Lösungen an, darunter kostenlose oder
günstige. RACE RESULT ist im deutschsprachigen Raum der De-facto-Standard. Ready2Race ist ein
junges, gefördertes Open-Source-Projekt aus Deutschland mit großem Funktionsumfang. Es stammt aber
aus dem Regatta-Bereich und braucht einen eigenen Server.

Eine Desktop-App in C#/WPF mit dem Funktionsumfang von 2019 hätte deshalb wenig
Alleinstellungsmerkmale.

Mögliche Lücken (*Vermutungen, noch nicht gegen die Produkte geprüft*):

- **Einfachheit ohne Hardware**: komplett offline, eine Person am Laptop, Stoppuhr und
  Startnummer-Eingabe, ohne Konto und ohne Kosten pro Teilnehmer
- **Datenschutz**: Daten bleiben lokal beim Verein (DSGVO)
- **Cupwertung über mehrere Läufe** (regionale Laufserien), die laut Suchergebnissen seltener
  vorkommt
- **Urkunden** auf Vereinsniveau einfach gestalten und drucken

## Offene Schritte

1. ~~RACE RESULT und Ready2Race gegen die Anforderungsliste prüfen~~ (Abschnitt „Abgleich“,
   auf Basis von Doku und Quellcode, ohne praktischen Test).
2. Zwei oder drei Vereine und die Organisatoren einer Laufserie fragen, womit sie heute arbeiten
   und was ihnen fehlt.
3. Erst danach über ein eigenes Projekt entscheiden. Ideen für fehlende Features stehen in
   [feature-ideen.md](feature-ideen.md).

## Quellen

- [WinLaufen – Updates](http://www.winlaufen.de/updates.htm)
- [Winlauf (RunningSoft)](http://www.runningsoft.de/winlauf.htm)
- [RACE RESULT Software](https://www.raceresult.com/en/software/)
- [RACE RESULT 14 – Einführung und Preismodell](https://www.raceresult.com/nl/support/kbexport2?id=2406)
- [Webscorer – Single-device race timing](https://webscorer.com/race-timing)
- [RaceSplitter (App Store)](https://apps.apple.com/us/app/racesplitter/id414675226)
- [RaceTimePro App](https://apps.apple.com/py/app/racetimepro-app/id1535019312)
- [WeRace (MTB-News)](https://www.mtb-news.de/?p=380191)
- [Ready2Race (EU OSS-Katalog)](https://interoperable-europe.ec.europa.eu/eu-oss-catalogue/solutions/ready2race)
- [Ready2Race (GitHub)](https://github.com/lambda9-gmbh/ready2race)
- [Ready2Race (opencode.de)](https://opencode.de/en/software/ready-2-race-software-fur-sportturniere-und-rennen-5741)
- [RACE RESULT – Series Scoring](https://www.raceresult.com/en/support/kbexport2?id=1028)
- [RACE RESULT – Serie mit einer Datei pro Lauf](https://www.raceresult.com/en-ca/support/kbexport2?id=4618)
- [RACE RESULT – Urkunden](https://www.raceresult.com/de-at/support/kb?id=8880-Urkunden)
- [RACE RESULT – Preise (Doku)](https://www.raceresult.com/de-de/support/kbexport2?id=326)
- [CupCalculator (OpenOrienteering)](https://www.openorienteering.org/apps/cupcalculator)
- [Beispiel Cup-Regeln Mittelsachsen 2025](https://mittelsachsen.sparkasseblog.de/files/2025/04/Cup-Wertung-Modus-2025.pdf)
- [Beispiel Volkslauf-Cup Oberkollbach 2025](https://www.sportverein-oberkollbach.de/wp-content/uploads/2025/05/FlyerVolkslaufCup2025.pdf)
- [laufprog (SourceForge)](https://sourceforge.net/p/laufprog/)
- [PikaTimer Releases](https://github.com/PikaTimer/pikatimer/releases)
- [resulter](https://github.com/HenryJobst/resulter)
- [Run-Desk](https://run-desk.de/), [Preise und FAQ](https://run-desk.de/), [Impressum](https://run-desk.de/impressum/)
- [Tria Triathlon-Auswertung (heise)](https://www.heise.de/download/product/tria-triathlon-auswertung-36134)
- [Tria (triazeit.de)](https://triazeit.de/tria-auswertungsprogramm/), [Handbuch 12.4](https://triazeit.de/wp-content/uploads/2022/12/Handbuchtria124.pdf), [Downloads](https://triazeit.de/download/)
