# Datenschutz: Speicherung und Veröffentlichung von Läuferdaten

Stand: 19.12.2026. Recherche als Grundlage für Anforderungen und Design, **keine Rechtsberatung**.
Vor dem ersten Einsatz mit echten Daten sollte der Verein das Konzept prüfen lassen, z. B. über den
Landessportbund oder die Aufsichtsbehörde. Eine Aussage der Landesbeauftragten für den Datenschutz
in Brandenburg zu Ergebnislisten wurde nicht gefunden.

## Auf einen Blick

- Läuferdaten dürfen länger als für einen Lauf gespeichert werden, aber nicht pauschal: Jede Datenart braucht einen
  Zweck, eine Rechtsgrundlage und eine Löschfrist.
- Verschlüsselung schützt die Daten, ersetzt aber das Löschen nicht.
- Ergebnislisten im Internet brauchen nach Aussage von Aufsichtsbehörden in der Regel eine Einwilligung, ausnahmsweise
  kurzzeitig auch ohne (Abschnitt „Was Aufsichtsbehörden und Verbände sagen“).
- Die Software kennt nur wenige Regeln mit Voreinstellung: Häkchen „Daten merken“, Löschen der Kontaktdaten nach 3
  Monaten, Löschvorschlag nach 3 Jahren ohne Teilnahme, Auskunft und Löschen auf Knopfdruck (ADR 0019).
- Veröffentlichung auf der Vereinswebseite, Verzeichnis der Verarbeitungen und Meldung von Datenpannen bleiben Aufgabe
  des Vereins.
- Offen sind ewige Bestenlisten, die Verantwortung im Cup und die Einordnung des Körpergewichts beim Gewichtslauf.
- Das Dokument ist eine Recherche, keine Rechtsberatung; vor dem ersten Einsatz mit echten Daten sollte der Verein das
  Konzept prüfen lassen.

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

## Konzept für die Software

Die Software muss für Ehrenamtliche einfach bleiben. Deshalb gibt es nur wenige Regeln mit
Voreinstellung, siehe [ADR 0019](adrs/0019-einfaches-loeschkonzept.md):

| Regel | Was passiert |
|---|---|
| Häkchen „Daten für künftige Läufe merken“ | Die Person wird bei der nächsten Anmeldung vorgeschlagen |
| Kein Häkchen | Kontaktdaten verschwinden 3 Monate nach dem Lauf automatisch |
| 3 Jahre ohne Teilnahme | Die Software schlägt vor, die Namen zu löschen, Platz und Zeit bleiben |
| Jemand fragt nach seinen Daten | „Daten ausgeben“ oder „Daten löschen“ bei der Person |

Die Namen der Läufer sind verschlüsselt. Lesbar gespeichert sind dagegen der Name des Vereins und die Benutzernamen der Mitarbeitenden, weil das Programm sie vor dem Anmelden braucht. Ein Vorname oder eine Aufgabe wie „Meldestelle“ genügt als Benutzername. Der Browser wird angewiesen, von den Antworten des Programms nichts aufzubewahren, damit keine lesbare Kopie auf der Festplatte entsteht. Gespeicherte PDF- und Excel-Dateien sind dagegen lesbar; um sie kümmert sich der Verein.

Die Fristen sind Vorschläge. Die Kassenübersicht kommt ohne Namen aus. Ihre Aufbewahrung als Beleg ist
Sache des Vereins.

## Nicht Aufgabe der Software

Diese Punkte liegen beim Verein und führen zu keinen Funktionen: Veröffentlichung auf der Webseite und
deren Dauer, Aushang, Verzeichnis der Verarbeitungen, Meldung von Datenpannen,
Datenschutzbeauftragte.

## Offen

- Wie Namen in ewigen Bestenlisten über die Frist hinaus stehen bleiben dürfen (Stufe 2)
- Wer ist beim Cup wofür verantwortlich (Art. 26 DSGVO, Stufe 2)?
- Einordnung des Körpergewichts beim Gewichtslauf (Art. 9 DSGVO, später)

## Quellen

- [LDI NRW: Datenschutz im Verein nach der DS-GVO](https://www.ldi.nrw.de/system/files/media/document/file/broschuere_verein_ueberarbeitung_iii.pdf)
- [Baden-Württemberg: Orientierungshilfe Datenschutz im Verein](https://www.museen-brandenburg.de/fileadmin/Formulare/OH-Datenschutz-im-Verein-nach-der-DSGVO.pdf)
- [ÖLV: Leitfaden DSGVO für Leichtathletik-Veranstalter](https://www.oelv.at/de/service/downloads/docdown-datenschutzgrundverordnung-dsvgo-FYYc6UbC0FjzQ)
- Gesetzestexte: in der Tabelle oben verlinkt
