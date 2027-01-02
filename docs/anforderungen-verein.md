<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../assets/brand/icon-dark.svg">
  <img src="../assets/brand/icon-light.svg" alt="RunnersDesk Logo" width="96">
</picture>

# RunnersDesk – Software für Laufveranstaltungen: Anforderungen

Entwurf zur Abstimmung mit interessierten Vereinen
Stand: 02.01.2027

## Auf einen Blick

- RunnersDesk soll kleinen Vereinen helfen, ihre Läufe vorzubereiten, durchzuführen und auszuwerten: von der Anmeldung
  über die Zeitnahme bis zu Ergebnisliste und Urkunde.
- Am Ziel reichen ein Laptop und die Handys der Helferinnen und Helfer, auch ohne Internet.
- Fällt ein Handy, das WLAN oder der Laptop aus, bleiben alle erfassten Zeiten erhalten.
- Die Daten bleiben beim Verein; es gibt keine Kosten pro Teilnehmer und keine besondere Technik.
- Jede Anforderung hat eine Nummer und eine Stufe: Stufe 1 ist die erste Version für einen kompletten Lauf, Stufe 2
  bringt vor allem Cup und Jahresrangliste.
- Das Dokument ist ein Entwurf: Eure Rückmeldungen und Antworten auf die Fragen in Abschnitt 11 fließen in die nächste
  Fassung ein.
- Als Vorabversion gibt es schon den Weg von der Anmeldung über Zeiten aus einer Datei bis zu Ergebnisliste und Urkunde. Bei einem echten
  Lauf war sie noch nicht im Einsatz.
- Danach folgen zwei Testläufe, bei denen die bisherige Zeitnahme zur Sicherheit weiterläuft (Abschnitt 12).

## Worum es geht

RunnersDesk soll eine Software werden, mit der ein Verein seine Laufveranstaltungen vorbereiten,
durchführen und auswerten kann: von der Anmeldung über die Zeitnahme bis zur Ergebnisliste und
Urkunde. Sie soll ohne besondere Technik auskommen. Ein Laptop am Ziel und die Handys der
Helferinnen und Helfer reichen aus.

Gedacht ist sie für kleinere Vereine, die einen oder mehrere Läufe im Jahr mit jeweils einigen
Dutzend bis wenigen Hundert Teilnehmenden ausrichten. Auch Laufserien und Cups, an denen mehrere
Vereine beteiligt sind, sollen sich damit auswerten lassen.

Dieses Dokument beschreibt, was die Software können soll. Es ist ein Entwurf: Ziel ist, gemeinsam
herauszufinden, was im Vereinsalltag wirklich gebraucht wird, was fehlt und was überflüssig ist.
Als Vorabversion gibt es schon: Anmeldung, Startnummern, Zeiten aus einer Datei, Ergebnislisten, Urkunden, Läuferdatei, Benutzer und Sicherung. Die Zeitnahme mit Handys
wird noch erprobt, ihre Zeiten kommen noch nicht in die Ergebnisse. Was stark davon abhängt, wie ihr arbeitet, kommt nach den Gesprächen: der Ablauf am Ziel, Startgebühren,
Warteliste, Stundenlauf und Cup.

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
| A-05 | Einmal im Jahr schlägt die Software vor aufzuräumen: Läufer, die z. B. drei Jahre nicht mehr teilgenommen haben, werden auf einen Klick gelöscht. Die Frist ist einstellbar. | 1 |
| A-06 | Erfasst werden mindestens Name, Geschlecht, Jahrgang und Verein bzw. Laufgruppe. Weitere Angaben (Wohnort, E-Mail, Adresse, Geburtsdatum, Nationalität) sind optional und werden nur abgefragt, wenn der Verein sie braucht. | 1 |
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
| A-19 | In einem Lauf ist eine zusätzliche Wertung möglich, z. B. eine Kreismeisterschaft nur für gemeldete Teilnehmende. | 2 |

## 3. Altersklassen

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-20 | Läufer werden anhand des Jahrgangs automatisch der richtigen Altersklasse zugeordnet. | 1 |
| A-21 | Mitgeliefert werden die Altersklassen nach den Regeln des Deutschen Leichtathletik-Verbands (Stichtag ist das Kalenderjahr, Masters-Klassen in Fünf-Jahres-Schritten ab 30). | 1 |
| A-22 | Weitere Standards sind wählbar, z. B. für die Schweiz, für internationale Masters-Wettkämpfe oder einfache Klassen in Zehn-Jahres-Schritten. | 1 |
| A-23 | Ein Verein kann einen Standard kopieren und anpassen oder einen eigenen anlegen. | 1 |
| A-24 | Vereine eines Cups legen gemeinsam einen Standard fest. Weicht ein Cup-Lauf davon ab, weist die Software darauf hin. | 2 |
| A-25 | Für Walking können eigene Altersklassen gelten, z. B. bis 64 und ab 65 Jahre. | 1 |

