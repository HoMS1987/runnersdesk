# Datenschutz: Speicherung und Veröffentlichung von Läuferdaten

Stand: 2026-12-19. Recherche als Grundlage für Anforderungen und Design, **keine Rechtsberatung**.
Vor dem ersten Einsatz mit echten Daten sollte der Verein das Konzept prüfen lassen, z. B. über den
Landessportbund oder die Aufsichtsbehörde. Eine Aussage der Landesbeauftragten für den Datenschutz
in Brandenburg (zuständig für den LTSV) zu Ergebnislisten wurde nicht gefunden.

## Kurzfassung

Daten dürfen länger als für einen Lauf gespeichert werden, aber nicht pauschal. Jede Datenart braucht
einen Zweck, eine Rechtsgrundlage und eine Löschfrist. Verschlüsselung schützt die Daten, ersetzt
aber das Löschen nicht.

## Rechtliche Grundlagen

| Thema | Vorschrift | Bedeutung für uns |
|---|---|---|
| Personenbezug | [Art. 4 DSGVO](https://dsgvo-gesetz.de/art-4-dsgvo/) | Auch Daten ohne Namen sind personenbezogen, wenn die Person bestimmbar bleibt |
| Grundsätze | [Art. 5 DSGVO](https://dsgvo-gesetz.de/art-5-dsgvo/) | Zweckbindung, Datenminimierung, Speicherbegrenzung, Nachweispflicht |
| Rechtsgrundlagen | [Art. 6 DSGVO](https://dsgvo-gesetz.de/art-6-dsgvo/) | Abs. 1: a) Einwilligung, b) Vertrag, c) rechtliche Pflicht, f) berechtigtes Interesse |
| Einwilligung | [Art. 7 DSGVO](https://dsgvo-gesetz.de/art-7-dsgvo/) | Muss nachweisbar und jederzeit widerrufbar sein |
| Gesundheitsdaten | [Art. 9 DSGVO](https://dsgvo-gesetz.de/art-9-dsgvo/) | Besonders geschützt; für den Gewichtslauf prüfen, ob das Körpergewicht darunter fällt |
| Information | [Art. 13 DSGVO](https://dsgvo-gesetz.de/art-13-dsgvo/) | Hinweis bei der Anmeldung, auch zur Speicherdauer |
| Auskunft | [Art. 15 DSGVO](https://dsgvo-gesetz.de/art-15-dsgvo/) | Kopie der eigenen Daten, Antwort grundsätzlich innerhalb eines Monats ([Art. 12](https://dsgvo-gesetz.de/art-12-dsgvo/)) |
| Löschung | [Art. 17 DSGVO](https://dsgvo-gesetz.de/art-17-dsgvo/) | Wenn der Zweck entfällt oder die Einwilligung widerrufen wird; Ausnahmen in Abs. 3 |
| Empfänger informieren | [Art. 19 DSGVO](https://dsgvo-gesetz.de/art-19-dsgvo/) | Löschungen und Berichtigungen weitergeben, z. B. an den Cup |
| Widerspruch | [Art. 21 DSGVO](https://dsgvo-gesetz.de/art-21-dsgvo/) | Gegen Verarbeitung aus berechtigtem Interesse, z. B. Ergebnislisten |
| Gemeinsame Verantwortung | [Art. 26 DSGVO](https://dsgvo-gesetz.de/art-26-dsgvo/) | Kann auf die Vereine eines Cups zutreffen, zu klären |
| Auftragsverarbeitung | [Art. 28 DSGVO](https://dsgvo-gesetz.de/art-28-dsgvo/) | Vertrag nötig, wenn jemand die Software für den Verein hostet |
| Archivzwecke | [Art. 89 DSGVO](https://dsgvo-gesetz.de/art-89-dsgvo/) | Nur bei öffentlichem Interesse; ob Vereinsergebnisse darunter fallen, ist ungeklärt |
| Belege | [§ 147 AO](https://www.gesetze-im-internet.de/ao_1977/__147.html) | Buchungsbelege 8 Jahre, soweit der Verein aufbewahrungspflichtig ist |

## Was Aufsichtsbehörden und Verbände sagen

- **LDI NRW** (Broschüre, S. 30–31): Starter- und Ergebnislisten im Internet in der Regel nur mit
  Einwilligung. Ausnahmsweise „kurzzeitig“ ohne, wenn die Betroffenen informiert sind, keine
  schutzwürdigen Interessen überwiegen und Namen und Ergebnisse bei der öffentlichen Veranstaltung
  üblicherweise bekannt gegeben werden. Die Dauer hängt von der Bedeutung des Ereignisses ab.
  Erlaubt sind dann Name, Vorname und Verein, der Geburtsjahrgang nur in begründeten Ausnahmefällen.
  Bei Minderjährigen ist grundsätzlich die Einwilligung der Sorgeberechtigten nötig, ab 16 Jahren
  ist in der Regel von eigener Einsichtsfähigkeit auszugehen. Wer die Veröffentlichung ablehnt, darf
  deshalb nicht vom Wettbewerb ausgeschlossen werden.
- **Baden-Württemberg** (Orientierungshilfe, S. 27–28, ältere Fassung): im Kern gleich, auch für
  externe Teilnehmer. Ein Vereinsarchiv ist möglich, wenn nur ein sehr kleiner Personenkreis Zugang
  hat und die Regeln festgelegt sind.
- **ÖLV** (Leitfaden, S. 18): Ergebnisse der eigenen Meisterschaften bleiben dauerhaft online. Der
  Verband nennt die Rechtslage ausdrücklich nicht abschließend geklärt.

## Konzept je Datenart

Die Fristen sind Vorschläge und im Werkzeug einstellbar. Nur die Frist für Belege ist gesetzlich.

| Daten | Zweck | Grundlage (Einschätzung) | Vorschlag |
|---|---|---|---|
| Name, Jahrgang, Geschlecht, Verein | Lauf durchführen | Vertrag | bis die Ergebnisse feststehen, danach nach den folgenden Zeilen |
| E-Mail, Telefon, Adresse | Rückfragen zum Lauf | Vertrag, sonst Einwilligung | 3 Monate nach dem Lauf; Adresse möglichst nicht abfragen |
| Läuferdatei für künftige Läufe | schnellere Anmeldung | Einwilligung | 3 Jahre nach der letzten Teilnahme oder bis Widerruf |
| Ergebnisse für Cup und Jahresrangliste | Saisonwertung | Vertrag oder berechtigtes Interesse | Saisonende plus 3 Monate |
| Ergebnisse im Vereinsarchiv | Vereinsgeschichte | berechtigtes Interesse | mit Namen nur für einen kleinen Personenkreis, Dauer legt der Verein fest |
| Veröffentlichte Ergebnislisten | Information der Öffentlichkeit | berechtigtes Interesse, sonst Einwilligung | Erinnerung zum Entfernen nach 12 Monaten |
| Ewige Bestenliste | Vereinsgeschichte | Einwilligung | bis Widerruf |
| Zeitnahme-Rohdaten | Prüfung von Einsprüchen | Vertrag oder berechtigtes Interesse | 3 Monate nach dem Lauf |
| Zahlungsbelege | Buchführung | rechtliche Pflicht | 8 Jahre, getrennt vom Läuferprofil |

## Folgen für die Software

1. Einstellbare Löschfristen je Datenart mit Erinnerung und Sammellöschung.
2. Freiwillige Einwilligungen getrennt nach Zweck, mit Datum und Widerruf gespeichert.
3. Veröffentlichte Listen zeigen die Altersklasse, nicht den Jahrgang.
4. Beim Löschen bleiben Platz und Zeit, Name, Verein, Jahrgang und Startnummer verschwinden.
   Solange eine alte Liste mit Namen im Netz steht, kann die Zeit die Person weiterhin verraten.
   Die Software weist deshalb auf betroffene veröffentlichte Listen hin.
5. Ewige Bestenlisten nennen nur Personen mit Einwilligung.
6. Namen unter 16 Jahren erscheinen nicht in veröffentlichten Listen, außer mit Einwilligung.
7. Auskunft, Berichtigung, Löschung und Widerspruch je Person; Vorlage für den Datenschutzhinweis.
8. Gelöschte Personen kehren beim Wiederherstellen einer Sicherung nicht zurück, soweit die
   Löschungen bekannt sind. Alte Sicherungen haben selbst eine Löschfrist.
9. Server-Betrieb für andere nur mit Vertrag zur Auftragsverarbeitung. Präsentationen nutzen
   erfundene Daten.

## Offen

- Haltung der Aufsichtsbehörde in Brandenburg
- Wer ist beim Cup wofür verantwortlich (Art. 26 DSGVO)?
- Einordnung des Körpergewichts beim Gewichtslauf (Art. 9 DSGVO)
- Regeln in Polen und Österreich, falls dort Vereine die Software nutzen

## Quellen

- [LDI NRW: Datenschutz im Verein nach der DS-GVO](https://www.ldi.nrw.de/system/files/media/document/file/broschuere_verein_ueberarbeitung_iii.pdf)
- [Baden-Württemberg: Orientierungshilfe Datenschutz im Verein](https://www.museen-brandenburg.de/fileadmin/Formulare/OH-Datenschutz-im-Verein-nach-der-DSGVO.pdf)
- [ÖLV: Leitfaden DSGVO für Leichtathletik-Veranstalter](https://www.oelv.at/de/service/downloads/docdown-datenschutzgrundverordnung-dsvgo-FYYc6UbC0FjzQ)
- Gesetzestexte: in der Tabelle oben verlinkt
