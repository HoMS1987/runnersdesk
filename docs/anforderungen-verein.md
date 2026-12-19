# Software für Laufveranstaltungen: Anforderungen

Entwurf zur Abstimmung mit dem LTSV Forst 1990 e.V.
Stand: 19.12.2026

## Worum es geht

Die Idee ist eine Software, mit der ein Verein seine Laufveranstaltungen vorbereiten,
durchführen und auswerten kann: von der Anmeldung über die Zeitnahme bis zur Ergebnisliste und
Urkunde. Sie soll ohne besondere Technik auskommen. Ein Laptop am Ziel und die Handys der
Helferinnen und Helfer reichen aus.

Gedacht ist sie für kleinere Vereine wie den LTSV, die mehrere Läufe im Jahr mit jeweils einigen
Dutzend bis wenigen Hundert Teilnehmenden ausrichten. Der LTSV und die Vereine des Sparkassen
Lauf- und Walking-Cups Spree-Neiße wären die ersten, die sie nutzen und mitgestalten.

Dieses Dokument beschreibt, was die Software können soll. Es ist ein Entwurf: Ziel ist, gemeinsam
herauszufinden, was im Vereinsalltag wirklich gebraucht wird, was fehlt und was überflüssig ist.
Programmiert wird erst, wenn die Anforderungen abgestimmt sind.

## Wie dieses Dokument zu lesen ist

Jede Anforderung hat eine Nummer, damit sich Rückmeldungen leicht zuordnen lassen
(z. B. „zu A-12: …“). Die Einstufung zeigt, wann sie kommen soll:

| Einstufung | Bedeutung |
|---|---|
| **Stufe 1** | Gehört zur ersten Version, mit der ein Lauf komplett abgewickelt werden kann |
| **Stufe 2** | Folgt danach, vor allem Cup und Jahresrangliste |
| **Später** | Ist vorgesehen, aber noch nicht eingeplant |

Am Ende stehen Fragen an den Verein. Die Antworten fließen direkt in die nächste Fassung ein.

## Leitgedanken

- **Einfach für Ehrenamtliche:** Wer die Software nur einmal im Jahr am Lauftag bedient, soll
  ohne Schulung zurechtkommen.
- **Nichts geht verloren:** Fällt ein Handy, das WLAN oder der Laptop aus, bleiben alle erfassten
  Zeiten erhalten.
- **Ohne Internet am Ziel:** Alles Wichtige funktioniert auch ohne Internetverbindung.
- **Keine Zusatzkosten pro Teilnehmer und keine Spezialhardware.**
- **Die Daten gehören dem Verein:** Sie bleiben beim Verein. Namen und Kontaktdaten werden
  verschlüsselt gespeichert.

## 1. Läufer und Stammdaten

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-01 | Läuferinnen und Läufer werden in einer Läuferdatei geführt und bleiben mit ihrer Zustimmung über die Jahre erhalten (siehe A-34). Wer wiederkommt, muss nicht neu erfasst werden. | 1 |
| A-02 | Die Läuferdatei lässt sich als Tabelle anzeigen, durchsuchen und sortieren (z. B. nach Name, Jahrgang, Verein). | 1 |
| A-03 | Läufer können angelegt, geändert und gelöscht werden. | 1 |
| A-04 | Beim Eintippen eines Namens schlägt die Software passende vorhandene Läufer vor. Mögliche doppelte Einträge werden angezeigt. | 1 |
| A-05 | Die Software erinnert an Läufer, die eine einstellbare Zeit lang nicht mehr teilgenommen haben. Sie können gesammelt gelöscht werden (Datenschutz). | 1 |
| A-06 | Erfasst werden mindestens Name, Geschlecht, Jahrgang und Verein bzw. Laufgruppe. Weitere Angaben (E-Mail, Adresse, Geburtsdatum, Nationalität) sind optional und werden nur abgefragt, wenn der Verein sie braucht. | 1 |
| A-07 | Als Geschlecht stehen männlich, weiblich und divers bzw. nicht-binär zur Verfügung. Wie gewertet wird, stellt der Verein ein. | 1 |
| A-08 | Läuferdaten können aus Excel importiert und nach Excel exportiert werden. | 1 |
| A-09 | Vereins- und Teamnamen werden beim Eintippen vorgeschlagen. Verschiedene Schreibweisen desselben Vereins lassen sich zusammenführen, damit z. B. die Teamwertung stimmt. | 1 |