## 4. Anmeldung

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-30 | Voranmeldungen werden aus einer Excel- oder CSV-Datei übernommen. Die Spalten lassen sich zuordnen, sodass die Datei aus verschiedenen Anmeldeportalen stammen kann. | 1 |
| A-31 | Nachmeldungen am Veranstaltungstag werden direkt erfasst, mit Startgebühr und Vermerk „bezahlt“. | 1 |
| A-32 | Am Ende des Tages gibt es eine Übersicht über eingenommene Startgebühren, z. B. für die Vereinskasse. | 1 |
| A-33 | Eine eigene Online-Anmeldung über die Software, ggf. mit Bezahlung. | Später |
| A-34 | Bei der Anmeldung gibt es ein Häkchen „Daten für künftige Läufe merken“. Ohne Häkchen löscht die Software Kontaktdaten drei Monate nach dem Lauf von selbst. | 1 |
| A-35 | Eine Person kann mehrere Teilnehmende gemeinsam anmelden, z. B. ein Verein oder eine Schule. | 2 |
| A-36 | Bereits gedruckte Startnummern bleiben nutzbar. Der Verein gibt an, welche Nummern er hat, auch mit Lücken. Bei der Ausgabe schlägt die Software die nächste freie Nummer vor, oder man tippt die Nummer ein, die man gerade in der Hand hat. | 1 |
| A-37 | Eine ausgegebene Startnummer lässt sich tauschen, z. B. wenn sie beschädigt ist oder verloren geht. Die Software verhindert, dass eine Nummer im selben Lauf zweimal vergeben wird. | 1 |
| A-38 | Wer möchte, kann eigene Startnummern im Design des Vereins als PDF zum Drucken erstellen, farbig oder schwarz-weiß. | 2 |

