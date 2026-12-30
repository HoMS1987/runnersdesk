# Analyse: Tria und TriaZeit

Stand: 19.12.2026. Grundlage sind die beiden Handbücher (Tria 12.4 von 2018, TriaZeit 5.1 von 2017), die
Webseiten und die GitHub-Repositories. Die Programme wurden nicht installiert oder getestet.

## Auf einen Blick

- Tria wertet aus, TriaZeit nimmt Zeiten auf; beide laufen unter Windows und tauschen Daten über eine Textdatei
  (`.trz`).
- Sichtbar weiterentwickelt werden sie nicht: Die letzte Version ist von 2018, der Entwickler ist verstorben, das Team
  hinter triazeit.de sucht Unterstützung.
- Bei der Auswertung ist Tria stark und kostenlos; Schwächen sind Zeitnahme nur am Windows-Rechner, Word und Excel als
  Voraussetzung und fehlende Cup-Regeln.
- Neun Ideen aus Tria sind beschlossen und stehen in Design und Vereinsdokument, darunter der Import von Text- und
  CSV-Dateien mit fertiger Zuordnung für TriaZeit (Abschnitt „Übernahme“).
- RunnersDesk ist eine eigenständige Lösung und führt Tria nicht weiter (entschieden am 19.12.2026).
- Die Analyse beruht auf Handbüchern, Webseiten und Quellcode; die Programme wurden nicht installiert.

## Was die Programme tun

**Tria** verwaltet und wertet aus, **TriaZeit** nimmt Zeiten auf. Beide laufen unter Windows und tauschen
Daten über eine Textdatei aus (`.trz`: Startnummer, Tabulator, Uhrzeit).

| Bereich | Tria |
|---|---|
| Umfang | bis 16 Wettkämpfe und 9.999 Teilnehmende je Veranstaltung, 1 bis 8 Disziplinen |
| Anmeldung | Einzeln oder als Vereinsmeldung, Namenssuche beim Tippen, Vereinsliste, Startgeld |
| Altersklassen | frei definierbar, DLV und DTU auf Knopfdruck, dazu Sonderklassen |
| Start | Massenstart, Jagdstart, Einzelstart, Startgruppen mit eigener Startzeit |
| Wertung | Zeit, Rundenrennen, Stundenrennen mit Reststrecke, Staffeln, Teams, Mannschaften |
| Sonderfälle | außer Konkurrenz, Zeitstrafe, Gutschrift, Disqualifikation mit Grund, Sonderwertung (z. B. Kreismeisterschaft) |
| Serie | bis 20 Orte, Streichergebnisse, Mindest- und Pflichtwettkämpfe, Punktetabelle oder Zeitaddition |
| Import von Zeiten | TriaZeit, TRIA_P, TC Backnang, ZERF, GiS, Sportronic, DAG, Mandigo, dazu frei definierbare Text- und CSV-Dateien |
| Live | liest die Zeitdatei jede Sekunde neu, z. B. für den Sprecher |
| Ausgabe | PDF, HTML, Excel, Text, Urkunden über den Word-Seriendruck |

| Bereich | TriaZeit |
|---|---|
| Erfassung | Startnummer tippen, Enter speichert die Uhrzeit; ohne Nummer wird nur die Zeit gespeichert |
| Zwei Personen | eine Person nimmt Zeiten, eine zweite tippt Nummern, auch an zwei Rechnern mit Abgleich |
| Abgleich | stellt Zeiten und Nummern nebeneinander, färbt Abweichungen, korrigierbar vor der Übernahme |
| Kontrolle | zeigt Namen zur Nummer, warnt bei unbekannter oder zu oft erfasster Nummer |
| Chips | RFID-Leser, der sich wie eine Tastatur verhält |
| Stoppuhr | läuft nach Neustart oder Absturz weiter, Startwert einstellbar |

## Wird es weiterentwickelt?