## 2. Veranstaltungen vorbereiten

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-10 | Eine Veranstaltung wird mit Name, Datum und Ort angelegt. Eine Veranstaltung aus dem Vorjahr lässt sich als Vorlage übernehmen. | 1 |
| A-11 | Zu einer Veranstaltung gehören mehrere Wettbewerbe, z. B. 10 km, 5 km, 2 km und 5 km Walking. | 1 |
| A-12 | Für jeden Wettbewerb lassen sich Startzeit, Zielschluss, zugelassene Altersklassen und Startgebühr festlegen. Die Gebühr kann vom Alter und vom Zeitpunkt der Meldung abhängen, z. B. mit Nachmeldegebühr. | 1 |
| A-13 | Wertungsarten in Stufe 1: **Zeit über eine feste Strecke** (normaler Lauf) und **Strecke in fester Zeit** (z. B. Stundenlauf mit Rundenzählung). | 1 |
| A-14 | Weitere Wertungsarten wie Gewichtslauf, Mehrkampf oder Mannschaftswertung können später ergänzt werden. | Später |
| A-15 | Startnummern werden den Läufern zugeordnet, von Hand oder automatisch aus einem Nummernbereich je Wettbewerb. | 1 |
| A-16 | Start- und Teilnehmerlisten können gedruckt werden. | 1 |
| A-17 | Für eine Veranstaltung oder einen Wettbewerb kann ein Teilnehmerlimit gelten. Ist es erreicht, führt die Software eine Nachrückerliste. | 1 |
| A-18 | Einzelne Teilnehmende oder ganze Wettbewerbe können ohne Wertung laufen, z. B. der Bambinilauf. Ebenso lässt sich jemand nur von der Cupwertung ausnehmen, z. B. beim Walken ohne Stöcke. | 1 |

## 3. Altersklassen

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-20 | Läufer werden anhand des Jahrgangs automatisch der richtigen Altersklasse zugeordnet. | 1 |
| A-21 | Mitgeliefert werden die Altersklassen nach den Regeln des Deutschen Leichtathletik-Verbands (Stichtag ist das Kalenderjahr, Masters-Klassen in Fünf-Jahres-Schritten ab 30). | 1 |
| A-22 | Weitere Standards sind wählbar, z. B. für Österreich, die Schweiz oder internationale Masters-Wettkämpfe. | 1 |
| A-23 | Ein Verein kann einen Standard kopieren und anpassen oder einen eigenen anlegen. | 1 |
| A-24 | Vereine eines Cups legen gemeinsam einen Standard fest. Weicht ein Cup-Lauf davon ab, weist die Software darauf hin. | 2 |
| A-25 | Für Walking können eigene Altersklassen gelten, z. B. bis 64 und ab 65 Jahre wie im Cup. | 1 |

## 4. Anmeldung

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-30 | Voranmeldungen werden aus einer Excel- oder CSV-Datei übernommen. Die Spalten lassen sich zuordnen, sodass die Datei aus verschiedenen Anmeldeportalen stammen kann. | 1 |
| A-31 | Nachmeldungen am Veranstaltungstag werden direkt erfasst, mit Startgebühr und Vermerk „bezahlt“. | 1 |
| A-32 | Am Ende des Tages gibt es eine Übersicht über eingenommene Startgebühren, z. B. für die Vereinskasse. | 1 |
| A-33 | Eine eigene Online-Anmeldung über die Software, ggf. mit Bezahlung. | Später |
| A-34 | Bei der Anmeldung kann jede Person freiwillig zustimmen, dass ihre Daten für künftige Läufe gespeichert bleiben. Ohne Zustimmung werden sie nach Ablauf der Frist gelöscht. | 1 |