## 5. Zeitnahme am Lauftag

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-40 | Die Zeitnahme erfolgt mit den Handys von Helferinnen und Helfern (Android und iPhone) über den Browser. Eine App muss nicht installiert werden. | 1 |
| A-41 | Ein Handy wird verbunden, indem es einen QR-Code auf dem Laptop scannt. | 1 |
| A-42 | Mehrere Handys können gleichzeitig am Ziel erfassen. | 1 |
| A-43 | Der Start wird am Laptop per Tastendruck festgehalten, für einen Wettbewerb allein oder für mehrere gemeinsam. Die geplante Startzeit (A-12) startet die Uhr nicht von selbst. | 1 |
| A-44 | Am Ziel werden Zeit und Startnummer erfasst. Möglich ist beides auf einem Gerät oder getrennt auf zwei Geräten (eine Person tippt die Zeiten, eine andere notiert die Startnummern in Zieleinlauf-Reihenfolge). Die Software führt beides zusammen. | 1 |
| A-45 | Beim Stundenlauf werden Runden je Startnummer gezählt. Die Reststrecke der letzten Runde wird nachgetragen. | 1 |
| A-46 | Der Laptop selbst kann jederzeit als Zeitnahme-Station dienen, falls keine Handys verfügbar sind. | 1 |
| A-47 | Fällt die Verbindung zwischen Handy und Laptop oder Server aus, speichert das Handy weiter und sendet die Daten später nach. | 1 |
| A-48 | Die Software zeigt an, welche Läufer noch unterwegs sind und welche schon im Ziel sind. | 1 |
| A-49 | Unstimmigkeiten werden auf einer Prüfliste angezeigt, z. B. eine Startnummer zweimal im Ziel, eine unrealistische Zeit für die Strecke oder unterschiedlich viele Zeiten und Startnummern. Zeiten und Startnummern stehen dabei nebeneinander, Abweichungen sind farbig markiert. Korrekturen bleiben nachvollziehbar. | 1 |
| A-50 | Zwischenstände und Ergebnisse können live auf einem Bildschirm oder auf Handys angezeigt werden, z. B. für Moderation und Siegerehrung. | 1 |
| A-51 | Zeiten, die mit der Stoppuhr genommen und auf Papier notiert wurden, können von Hand eingetragen werden, für einzelne Läufer oder für den ganzen Lauf. Das geht auch ganz ohne Handys. | 1 |
| A-52 | Werden Zeiten gleichzeitig mit der Stoppuhr und mit Handys genommen, bleiben beide getrennt erhalten. Der Verein legt fest, welche gelten, und kann die Abweichungen je Startnummer vergleichen. | 1 |
| A-53 | Für Android-Handys gibt es zusätzlich eine App, die sich direkt vom Laptop oder Server installieren lässt. Sie ist freiwillig, die Zeitnahme im Browser bleibt möglich. | 1 |
| A-54 | Zeiten aus anderen Zeitmessprogrammen oder Chip-Systemen können als Text- oder CSV-Datei übernommen werden. Danach zeigt die Software, was übernommen wurde, was nicht und warum. | 1 |
| A-55 | Wird dieselbe Startnummer innerhalb weniger Sekunden doppelt erfasst, zählt sie nur einmal. Bei zweimal Tippen am selben Gerät gilt die erste Zeit, bei zwei Geräten die längere, wie es die Leichtathletikregeln vorsehen. Liegen die Zeiten mehr als eine Sekunde auseinander, kommt der Fall auf die Prüfliste. | 1 |
| A-56 | Das Handy warnt sofort, wenn eine Startnummer nicht vergeben ist, z. B. bei einem Zahlendreher. | 1 |
| A-57 | Teilnehmende können als nicht angetreten, aufgegeben oder disqualifiziert (mit Grund) gekennzeichnet werden. | 1 |
| A-58 | Am Ziel genügt ein eigenes WLAN ohne Internet, z. B. über einen kleinen Router. Die Software erklärt die Einrichtung Schritt für Schritt. | 1 |
| A-100 | Startnummern lassen sich am Handy schon eintippen, sobald die Läufer in Sicht kommen. Läuft jemand durchs Ziel, genügt ein Tipp auf seine Nummer. | 1 |
| A-101 | Ist eine Nummer nicht eingetippt oder nicht lesbar, wird trotzdem sofort eine Zeit genommen. Die Nummer wird danach nachgetragen. | 1 |
| A-102 | Die erfassten Nummern und Zeiten stehen am Handy in einer Liste, mit der gelaufenen Zeit statt der Uhrzeit. Dort lassen sich Nummern korrigieren, Einträge streichen und vertauschte Nummern tauschen. Nichts geht dabei verloren. | 1 |
| A-103 | Mehrere Zeitnehmer teilen sich eine gemeinsame Liste der erwarteten Nummern. Wurde eine Nummer auf einem Handy erfasst, verschwindet sie auf allen anderen. | 1 |
| A-104 | Ein Helfer einige hundert Meter vor dem Ziel kann Startnummern eintippen. Sie stehen dann am Ziel schon bereit. | 1 |
| A-105 | Ein Handy kann auf einzelne Wettbewerbe beschränkt werden. Sind alle gestarteten Läufer eines Wettbewerbs im Ziel, meldet die Software das. Wer dafür zuständig war, kann dann bei allen helfen oder sich gezielt einen weiteren Wettbewerb dazunehmen. | 1 |
| A-106 | Statt eines Handys kann auch ein Tablet die Zeiten nehmen. | 1 |
| A-107 | Läuft die Software auf einem Server, können Handys ihre Zeiten auch über das Mobilfunknetz schicken, z. B. wenn das WLAN nicht bis zum Vorposten reicht. Ohne Internet geht es über das WLAN am Ziel weiter. | Später |
| A-109 | Die Handys und Tablets zeigen zur Information, wie lange jeder gestartete Wettbewerb schon läuft. Wem das zu viel ist, blendet die Anzeige aus. | 1 |
| A-110 | Zeiten werden nach den Leichtathletikregeln gerundet: auf der Straße immer auf die nächste volle Sekunde aufwärts, auf der Bahn auf die nächste Zehntelsekunde. Wer es bisher anders macht, kann das einstellen. Ein „?“ erklärt die Regel. | 1 |
| A-111 | Der Platz richtet sich danach, wer zuerst im Ziel ist, auch wenn zwei Läufer in der Liste dieselbe Zeit haben. Einen gemeinsamen Platz gibt es nur, wenn der Verein das so festlegt. | 1 |