**Kaum, zumindest nicht sichtbar.** Es gibt einen Betreiber mit Absicht, aber keine neue Version.

- Der Entwickler Gerhard Selten ist verstorben (triazeit.de, „Über uns“).
- Der Quellcode steht seit Juli 2018 unter GPL-3.0 auf GitHub. Letzter Commit und letzte Version (Tria
  11.5.8, TriaZeit 5.4) sind vom Oktober 2018. Keine Issues, ein Fork ohne eigene Änderungen.
- Das Team hinter triazeit.de möchte die Programme „pflegen und wenn möglich weiterentwickeln“ und sucht
  einen Delphi-Programmierer. Zum Download steht weiterhin die Version von 2018.
- Die Webseite lebt: Seiten wurden noch im November und Dezember 2026 geändert. Im Mittelpunkt steht der
  Zeitmess-Service im Harz.
- Der Code wurde zuletzt mit Delphi XE2 (2011) übersetzt. Das macht eine Fortführung aufwendig
  (Einschätzung).

Offen ist, ob das Team intern an einer neuen Version arbeitet.

## Wie ernst ist die Konkurrenz?

Bei der **Auswertung** ist Tria stark und kostenlos. Schwächen aus Sicht eines kleinen Vereins:

| Punkt | Tria/TriaZeit | Unser Plan |
|---|---|---|
| Zeitnahme | Tastatur am Windows-Rechner | Handys im Browser |
| Mehrere Stationen | Uhren von Hand abgleichen, Dateien zusammenführen | automatisch |
| Urkunden | Microsoft Word nötig | eingebaut |
| Excel-Dateien | Microsoft Excel nötig | eingebaut |
| Läufer über Jahre | je Veranstaltung oder Serie eine Datei | gemeinsame Läuferdatei |
| Datenschutz | im Handbuch nicht beschrieben | Verschlüsselung, Rollen, Löschen |
| Systeme | Windows | Windows, später macOS, Linux, Server |
| Cup Spree-Neiße | Kilometerpunkte und Teamwertung nach Teilnehmerzahl nicht beschrieben | als Regeln vorgesehen |

Der letzte Punkt könnte erklären, warum der Cup in Excel gerechnet wird (Vermutung).

## Was für uns sinnvoll ist

### Schon geplant, durch Tria bestätigt

Zwei-Personen-Verfahren, Prüfliste, Startwellen, Stundenlauf mit Reststrecke, Anzeige für die Moderation,
Vorschläge beim Tippen, Streichergebnisse und Punktetabelle im Cup.

### Übernahme

Die Punkte 1 bis 9 sind beschlossen und stehen in Design und Vereinsdokument. 10 und 11 sind Ideen für später.

| Nr. | Idee | Nutzen | Stufe |
|---|---|---|---|
| 1 | Zeiten aus Text- und CSV-Dateien importieren, Spalten zuordnen, Zuordnung merken | jedes Messsystem mit Dateiexport ist nutzbar | Stufe 1 |
| 2 | Fertige Zuordnung für TriaZeit (`.trz`) | leichter Umstieg, Parallelbetrieb | Stufe 1 |
| 3 | Bericht nach dem Import: übernommen, abgelehnt, warum | Fehler fallen sofort auf | Stufe 1 |
| 4 | Doppelte Erfassung innerhalb weniger Sekunden zusammenfassen | hilft bei Chips und doppeltem Tippen | Stufe 1 |
| 5 | Farbiger Abgleich von Zeiten und Nummern nebeneinander | bewährte Darstellung für unsere Prüfliste | Stufe 1 |
| 6 | Warnung bei unbekannter Startnummer direkt auf dem Handy | Zahlendreher sofort erkennen, ohne Namen zu zeigen | Stufe 1 |
| 7 | Disqualifikation mit Grund, nicht angetreten, aufgegeben | gehört in jede Ergebnisliste | Stufe 1 |
| 8 | Vereinsmeldung: eine Person meldet mehrere | spart Zeit bei Kinderläufen | Stufe 2 |
| 9 | Sonderwertung, z. B. Kreismeisterschaft im selben Lauf | ein Lauf, zwei Wertungen | Stufe 2 |
| 10 | Datei laufend neu einlesen | Live-Ergebnisse mit fremder Zeitmessung | Später |
| 11 | RFID-Leser als Tastatur am Laptop | Chips ohne eigene Anbindung | Später, testen |