## 5. Zeitnahme am Lauftag

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-40 | Die Zeitnahme erfolgt mit den Handys von Helferinnen und Helfern (Android und iPhone) über den Browser. Eine App muss nicht installiert werden. | 1 |
| A-41 | Ein Handy wird verbunden, indem es einen QR-Code auf dem Laptop scannt. | 1 |
| A-42 | Mehrere Handys können gleichzeitig am Ziel erfassen. | 1 |
| A-43 | Der Start wird per Tastendruck festgehalten, auch getrennt nach Wettbewerben oder Startwellen. | 1 |
| A-44 | Am Ziel werden Zeit und Startnummer erfasst. Möglich ist beides auf einem Gerät oder getrennt auf zwei Geräten (eine Person tippt die Zeiten, eine andere notiert die Startnummern in Zieleinlauf-Reihenfolge). Die Software führt beides zusammen. | 1 |
| A-45 | Beim Stundenlauf werden Runden je Startnummer gezählt. Die Reststrecke der letzten Runde wird nachgetragen. | 1 |
| A-46 | Der Laptop selbst kann jederzeit als Zeitnahme-Station dienen, falls keine Handys verfügbar sind. | 1 |
| A-47 | Fällt die Verbindung zwischen Handy und Laptop aus, speichert das Handy weiter und sendet die Daten später nach. | 1 |
| A-48 | Die Software zeigt an, welche Läufer noch unterwegs sind und welche schon im Ziel sind. | 1 |
| A-49 | Unstimmigkeiten werden auf einer Prüfliste angezeigt, z. B. eine Startnummer zweimal im Ziel, eine unrealistische Zeit für die Strecke oder unterschiedlich viele Zeiten und Startnummern. Korrekturen bleiben nachvollziehbar. | 1 |
| A-50 | Zwischenstände und Ergebnisse können live auf einem Bildschirm oder auf Handys angezeigt werden, z. B. für Moderation und Siegerehrung. | 1 |
| A-51 | Zeiten, die mit der Stoppuhr genommen und auf Papier notiert wurden, können von Hand eingetragen werden, für einzelne Läufer oder für den ganzen Lauf. Das geht auch ganz ohne Handys. | 1 |
| A-52 | Werden Zeiten gleichzeitig mit der Stoppuhr und mit Handys genommen, bleiben beide getrennt erhalten. Der Verein legt fest, welche gelten, und kann die Abweichungen je Startnummer vergleichen. | 1 |
| A-53 | Für Android-Handys gibt es zusätzlich eine App, die sich direkt vom Laptop installieren lässt. Sie ist freiwillig, die Zeitnahme im Browser bleibt möglich. | Später |