## 6. Ergebnisse und Urkunden

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-60 | Ergebnislisten werden als PDF erstellt, immer getrennt pro Wettbewerb. | 1 |
| A-61 | Listenarten: Gesamtwertung gemischt, Gesamtwertung nach Geschlecht, Altersklassenwertung gemischt und nach Geschlecht. | 1 |
| A-62 | Ergebnislisten tragen Vereinslogo und Veranstaltungsname. Welche Spalten erscheinen, ist einstellbar. | 1 |
| A-63 | Beim Erstellen einer Liste kann gewählt werden, ob Namen voll, gekürzt oder gar nicht (nur Startnummer) erscheinen. | 1 |
| A-64 | Der Verein gestaltet eine Urkundenvorlage selbst: Er lädt einen Hintergrund hoch (z. B. aus Word oder Canva als PDF oder Bild) und platziert darauf Felder wie Name, Platz, Altersklasse und Zeit. | 1 |
| A-65 | Urkunden werden automatisch für alle Teilnehmenden oder z. B. nur für die Altersklassensieger erstellt und gedruckt. Sie stehen kurz nach dem Zieleinlauf bereit, rechtzeitig zur Siegerehrung. | 1 |
| A-124 | Jedes Feld auf der Urkunde ist freiwillig, auch Platz, Zeit und die Zeilen für Unterschriften. So lassen sich auch reine Teilnahmeurkunden drucken, z. B. für den Bambinilauf. | 1 |
| A-66 | Ergebnisse vergangener Veranstaltungen bleiben gespeichert und können später wieder aufgerufen werden. | 1 |
| A-67 | Das Erscheinungsbild ist an den Verein anpassbar: Vereinsfarben und Vereinslogo erscheinen in der Oberfläche, auf Ergebnis- und Startlisten, in der Live-Anzeige und als Vorschlag für Urkunden. Haupt- und Zweitfarbe lassen sich genau einstellen oder aus dem Logo übernehmen. Für Überschriften steht eine Auswahl an Schriften bereit. Die Software achtet darauf, dass Texte trotzdem gut lesbar bleiben. | 1 |
| A-108 | Ein Verein kann seine eigene Hausschrift hochladen, wenn er sie in PDFs verwenden darf. | Später |
| A-68 | Ewige Bestenlisten und Streckenrekorde je Lauf werden automatisch fortgeführt, z. B. als Top 30. Ältere Ergebnisse lassen sich dafür importieren. | 2 |
| A-69 | Namen von Kindern und Jugendlichen lassen sich beim Erstellen einer Liste mit einem Schalter ausblenden. Einzelne Personen können ebenfalls ohne Namen geführt werden. | 1 |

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
| A-82 | Jede Person kann eine eigene Anmeldung mit passender Rolle bekommen: Vereinsverwaltung, Meldestelle, Auswertung. Die Software erklärt, was jede Rolle darf. Wer nur Zeiten nimmt, braucht keine Anmeldung. Läuft die Software nur auf dem Laptop, entscheidet der Verein, ob ihm eine gemeinsame Anmeldung reicht. Auf einem Server im Internet hat jede Person ihre eigene. | 1 |
| A-112 | Beim Festlegen eines Passworts zeigt die Software, wie gut es ist, und gibt einen Tipp. Ganz kurze und sehr häufige Passwörter lehnt sie ab. Der Verein kann eine größere Mindestlänge vorgeben. Auf Wunsch verlangt die Software auch Groß- und Kleinbuchstaben, Zahlen oder Sonderzeichen und einen regelmäßigen Wechsel. Empfohlen ist beides nicht, weil es oft zu einfacheren Passwörtern führt; ein langes Passwort schützt besser. | 1 |
| A-113 | Eine Sperre oder Abmeldung stört die Zeitnahme nie. Während einer Veranstaltung meldet die Software niemanden von selbst ab. Auch gesperrt lassen sich Läufe starten, Zeiten nehmen und Startnummern erfassen, nur die Namen sind dann ausgeblendet. | 1 |
| A-114 | Läuft die Software auf einem Server im Internet, kann die Anmeldung zusätzlich mit einem Code aus einer App auf dem Handy geschützt werden. Das ist freiwillig, der Verein kann es für alle verlangen. Am Laptop gibt es das nicht. | 2 |
| A-115 | Neue Helfer werden per Link oder QR-Code eingeladen und wählen ihr Passwort selbst. | 1 |
| A-116 | Ein Änderungsprotokoll zeigt, wer wann was geändert hat, z. B. bei Ergebnissen. Namen von Läufern stehen nicht darin. | 1 |
| A-117 | Ein Knopf „Sperren“ blendet die Namen aus, wenn der Laptop kurz allein steht. Die Zeitnahme läuft weiter (A-113). | 1 |
| A-83 | Die Zeitnahme-Handys sehen keine Namen, nur Startnummern und Zeiten. | 1 |
| A-84 | Bei der Einrichtung entsteht ein Wiederherstellungsschlüssel zum Ausdrucken. Er wird bei den Vereinsunterlagen aufbewahrt, für den Fall, dass ein Passwort verloren geht. | 1 |
| A-85 | Für die Cupwertung gibt der Verein nur die Daten frei, die dafür nötig sind. | 2 |
| A-86 | Die Löschregeln sind sinnvoll voreingestellt. Der Verein muss dafür nichts einrichten. | 1 |
| A-87 | Wird eine Person gelöscht, bleiben Platz und Zeit in der Ergebnisliste erhalten, aber ohne Namen, Verein und Jahrgang. | 1 |
| A-88 | Für jede Person gibt es die Funktionen „Daten ausgeben“ und „Daten löschen“, falls jemand danach fragt. | 1 |
| A-89 | Ein kurzer, anpassbarer Datenschutzhinweis für die Anmeldung ist enthalten. | 1 |