### Aufbau der Exporte

Aus dem öffentlichen Quellcode gelesen (Stand 17.10.2018, abgerufen am 30.12.2026), nicht mit einer echten Datei geprüft. Neuere Versionen können abweichen.

- **Text-Export von Tria:** Semikolon als Trennzeichen, Buchstaben von Windows. Oben stehen Programm, Veranstaltung und Titel, dann die Überschriften. Mehrere Listen stehen untereinander, jede mit eigenen Titeln und Überschriften.
- **Excel-Export von Tria:** eine `.xls` mit einem Blatt je Liste, Überschriften in Zeile 6, alle Werte als Text.
- **Teilnehmerliste zum Austausch:** Wettkampf, Name, Vorname, Geschl., Jahrg., Straße, Nr. (Hausnummer), PLZ, Ort, Verein/Ort, Mannschaft, Startnr. und weitere. Das Geschlecht ist M, W oder X; X steht dort für gemischt.
- **Ergebnisliste:** Rng, Snr, „Name, Vorname“, Verein/Ort, Jg, Ak, Endzeit und weitere. Zeiten haben immer die Form `00:48:42`, auf Wunsch mit Zehnteln oder Hundertsteln.
- **TriaZeit (`.trz`):** Startnummer mit vier Ziffern (`0017`), Tabulator, Uhrzeit, keine Überschriften. Im Betrieb mit RFID steht statt der Startnummer der Code des Chips. Nummern ohne Zeit werden mitgespeichert.

### Bewusst nicht

Mehrere Disziplinen, Schwimmbahnen, Jagdstart, Schultour-Wertung, Adressetiketten und eigene Anbindungen für
einzelne Hersteller. Der allgemeine Dateiimport deckt die Hersteller mit ab und hält die Software einfach.

### Importierte Zeiten im Design

Sie passen in das vorhandene Modell: eigene Quelle neben „Handy“ und „manuell“, getrennt gespeichert, je
Wettbewerb ist eine Quelle maßgeblich. Beim Import ist zu wählen, ob die Datei Uhrzeiten oder Laufzeiten ab
Start enthält.

## Keine Fortführung von Tria

Wir entwickeln eine eigenständige Lösung unter eigenem Namen und führen Tria nicht weiter (entschieden am
19.12.2026). Ein Austausch mit dem Team von triazeit.de ist denkbar.

## Lizenz

Tria steht unter GPL-3.0. Ideen und das Dateiformat `.trz` können wir nutzen.

## Quellen

- [Handbuch Tria 12.4](https://triazeit.de/wp-content/uploads/2022/12/Handbuchtria124.pdf), [Handbuch TriaZeit 5.1](https://triazeit.de/wp-content/uploads/2022/12/Handbuchtriazeit51.pdf)
- [triazeit.de: Über uns](https://triazeit.de/ueber-uns/), [Downloads](https://triazeit.de/download/)
- [Export in Tria](https://github.com/lessi2306/Tria/blob/master/Source/DatExp.pas), [Speichern in TriaZeit](https://github.com/lessi2306/TriaZeit/blob/master/Source/TztDat.pas)
- [GitHub: Tria](https://github.com/lessi2306/Tria), [GitHub: TriaZeit](https://github.com/lessi2306/TriaZeit)
- [selten.de](http://www.selten.de/) (verweist auf GitHub und triazeit.de)