## 6. Ergebnisse und Urkunden

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-60 | Ergebnislisten werden als PDF erstellt, immer getrennt pro Wettbewerb. | 1 |
| A-61 | Listenarten: Gesamtwertung gemischt, Gesamtwertung nach Geschlecht, Altersklassenwertung gemischt und nach Geschlecht. | 1 |
| A-62 | Ergebnislisten tragen Vereinslogo und Veranstaltungsname. Welche Spalten erscheinen, ist einstellbar. | 1 |
| A-63 | Für Veröffentlichungen kann gewählt werden, ob Namen voll, gekürzt oder gar nicht (nur Startnummer) erscheinen. Gezeigt wird die Altersklasse, nicht der Jahrgang. | 1 |
| A-64 | Der Verein gestaltet eine Urkundenvorlage selbst: Er lädt einen Hintergrund hoch (z. B. aus Word oder Canva als PDF oder Bild) und platziert darauf Felder wie Name, Platz, Altersklasse und Zeit. | 1 |
| A-65 | Urkunden werden automatisch für alle Teilnehmenden oder z. B. nur für die Altersklassensieger erstellt und gedruckt. Sie stehen kurz nach dem Zieleinlauf bereit, rechtzeitig zur Siegerehrung. | 1 |
| A-66 | Ergebnisse vergangener Veranstaltungen bleiben gespeichert und können später wieder aufgerufen werden. | 1 |
| A-67 | Das Erscheinungsbild ist an den Verein anpassbar: Vereinsfarben und Vereinslogo erscheinen in der Oberfläche, auf Ergebnis- und Startlisten, in der Live-Anzeige und als Vorschlag für Urkunden. Die Software achtet darauf, dass Texte trotzdem gut lesbar bleiben. | 1 |
| A-68 | Ewige Bestenlisten und Streckenrekorde je Lauf werden automatisch fortgeführt, z. B. als Top 30. Ältere Ergebnisse lassen sich dafür importieren. Namentlich genannt wird nur, wer zugestimmt hat. | 2 |
| A-69 | Namen von Kindern und Jugendlichen unter 16 Jahren erscheinen nicht in veröffentlichten Listen, außer die Eltern haben zugestimmt. | 1 |

## 7. Cup und Jahresrangliste

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-70 | Die Jahresrangliste des Vereins wird automatisch aus den Ergebnissen der eigenen Läufe berechnet. | 2 |
| A-71 | Cupwertung über mehrere ausrichtende Vereine: Jeder Verein gibt seine Ergebnisse für den Cup frei, die Gesamtwertung entsteht daraus automatisch. | 2 |
| A-72 | Die Cup-Regeln sind einstellbar, z. B. Punkte je Platz in der Altersklasse, beste Ergebnisse aus einer Anzahl Läufe, Mindestanzahl an Teilnahmen, Zusatzpunkte je Kilometer, Regeln bei Punktgleichheit und Teamwertung nach Teilnehmerzahl. Pro Veranstaltung zählt auf Wunsch nur eine Strecke. | 2 |
| A-73 | Dieselbe Person wird über die Läufe verschiedener Vereine hinweg erkannt. Unsichere Fälle kommen auf eine Prüfliste. | 2 |
| A-74 | Zwischenstände und Endstand des Cups werden als PDF erstellt. | 2 |
| A-75 | Ergebnislisten von Läufen, die mit anderer Software oder einem Zeitmess-Dienstleister ausgewertet wurden, können als Excel- oder CSV-Datei in den Cup übernommen werden. Nicht jeder Verein muss diese Software nutzen. | 2 |
| A-76 | Ein Lauf kann für mehrere Laufserien mit unterschiedlichen Regeln zählen. | 2 |

## 8. Datenschutz und Sicherheit

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-80 | Persönliche Daten (Namen, Geburtsdatum, Kontaktdaten) werden verschlüsselt gespeichert. Ohne Vereinspasswort sind die gespeicherten Daten nicht lesbar, auch nicht für den Betreiber eines Servers. | 1 |
| A-81 | Ohne Anmeldung zeigt die Software nur Startnummern, keine Namen. | 1 |
| A-82 | Jede Person, die mit der Software arbeitet, hat eine eigene Anmeldung mit passender Rolle: Vereinsverwaltung, Meldestelle, Zeitnahme, Auswertung. | 1 |
| A-83 | Die Zeitnahme-Handys sehen keine Namen, nur Startnummern und Zeiten. | 1 |
| A-84 | Bei der Einrichtung entsteht ein Wiederherstellungsschlüssel zum Ausdrucken. Er wird bei den Vereinsunterlagen aufbewahrt, für den Fall, dass ein Passwort verloren geht. | 1 |
| A-85 | Für die Cupwertung gibt der Verein nur die Daten frei, die dafür nötig sind. | 2 |
| A-86 | Für jede Art von Daten gilt eine eigene, einstellbare Löschfrist, z. B. kurz für Kontaktdaten und länger für Ergebnisse. Die Software erinnert an fällige Löschungen. | 1 |
| A-87 | Wird eine Person gelöscht, bleiben Platz und Zeit in der Ergebnisliste erhalten, aber ohne Namen, Verein und Jahrgang. Auch eine ältere Datensicherung bringt gelöschte Personen nicht unbemerkt zurück. | 1 |
| A-88 | Möchte jemand wissen, was gespeichert ist, die Daten berichtigen oder löschen lassen oder der Veröffentlichung widersprechen, lässt sich das für diese Person mit wenigen Klicks erledigen. | 1 |
| A-89 | Die Software enthält eine anpassbare Vorlage für den Datenschutzhinweis bei der Anmeldung. | 1 |