### Rechtliche Grundlagen

Die Vorschläge beruhen auf einer eigenen Recherche und sind nicht rechtlich geprüft.

| Vorschrift | Worum es geht | Betrifft |
|---|---|---|
| [Art. 5 DSGVO](https://dsgvo-gesetz.de/art-5-dsgvo/) | Nur nötige Daten, nur so lange wie nötig | A-05, A-06, A-86 |
| [Art. 7 DSGVO](https://dsgvo-gesetz.de/art-7-dsgvo/) | Freiwillige Zustimmung | A-34 |
| [Art. 13 DSGVO](https://dsgvo-gesetz.de/art-13-dsgvo/) | Hinweis bei der Anmeldung | A-89 |
| [Art. 15](https://dsgvo-gesetz.de/art-15-dsgvo/) und [17 DSGVO](https://dsgvo-gesetz.de/art-17-dsgvo/) | Auskunft und Löschung | A-87, A-88 |

## 9. Betrieb und Datensicherung

| Nr. | Anforderung | Stufe |
|---|---|---|
| A-90 | Die Software läuft auf einem einzelnen Rechner (Windows, später auch macOS und Linux), ohne Internet und ohne zusätzliche Programme. | 1 |
| A-91 | Sie gibt es als Installationsprogramm und als Version zum Mitnehmen, z. B. auf einem USB-Stick. | 1 |
| A-92 | Alternativ läuft sie auf einem Server im Internet. Dann ist sie von überall erreichbar, z. B. für die Vorbereitung im Büro. | 1 |
| A-93 | Arbeitet der Verein mit einem Server, kann ein Laptop eine Veranstaltung „ausleihen“: Er nimmt sie mit ans Ziel, arbeitet dort ohne Internet und spielt die Ergebnisse danach zurück. Gleichzeitig stattfindende Veranstaltungen können von verschiedenen Laptops ausgeliehen werden. | 1 |
| A-94 | Eine Datensicherung lässt sich mit einem Klick erstellen, z. B. auf einen USB-Stick, und wiederherstellen. | 1 |
| A-118 | Zusätzlich sichert die Software die Daten automatisch und erinnert daran, eine Kopie auf einen USB-Stick zu legen. | 1 |
| A-120 | Beim Start öffnet sich die Oberfläche von selbst im Browser. Läuft die Software schon, öffnet ein weiterer Klick auf das Symbol nur die Oberfläche. | 1 |
| A-121 | Ein kleines Symbol neben der Uhr zeigt, dass die Software läuft. Darüber lässt sie sich öffnen und beenden. | 1 |
| A-122 | Das Installationsprogramm richtet die Software wahlweise für alle Benutzer des Computers oder nur für einen ein. Eine vorhandene Installation erkennt es und bringt sie auf den neuen Stand. Alle Daten bleiben dabei erhalten, niemand muss etwas kopieren. | 1 |
| A-123 | Mit Internet zeigt die Software an, dass es eine neue Version gibt, und richtet sie auf Wunsch ein, nie während einer Veranstaltung. Läuft sie auf einem Server, zeigt sie nur den Hinweis; das Update übernimmt, wer den Server betreibt. | 2 |
| A-119 | Die Software ist gut lesbar und lässt sich vollständig mit der Tastatur bedienen, auch für Menschen mit Einschränkungen beim Sehen oder in der Beweglichkeit. | 1 |
| A-95 | Die Oberfläche ist auf Deutsch und Englisch verfügbar. Weitere Sprachen, z. B. Polnisch, können später ergänzt werden. | 1 |
| A-96 | Es gibt eine Hilfe zu den wichtigsten Funktionen und eine Kurzanleitung für den Lauftag. | 1 |
| A-97 | Namen mit polnischen und anderen Sonderzeichen (z. B. ł, ś, ż) werden überall richtig angezeigt, gefunden, sortiert und gedruckt. | 1 |

## 10. Bewusst nicht vorgesehen (Stufe 1)

- Eigene Zeitmessung mit Chips bzw. Transpondern (Ergebnisdateien solcher Systeme lassen sich übernehmen, siehe A-54)
- Eine App für das iPhone, dort bleibt es beim Browser (die App für Android ist A-53)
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

6. Gibt es eine Jahresrangliste oder einen eigenen Vereinscup? Wie entsteht die Wertung (Punkte,
   Zeiten, Anzahl Läufe), und wird sie fortgeführt?
7. Nehmt ihr an einem Cup oder einer Laufserie teil? Wie wird der Stand heute zusammengeführt, und
   wer liefert wem welche Daten?
8. Welche Altersklassen und Wertungen werden heute bei den eigenen Läufen genutzt? Weicht
   etwas von den Regeln des Leichtathletik-Verbands ab?
9. Welche Sonderformen gibt es (z. B. Stundenlauf, Gewichtslauf, Mehrkampf,
   Mannschaftswettbewerbe, Neujahrslauf ohne Anmeldung), und wie laufen sie ab?

### Wünsche

10. Was fehlt heute am meisten?
11. Was an dieser Liste ist überflüssig, was fehlt?
12. Wer im Verein hätte Lust, eine erste Testversion bei einem Lauf parallel zum gewohnten
    Ablauf auszuprobieren?
13. Würdet ihr einen Helfer einige hundert Meter vor dem Ziel einsetzen, der die Startnummern ins
    Handy tippt (A-104)? Reicht euer WLAN bis dorthin, oder gibt es dort Handyempfang?
14. Nehmen regelmäßig Läuferinnen und Läufer aus dem Ausland teil, z. B. aus Polen? Welche
    Unterlagen wären in deren Sprache hilfreich?

### Datenschutz

15. Wie lange sollen Läuferdaten gespeichert bleiben? Passen drei Jahre nach der letzten Teilnahme?
16. Welche Angaben fragt ihr bei der Anmeldung ab? Wofür wird die Adresse gebraucht, könnte sie
    entfallen?

### Startnummern

17. Nutzt ihr fertig gedruckte Startnummern? Werden sie nach dem Lauf eingesammelt und wiederverwendet,
    und hat jede Strecke einen eigenen Nummernbereich? Wäre es hilfreich, eigene Startnummern zu drucken?

### Regeln für die Zeitnahme

18. Meldet ihr eure Läufe beim Landesverband an? Ist die Strecke amtlich vermessen?
19. Wie rundet ihr heute die Zeiten (A-110): immer auf, immer ab oder zur näheren Sekunde?
20. Falls mehrere Personen dieselben Läufer stoppen (Frage 3): Welche Zeit gilt, wenn sie voneinander abweichen?
21. Wer gibt den Start, und wie weit ist diese Person vom Laptop entfernt?
22. Wie messt ihr beim Stundenlauf die Reststrecke, und wie lang ist eine Runde?

### Nachmeldung

23. Würde es euch helfen, wenn Läufer bei der Nachmeldung ihre Daten selbst am eigenen Handy oder an einem Tablet eingeben und die Meldestelle nur noch kassiert und die Startnummer vergibt? Wie viele Nachmeldungen habt ihr ungefähr, und gibt es an der Meldestelle Internet?

## 12. Nächste Schritte

1. Rückmeldungen und Antworten zu diesem Entwurf sammeln
2. Anforderungen überarbeiten und gemeinsam abstimmen
3. Erster Testlauf: Die Zeitnahme bleibt wie gewohnt, die Software übernimmt Meldungen, Auswertung
   und Ergebnisliste
4. Zweiter Testlauf: Die Zeitnahme mit Handys läuft zusätzlich mit, danach vergleichen wir beide
   Ergebnisse
5. Auswerten, verbessern, dann schrittweise ausbauen