### Rechtliche Grundlagen

Die Vorschläge beruhen auf einer eigenen Recherche und ersetzen keine Rechtsberatung. Vor dem ersten
Einsatz mit echten Daten sollte der Verein sie prüfen lassen, z. B. über den Landessportbund.

| Vorschrift | Worum es geht | Betrifft |
|---|---|---|
| [Art. 5 DSGVO](https://dsgvo-gesetz.de/art-5-dsgvo/) | Nur nötige Daten erheben und nur so lange speichern wie nötig | A-05, A-06, A-86 |
| [Art. 6](https://dsgvo-gesetz.de/art-6-dsgvo/) und [Art. 7 DSGVO](https://dsgvo-gesetz.de/art-7-dsgvo/) | Wann Daten verarbeitet werden dürfen, Regeln für die Einwilligung | A-34, A-63, A-68, A-69 |
| [Art. 13 DSGVO](https://dsgvo-gesetz.de/art-13-dsgvo/) | Teilnehmende bei der Anmeldung informieren | A-89 |
| [Art. 15](https://dsgvo-gesetz.de/art-15-dsgvo/), [17](https://dsgvo-gesetz.de/art-17-dsgvo/) und [21 DSGVO](https://dsgvo-gesetz.de/art-21-dsgvo/) | Auskunft, Löschung, Widerspruch | A-87, A-88 |
| [Art. 28 DSGVO](https://dsgvo-gesetz.de/art-28-dsgvo/) | Vertrag, wenn jemand die Software für den Verein auf einem Server betreibt | A-92 |
| [§ 147 Abgabenordnung](https://www.gesetze-im-internet.de/ao_1977/__147.html) | Buchungsbelege 8 Jahre aufbewahren, soweit der Verein dazu verpflichtet ist | A-32 |

## 9. Betrieb und Datensicherung

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-90 | Die Software läuft auf einem einzelnen Rechner (Windows, später auch macOS und Linux), ohne Internet und ohne zusätzliche Programme. | 1 |
| A-91 | Sie gibt es als Installationsprogramm und als Version zum Mitnehmen, z. B. auf einem USB-Stick. | 1 |
| A-92 | Alternativ läuft sie auf einem Server im Internet. Dann ist sie von überall erreichbar, z. B. für die Vorbereitung im Büro. | 1 |
| A-93 | Arbeitet der Verein mit einem Server, kann ein Laptop eine Veranstaltung „ausleihen“: Er nimmt sie mit ans Ziel, arbeitet dort ohne Internet und spielt die Ergebnisse danach zurück. Gleichzeitig stattfindende Veranstaltungen können von verschiedenen Laptops ausgeliehen werden. | 1 |
| A-94 | Eine Datensicherung lässt sich mit einem Klick erstellen, z. B. auf einen USB-Stick, und wiederherstellen. | 1 |
| A-95 | Die Oberfläche ist auf Deutsch und Englisch verfügbar. Weitere Sprachen, z. B. Polnisch, können später ergänzt werden. | 1 |
| A-96 | Es gibt eine Hilfe zu den wichtigsten Funktionen und eine Kurzanleitung für den Lauftag. | 1 |
| A-97 | Namen mit polnischen und anderen Sonderzeichen (z. B. ł, ś, ż) werden überall richtig angezeigt, gefunden, sortiert und gedruckt. | 1 |

## 10. Bewusst nicht vorgesehen (Stufe 1)

- Zeitmessung mit Chips bzw. Transpondern
- Apps für die Zeitnahme (Android-App später, siehe A-53; auf dem iPhone bleibt es beim Browser)
- Online-Anmeldung mit Bezahlung (später)
- Wertungsarten mit Gewicht, Mehrkampf oder Handicap (später)

## 11. Fragen an den Verein

Diese Fragen helfen, die Anforderungen an die Praxis des Vereins anzupassen.

### Heutiger Ablauf

1. Mit welchem Programm werden heute Ergebnislisten und Urkunden erstellt? Was funktioniert gut,
   was ist umständlich?
2. Wie läuft die Voranmeldung heute ab (welches Portal, in welcher Form kommen die Daten an)?
3. Wie werden am Ziel die Zeiten genommen? Wie viele Personen sind dafür im Einsatz, und wo wird
   es bei vielen gleichzeitigen Zieleinläufen eng? Teilen sich mehrere Personen die Arbeit, oder
   stoppen sie dieselben Läufer zur Kontrolle doppelt?
4. Wie viele Personen arbeiten am Lauftag mit dem Computer (Meldestelle, Zeitnahme, Auswertung)?
5. Gibt es am Ziel WLAN oder Strom? Wie ist der Handyempfang an den Laufstrecken?

### Wertungen

6. Wie entsteht die Jahresrangliste heute (Punkte, Zeiten, Anzahl Läufe)? Ist damit der
   AusdauerCup Spree-Neiße gemeint, und wird er fortgeführt?
7. Wie wird der Cup-Stand heute zusammengeführt, und wer liefert wem welche Daten?
8. Welche Altersklassen und Wertungen werden heute bei den eigenen Läufen genutzt? Weicht
   etwas von den Regeln des Leichtathletik-Verbands ab?
9. Wie läuft der Gewichtslauf ab, und welche weiteren Sonderformen gibt es (z. B. 4-Kampf,
   Mannschaftswettbewerbe, Neujahrslauf ohne Anmeldung)?

### Wünsche

10. Was fehlt heute am meisten?
11. Was an dieser Liste ist überflüssig, was fehlt?
12. Wer im Verein hätte Lust, eine erste Testversion bei einem Lauf parallel zum gewohnten
    Ablauf auszuprobieren?
13. Wäre es am Ziel hilfreich, schon vorher zu sehen, wer gleich ankommt? Eine Idee: Eine Person
    steht einige hundert Meter vor dem Ziel und tippt die Startnummern ins Handy.
14. Nehmen regelmäßig Läuferinnen und Läufer aus Polen teil? Welche Unterlagen wären auf Polnisch
    hilfreich?

### Datenschutz

15. Wie lange bleiben Läuferdaten und Ergebnislisten heute gespeichert und im Internet? Wer kümmert
    sich im Verein um den Datenschutz?
16. Wofür wird die Adresse auf dem Anmeldeformular gebraucht? Könnte sie entfallen?

## 12. Nächste Schritte

1. Rückmeldungen und Antworten zu diesem Entwurf sammeln
2. Anforderungen überarbeiten und gemeinsam abstimmen
3. Erster Testlauf: Die Zeitnahme bleibt wie gewohnt, die Software übernimmt Meldungen, Auswertung
   und Ergebnisliste
4. Zweiter Testlauf: Die Zeitnahme mit Handys läuft zusätzlich mit, danach vergleichen wir beide
   Ergebnisse
5. Auswerten, verbessern, dann schrittweise ausbauen
