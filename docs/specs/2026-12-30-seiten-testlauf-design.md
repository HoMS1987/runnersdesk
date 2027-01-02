# Seiten für den ersten Testlauf

Stand: 02.01.2027, alle Seiten für den Testlauf gebaut, dazu die Läuferdatei, der Übungsmodus, das Zusammenführen von Vereinen, die Gestaltung mit Logo und Farbe, eigene Urkunden, die Ausgabe als Excel-Datei und eigene Altersklassen. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Der Eigentümer hat die Skizzen der Seiten am 30.12.2026 angenommen; Reihenfolge und Aufteilung können sich beim Bauen noch ändern.

## Auf einen Blick

- Beim ersten Testlauf bleibt die Zeitnahme wie gewohnt. Die Software übernimmt Meldungen, Auswertung, Ergebnisliste und Urkunden.
- Elf Seiten führen von der neuen Veranstaltung bis zum Abschluss. Alle sind gebaut (Abschnitt „Stand der Seiten“).
- Meldungen lassen sich aus einer Datei einlesen oder einzeln eintippen **[E]**.
- Vor jedem Einlesen zeigt eine Vorschau, was passiert. Gespeichert wird erst mit „Übernehmen“ **[E]**.
- Eine abgeschlossene Veranstaltung ändert sich nicht mehr. Die Vereinsverwaltung kann sie nach einer Rückfrage wieder öffnen **[E]**.
- Fehlt jemandem das Recht für den nächsten Schritt, nennt die Seite die zuständige Aufgabe **[E]**.
- Meldeliste, Ergebnisse und Läuferdatei gibt es auch als Excel-Datei **[E]** (Abschnitt „Ausgabe als Excel-Datei“).
- Die Läuferdatei des Vereins steht neben den Veranstaltungen in der Navigation **[E]**. Liste, Einzelseite, Zustimmung, Aufräumen und Datenausgabe sind gebaut (Abschnitt „Läuferdatei“).

## Stand der Seiten

| Seite | Zweck | Stand |
|---|---|---|
| Veranstaltungen | alle Läufe des Vereins, neue anlegen | gebaut |
| Vorbereiten | Name, Tag, Ort, Altersklassen, Wettbewerbe | gebaut |
| Meldungen einlesen | Datei wählen, Spalten zuordnen, prüfen, übernehmen | gebaut |
| Meldeliste | alle Meldungen, ändern und entfernen | gebaut |
| Meldung eintippen | einzelne Meldungen ohne Datei | gebaut |
| Startnummern vergeben | fehlende Nummern je Wettbewerb | gebaut |
| Übersicht | nächster Schritt und was noch offen ist | gebaut |
| Zeiten einlesen | Datei mit Startnummern und Zeiten | gebaut |
| Offene Fälle klären | fehlende und gleiche Zeiten, Disqualifikation | gebaut |
| Ergebnisse | Listen als PDF und Excel-Datei, Urkunden als PDF, jemanden disqualifizieren | gebaut |
| Abschluss | abschließen und wieder öffnen | gebaut |
| Läufer | alle Personen des Vereins suchen, sortieren, anlegen | gebaut |
| Eine Person | Angaben, Zustimmung, Veranstaltungen, Daten löschen | gebaut |
| Aufräumen | Daten nach der Frist löschen | gebaut |
| Vereine | Schreibweisen desselben Vereins zusammenführen, umbenennen | gebaut |
| Verein (Einstellungen) | Name, Logo und Hauptfarbe für Listen und Urkunden | gebaut |
| Urkunden (Einstellungen) | eigene Vorlagen anlegen, kopieren und löschen | gebaut |
| Urkunde gestalten | Felder auf dem eigenen Hintergrund platzieren | gebaut |
| Übungsmodus | alles mit erfundenen Läufern ausprobieren ([oberflaeche.md](../oberflaeche.md), Abschnitt „Übungsmodus“) | gebaut |

## Entscheidungen vom 30.12.2026

- **Wieder öffnen [E]:** Eine abgeschlossene Veranstaltung lässt sich nach einer Rückfrage wieder öffnen, aber nur von der Vereinsverwaltung.
- **Einlesen rückgängig machen [E]:** Das geht, solange es keine Zeiten gibt. Außerdem hat jede Meldung „Ändern“ und „Entfernen“.
- **Startnummern [E]:** Zuerst kommt die Frage „Haben die Läufer schon Nummern?“. Vorhandene Nummern werden nie ersetzt. Liest jemand die Datei noch einmal ein, werden leere Nummern daraus ergänzt.
- **Laufzeit oder Uhrzeit [E]:** Es ist nichts vorausgewählt. Die Seite zeigt je Wettbewerb die schnellste und die langsamste Zeit, damit eine falsche Wahl auffällt.
- **Gleiche Zeit [E]:** Die Seite fragt, wer zuerst im Ziel war oder ob sich beide den Platz teilen.
- **Abschließen [E]:** Die Seite nennt alles, was danach fest ist, und zählt die offenen Fälle auf.
- **Meldung eintippen [E]:** Pflicht sind nur Wettbewerb und Name. Vorschläge bekannter Läufer gibt es nur mit deren Zustimmung (A-34). „Speichern und nächste“ behält den Wettbewerb. Doppelte Personen und vergebene Nummern meldet die Seite vor dem Speichern. Startgeld und „bezahlt“ kommen später (A-31, A-32).
- **Veranstaltung löschen [E]:** Das geht mit einer Rückfrage, nur durch die Vereinsverwaltung und nur ohne Meldungen. Eine abgeschlossene Veranstaltung muss man vorher wieder öffnen **[V]**.
- **Meldung mit Zeit entfernen [E]:** Die Seite warnt vorher ausdrücklich, dass die Zeit und das Ergebnis verloren gehen.
- **Letzte Meldung entfernen [E]:** Hat die Person keine andere Meldung und nie zugestimmt, dass der Verein sie sich merkt, werden auch ihre Angaben gelöscht. Die Rückfrage sagt das. Dasselbe gilt, wenn jemand ein Einlesen rückgängig macht.
- **Zwei Schritte [E]:** Zuerst kommen Meldeliste und „Meldung eintippen“, danach das Einlesen aus einer Datei.
- **Fehlendes Recht [E]:** Statt „Weiter“ steht dort zum Beispiel „Das macht die Auswertung“.

## Veranstaltungen und Vorbereiten

Beim Bauen festgelegt, alles **[V]**:

- **Wer was darf:** Alle Angemeldeten sehen die Veranstaltungen. Anlegen und Vorbereiten darf die Vereinsverwaltung. Die anderen sehen dieselbe Seite ohne Änderungsmöglichkeit.
- **Speichern:** Jedes Feld wird einzeln gespeichert, sobald man es verlässt. Der Server ändert nur das gesendete Feld. So überschreiben sich zwei Computer nicht gegenseitig.
- **Anderer Tag oder andere Altersklassen:** Alle Meldungen bekommen ihre Altersklasse neu.
- **Altersklassen:** Neue Veranstaltungen beginnen mit dem DLV-Standard. Eine ältere Veranstaltung behält ihre Fassung, auch wenn es inzwischen eine neuere gibt ([ADR 0015](../adrs/0015-konfigurierbare-altersklassen.md)).
- **Wettbewerbe:** Zwei mit gleichem Namen gibt es in einer Veranstaltung nicht, auch nicht „10 km“ und „10km“, denn eine Datei mit Meldungen könnte sie nicht unterscheiden. Entfernen geht nur ohne Meldungen.
- **Zwei Computer [V]:** Hat jemand inzwischen denselben Wettbewerb geändert, wird nichts überschrieben. Die Seite lädt den neuen Stand und bittet, ihn noch einmal zu öffnen.
- **Strecke [V]:** in Metern oder Kilometern, zum Beispiel „10000“, „10 km“ oder „21,1 km“. Bei einer Zahl unter 100 ohne Einheit fragt die Seite nach, denn „10“ meint fast immer Kilometer.
- **Teilnehmer in der Liste:** Wer zwei Strecken läuft, zählt einmal.
- **Ablauf links:** In einer Veranstaltung zeigt die Navigation nur deren Seiten, der Name oben führt zurück zu allen. Außerhalb bleibt die allgemeine „Übersicht“ mit ihren Hinweisen zu Geräten und Sicherungen. Beide heißen gleich **[E]**, denn in der Navigation steht immer nur eine.

### Vorjahr als Vorlage (A-10)

Skizzen angenommen am 01.01.2027.

- **Auswahl [E]:** Im Fenster „Neue Veranstaltung“ lässt sich eine frühere wählen. Voreingestellt ist „Ohne Vorlage“, damit niemand versehentlich den falschen Lauf übernimmt. Der Übungslauf steht nicht zur Wahl.
- **Was übernommen wird [E]:** Wettbewerbe mit Strecke, Startzeit und Wertung, die Altersklassen und der Ort. Meldungen, Startnummern und Zeiten bleiben bei der Vorlage. Das Fenster zählt die Wettbewerbe vorher auf.
- **Vorschlag für den Tag [E]:** derselbe Wochentag um dasselbe Datum, mit der Bitte zu prüfen. Liegt die Vorlage mehrere Jahre zurück, ist es der nächste Termin, der noch kommt **[V]**. Bei einem Lauf, der sich nach Ostern oder Silvester richtet, passt der Vorschlag nicht.
- **Name [E]:** Die Jahreszahl der Vorlage zählt weiter, aus „Herbstlauf 2026“ wird „Herbstlauf 2027“. Beginnt der Name mit einer Nummer, zählt auch sie weiter, aus „12. Herbstlauf“ wird „13. Herbstlauf“ **[E]**. Ein Datum am Anfang, etwa „1. Mai-Lauf“, bleibt **[V]**.
- **Eigene Eingaben bleiben [V]:** Wer Name, Tag oder Ort schon geändert hat, behält das auch nach der Wahl einer anderen Vorlage.
- **Danach [V]:** Die Seite „Vorbereiten“ öffnet sich. Eine Meldung bittet, Strecken und Startzeiten zu prüfen, und bleibt stehen, bis sie jemand schließt.
- **Fassung der Altersklassen [V]:** Die neue Veranstaltung bekommt dieselbe Fassung wie die Vorlage, auch wenn es inzwischen eine neuere gibt. Die neuere lässt sich auf der Seite wählen. Eigene Altersklassen des Vereins kommen dagegen in ihrem heutigen Stand.

Noch nicht auf der Seite, obwohl die Datenbank es kennt oder eine Anforderung es verlangt: Zielschluss (A-12), Läufe auf der Bahn und andere Rundung (A-110).

## Meldeliste und Meldung eintippen

Beim Bauen festgelegt:

- **Wer was darf [E]:** Alle Angemeldeten sehen die Meldeliste. Eintippen, ändern und entfernen dürfen Meldestelle und Vereinsverwaltung. Die Auswertung sieht die Liste ohne Änderungsmöglichkeit, ebenso alle bei einer abgeschlossenen Veranstaltung.
- **Ein Weg für alles [V]:** Eine getippte Meldung läuft durch dieselbe Logik wie eine eingelesene. Personen werden also in beiden Fällen gleich wiedererkannt.
- **Vorschläge beim Eintippen [E]:** Die Seite schlägt nur Personen vor, die in dieser Veranstaltung schon gemeldet sind, zum Beispiel für eine zweite Strecke. Läufer aus früheren Veranstaltungen kommen dazu, sobald eine Seite deren Zustimmung festhalten kann (A-34).
- **Änderung am Namen [V]:** Sie gilt für die Person, also auch für ihre anderen Meldungen. Verein und Ort gelten für den Lauftag.
- **Zwei Computer [V]:** Hat inzwischen jemand anderes dieselbe Person geändert, wird nichts überschrieben. Die Seite bittet, die Meldung neu zu öffnen.
- **Suchen [E], 01.01.2027:** Die Liste folgt, sobald man 0,2 Sekunden nicht tippt. Sonst käme bei vielen Meldungen jeder Buchstabe auf einem alten Laptop verspätet an.
- **Suche ohne Treffer [V]:** Die Seite sagt, dass keine Meldung passt, und ein Knopf hebt Suche und Auswahl zusammen auf.
- **Lange Listen [V]:** Die Überschriften der Spalten bleiben beim Scrollen oben stehen, wie bei allen Tabellen in breiten Fenstern.
- **Startliste (A-16) [V]:** Der Knopf „Startliste (PDF)“ steht über der Meldeliste, auch für die Auswertung und bei einer abgeschlossenen Veranstaltung. Zuerst ist der Wettbewerb gewählt, den die Liste gerade zeigt. Was auf dem Blatt steht, regelt das [PDF-Design](2026-12-30-pdf-design.md).
- **Entfernte Meldung und Sicherung [E]:** Wird die Person mit ihrer letzten Meldung gelöscht, entsteht kein Vermerk über gelöschte Läufer. Eine ältere Sicherung bringt sie also zurück. Anders ist es, wenn jemand die Löschung seiner Daten verlangt (ADR 0019).
- **Erinnerung an die Sicherung [E]:** Sie erscheint jetzt auch, sobald es eine Veranstaltung gibt, nicht erst mit dem ersten verbundenen Gerät.

Noch nicht auf den Seiten: die Zustimmung zum Merken (A-34), das Sortieren über die Spalten. Andere Schreibweisen eines Vereins führt die Seite „Vereine“ zusammen.

## Meldungen einlesen

Beim Bauen festgelegt, **[V]**, wo nichts anderes steht:

- **Wo die Datei liegt [E]:** nur im Arbeitsspeicher des Browsers. Der Server bekommt sie für jeden Schritt neu und legt sie nirgends ab. Gespeichert werden am Ende die Meldungen, der Dateiname (verschlüsselt) und der Zeitpunkt.
- **Eine Logik:** Vorschau und Übernehmen rechnen mit demselben Code. Die Vorschau speichert nur nicht.
- **Spalten:** Die Seite zeigt zu jeder Spalte, was sie bedeutet, und bis zu drei Beispiele. Stehen Vor- und Nachname in einer Spalte, zeigt sie, wie die Namen getrennt werden. Jede Bedeutung gibt es nur einmal; wer sie neu vergibt, erfährt, welche Spalte sie verloren hat.
- **Blatt, Buchstaben, Überschriften:** Diese Fragen erscheinen nur, wenn es etwas zu wählen gibt.
- **Unbekannter oder fehlender Wettbewerb:** Der Verein kann ihn einem vorhandenen Wettbewerb zuordnen. Sonst werden diese Zeilen nicht übernommen.
- **Schon gemeldet:** Die Meldung bleibt, wie sie ist. Nur eine leere Startnummer wird ergänzt. Steht in der Datei eine andere Nummer, bleibt die gespeicherte, und die Seite sagt das.
- **Rückgängig machen [E]:** Die Meldeliste bietet es für die zuletzt eingelesene Datei an, danach für die davor. Entfernt werden ihre Meldungen und die von ihr ergänzten Startnummern, dazu Vereine, die sonst niemand braucht. Eine Nummer, die inzwischen jemand geändert hat, bleibt.
- **Nicht übernommene Zeilen [E]:** Sie lassen sich in der Meldeliste und in der Übersicht ansehen, bis die Seite neu geladen wird, auch nachdem Startnummern vergeben sind. Gespeichert werden sie nicht.
- **Gesperrter Computer [E]:** Datei und Auswahl bleiben im Arbeitsspeicher. Wer danach wieder auf „Datei einlesen“ geht, macht dort weiter. Meldet sich jemand anderes an, ist die Datei vergessen.
- **Grenzen:** Namen, Vereine und Orte haben höchstens 200 Zeichen, Startnummern höchstens sechs Ziffern, wie beim Eintippen. Die Vorschau listet höchstens 1.000 Zeilen auf.
- **Dauer:** Bei 1.500 erfundenen Meldungen brauchte die Vorschau auf dem Entwicklungsrechner rund 1 Sekunde, das Übernehmen mit SQLite knapp 3 (gemessen am 30.12.2026).

Noch nicht auf der Seite: die Zuordnung der Spalten für das nächste Mal merken, und eine Zeile direkt in der Vorschau verbessern.

## Startnummern vergeben

Entschieden am 31.12.2026: **[E]** für die ersten vier Punkte und dafür, dass sich eine Vergabe zurücknehmen lässt. Der Rest ist **[V]**.

- **Weg dorthin:** Solange jemandem eine Nummer fehlt, bietet die Meldeliste „Startnummern vergeben“ als nächsten Schritt an. Außerdem lässt sie sich auf Meldungen ohne Nummer einschränken.
- **Vorschlag für die erste Nummer:** Hat der Wettbewerb schon Nummern, geht es nach der höchsten weiter. Sonst beginnt er beim nächsten Hunderter, z. B. 1, 101 und 201. So sind die Wettbewerbe unterscheidbar, und für Nachmeldungen bleibt Platz.
- **Vergebene Nummern:** Sie werden übersprungen, und die Seite nennt ihre Zahl. Überschneiden sich zwei Wettbewerbe, lässt sich nichts vergeben.
- **Leeres Feld:** Der Wettbewerb bekommt keine Nummern, z. B. ein Lauf für Kinder.
- **Zurücknehmen:** Die Meldeliste bietet es für die letzte Vergabe an, danach für die davor, in einer Reihe mit den eingelesenen Dateien. Das geht, solange es keine Zeiten gibt. Nummern, die vorher da waren oder die inzwischen jemand geändert hat, bleiben. Die Rückfrage warnt, falls die Nummern schon ausgegeben sind.
- **Beispiele:** Die Seite zeigt die erste und die letzte Person je Wettbewerb. Gespeichert wird genau das, was sie berechnet hat, alles oder nichts.
- **Zwei Computer:** Hat inzwischen jemand eine Nummer vergeben oder eine Meldung entfernt, wird nichts gespeichert. Die Seite zeigt den neuen Stand, und man prüft noch einmal.
- **Danach:** Es geht zur Übersicht der Veranstaltung.

Noch nicht auf der Seite: ein Vorrat gedruckter Nummern mit Lücken (A-36). Eine einzelne Nummer lässt sich in der Meldeliste ändern oder löschen.

## Übersicht

Beim Bauen festgelegt, **[V]**, wo nichts anderes steht:

- **Einstieg:** Wer eine Veranstaltung in der Liste öffnet, landet hier. Eine neue beginnt bei „Vorbereiten“, weil sie zuerst Wettbewerbe braucht.
- **Nächster Schritt:** Die Seite nennt genau einen, in dieser Reihenfolge: Wettbewerbe anlegen, Meldungen aufnehmen, Startnummern vergeben, Lauftag. Wer ihn nicht machen darf, liest zum Beispiel „Das macht die Meldestelle“ **[E]**.
- **Wettbewerbe ohne Wertung [E]:** Fehlende Startnummern halten den Ablauf dort nicht auf, denn ein Lauf für Kinder kann ohne auskommen. Sie stehen unter „Noch offen“, und die Meldeliste bietet „Startnummern vergeben“ weiter an.
- **Noch offen:** nicht übernommene Zeilen der letzten Datei, Meldungen ohne Startnummer und Meldungen ohne Altersklasse. Wettbewerbe ohne Wertung brauchen keine Altersklasse.
- **Sprung in die Liste [E]:** Die Meldeliste zeigt dann gleich nur die gemeinten Meldungen. Der Filter ist sichtbar und lässt sich abwählen.

- **Nach dem Lauf:** Sobald es Zeiten gibt, nennt die Seite die Personen ohne Zeit, danach die Auswertung. Fehlende Startnummern sind dann kein nächster Schritt mehr, sie stehen unter „Noch offen“.

Der Schritt „Auswertung“ führt zur Seite „Ergebnisse“. Ab dem Tag nach dem Lauf nennt die Übersicht stattdessen den Abschluss, damit ihn niemand vergisst: Bis dahin ändert ein Umzug oder ein anderer Verein die Ergebnisse noch. Die Ergebnisse bleiben daneben erreichbar.

## Zeiten einlesen

Beim Bauen festgelegt, **[V]**, wo nichts anderes steht:

- **Wer darf das:** Auswertung und Vereinsverwaltung.
- **Eine Seite statt zwei Schritte:** Spalten, Art der Zeiten und Ergebnis der Prüfung stehen untereinander, weil nur zwei Spalten zählen. Gespeichert wird erst mit dem Knopf oben.
- **Dateien ohne Überschriften:** Steht links eine Startnummer und daneben eine Zeit, wie bei TriaZeit, erkennt RunnersDesk die Spalten selbst.
- **Uhrzeiten:** Für jeden Wettbewerb wird der tatsächliche Start eingetragen. Der geplante steht nicht im Feld, denn er wird nie verwendet. Fehlt ein Start, bleiben nur die Zeiten dieses Wettbewerbs liegen.
- **Uhr im Ziel:** Ging sie vor oder nach, gleicht das ein Feld in Sekunden aus. Nötig ist es nur, wenn Start und Ziel verschiedene Uhren hatten.
- **Mehrere Zeiten für eine Startnummer:** Die Seite fragt gleich hier, welche stimmt, und nicht erst bei den offenen Fällen wie in der Skizze. Der Server hebt von der Datei nichts auf, danach wären die beiden Zeiten also nicht mehr bekannt. Wer nichts wählt, ändert für diese Person nichts: Eine gespeicherte Zeit bleibt, auch beim Ersetzen, und die Auswahl nennt sie.
- **Dieselbe Zeit mehrmals:** Das ist keine Frage. Manche Programme schreiben jede Person in die Gesamtliste und noch einmal in die ihrer Altersklasse.
- **Vorhandene Zeiten:** Eine andere gespeicherte Zeit bleibt, bis jemand ausdrücklich das Ersetzen ankreuzt, zum Beispiel nach einer falschen Startzeit. Dieselbe Datei noch einmal einzulesen ändert nichts.
- **Unmögliche Zeiten [V]:** Ist die schnellste Laufzeit eines Wettbewerbs für die Strecke unmöglich, sagt die Seite das und nennt die wahrscheinliche Ursache, etwa Uhrzeiten statt Laufzeiten. Zu schnell heißt unter 2:00 min je Kilometer (unter 1000 m: 1:30), zu langsam über 20 min je Kilometer oder ohne bekannte Strecke ab sechs Stunden. Übernehmen geht trotzdem.
- **Laufzeit 0:** „0:00:00“ zählt nicht als Laufzeit, sonst wäre diese Person die Erste. Dasselbe gilt für eine Uhrzeit, die nicht nach dem Start liegt.
- **Nicht übernommene Zeiten:** Sie stehen danach mit dem Grund in der Übersicht unter „Noch offen“, wie bei den Meldungen nur, bis die Seite neu geladen wird.
- **Immer erreichbar:** „Zeiten“ steht auch links in der Navigation. Eine falsche Startzeit fällt oft erst auf, wenn alle eine Zeit haben und die Übersicht schon zur Auswertung führt.
- **Vorschau und Speichern** nutzen dieselbe Logik.
- **Rückgängig machen [E]:** Die Übersicht der Veranstaltung bietet es für die zuletzt eingelesene Datei mit Zeiten an, danach für die davor. Neue Zeiten werden entfernt, ersetzte bekommen ihren früheren Wert zurück **[V]**. Hat jemand eine Zeit danach geändert, bleibt sie **[V]**. Nach dem Abschluss geht es nicht mehr. Sind alle Zeiten wieder weg, lässt sich auch das Einlesen der Meldungen rückgängig machen. Dateien, die vor dieser Änderung eingelesen wurden, kennt RunnersDesk nicht.

#

## Offene Fälle klären

Beim Bauen festgelegt, alles **[V]**:

- **Was die Seite zeigt:** Personen ohne Zeit in Wettbewerben mit Wertung, alle mit genau gleicher Zeit und alle, zu denen der Verein schon etwas entschieden hat. „Nicht gestartet“ trotz vorhandener Zeit ist ein Widerspruch und zählt als offen.
- **Speichern:** Jede Entscheidung wird sofort gespeichert. Entschiedenes bleibt an seinem Platz stehen und lässt sich ändern, bis die Veranstaltung abgeschlossen ist.
- **Entscheidungen ohne Zeit:** „Nicht gestartet“, „Aufgegeben“ und „Disqualifiziert“. Alternativ lässt sich eine Laufzeit eintippen, zum Beispiel von einem Zettel. Eine Zeit aus einer Datei ersetzt das nie.
- **Eingetippte Zeit ändern [E]:** Sie bleibt auf der Seite stehen und lässt sich mit „Zeit ändern“ berichtigen oder wieder entfernen, 31.12.2026. Zeiten aus einer Datei ändert man weiterhin über die Datei. Hat inzwischen jemand an einem anderen Computer die Zeit geändert, zeigt die Seite zuerst den neuen Stand.
- **Eine Person mit Zeit disqualifizieren:** Das geht auf der Seite „Ergebnisse“, denn hier stehen nur offene und entschiedene Fälle. Danach steht die Person auch hier, und die Entscheidung lässt sich ändern.
- **Grund einer Disqualifikation [E]:** Ein freiwilliges Feld, höchstens 500 Zeichen, verschlüsselt gespeichert. Bisher zeigt ihn nur diese Seite. Wählt jemand eine andere Entscheidung, wird der Grund gelöscht.
- **Gleiche Zeit bei dreien oder mehr:** Jede Person bekommt eine Zahl, gleiche Zahlen bedeuten einen gemeinsamen Platz. Gespeichert wird, sobald alle eine Zahl haben.
- **Neue Zeit nach der Entscheidung:** Ändert sich eine der gleichen Zeiten, ist die Entscheidung für diese Person vergessen. Sonst könnten sich zwei einen Platz teilen, obwohl eine schneller war.
- **Wer was darf:** Nur die Auswertung und die Vereinsverwaltung.

## Ergebnisse

Beim Bauen festgelegt, **[V]**, wo nichts anderes steht:

- **Was die Seite zeigt:** Plätze und Zeiten eines Wettbewerbs, zuerst eines mit Wertung. Über der Tabelle steht, was noch zu klären ist, mit dem Weg dorthin.
- **Fehlende Altersklasse [V]:** Die Seite und der Abschluss nennen, bei wie vielen im Ziel sie fehlt, und führen in die gefilterte Meldeliste. In einer Liste nach Altersklasse oder Geschlecht stehen diese Personen unter der Tabelle mit ihrer Zeit und dem Grund.
- **Gleiche Zeit ohne Entscheidung:** Der Platz ist „offen“, auf der Seite und in der PDF bleibt er leer. Offen ist er nur dort, wo es darauf ankommt: Eine Frau und ein Mann mit gleicher Zeit haben trotzdem beide ihren Platz in der eigenen Wertung.
- **Ergebnisliste:** gesamt, nach Geschlecht oder nach Altersklasse. Die Skizze nannte zusätzlich „Nach Altersklasse und Geschlecht“. Beim DLV sind die Altersklassen schon nach Geschlecht getrennt, deshalb fehlt diese Auswahl.
- **Kinder und Jugendliche ausblenden (A-69):** Ein Schalter, anfangs aus **[E]**, 31.12.2026. Es gilt der Tag der Veranstaltung. Ist nur der Jahrgang bekannt, zählt das ganze Jahr des 18. Geburtstags noch dazu. Ohne Jahrgang kann RunnersDesk das nicht erkennen, dann nennt die Seite die Anzahl.
- **Urkunden:** für alle im Ziel oder die ersten drei gesamt, je Geschlecht oder je Altersklasse. Können bei gleicher Zeit noch mehrere Dritte werden, bekommen alle davon eine Urkunde. Die Urkunde sagt, worin der Platz gilt, zum Beispiel „Altersklasse W40“ oder „Gesamtwertung“.
- **Teilnahmeurkunde:** Bei der mitgelieferten Urkunde ist das die Auswahl „Kein Platz“ statt einer eigenen Vorlage wie in der Skizze. In einem Wettbewerb ohne Wertung ist es die einzige Art, und eine Ergebnisliste gibt es dort nicht.
- **Jemanden disqualifizieren:** Ein Knopf über der Tabelle öffnet die Auswahl der Person. Ein Knopf in jeder Zeile würde die Tabelle verbreitern und wäre schnell versehentlich gedrückt. Den Grund zeigt nur die Seite „Offene Fälle klären“, denn die Ergebnisse sehen mehr Personen.
- **Wer was darf:** Wer die Meldungen sehen darf, sieht auch die Ergebnisse und erstellt PDFs. Disqualifizieren dürfen nur die Auswertung und die Vereinsverwaltung.
- **Nach dem Abschluss:** Listen und Urkunden lassen sich weiter erstellen.
- **Zeiten neu einlesen:** Dafür steht „Zeiten“ links in der Navigation, einen eigenen Knopf wie in der Skizze gibt es nicht.

- **Spalten (A-62) [E]:** Platz, Name und Zeit stehen immer in der Liste, alles andere lässt sich abwählen. RunnersDesk merkt sich die Wahl für den ganzen Verein. Skizze 22 angenommen am 01.01.2027.
- **Liste ohne Namen [V]:** Dann steht die Startnummer immer da, sonst wüsste niemand, wem eine Zeit gehört.
- **Wann die Spalten gemerkt werden [V]:** sobald die PDF erstellt ist, nicht schon beim Anklicken.
- **Vorlage der Urkunde [E]:** Gibt es eigene Vorlagen, steht die Auswahl oben im Dialog. RunnersDesk merkt sie sich je Wettbewerb, sobald die PDF erstellt ist, auch nach dem Abschluss. Mehr dazu im Abschnitt „Eigene Urkunden“.

## Abschluss

Beim Bauen festgelegt, **[V]**, wo nichts anderes steht:

- **Wer was darf:** Abschließen können die Auswertung und die Vereinsverwaltung, wieder öffnen nur die Vereinsverwaltung **[E]**. Andere lesen dort „Das macht die Vereinsverwaltung“.
- **Offene Fälle [E]:** Die Seite zählt sie je Wettbewerb auf und führt zu „Offene Fälle klären“. Abschließen geht trotzdem, die Rückfrage nennt dann die Anzahl und die Folge.
- **Was danach fest ist [E]:** Die Rückfrage nennt Zeiten und Entscheidungen, Meldungen und Startnummern, Vereine, Wohnorte und Altersklassen in den Ergebnissen sowie Name, Tag, Ort und Wettbewerbe.
- **Zwei Computer:** Sind inzwischen mehr oder weniger Fälle offen als angezeigt, schließt RunnersDesk nicht ab. Die Rückfrage nennt die neue Anzahl, und man bestätigt noch einmal. Wird gleichzeitig eingelesen oder eine Meldung gespeichert, wartet der Abschluss.
- **Zeitpunkt:** Die Seite zeigt, seit wann die Veranstaltung abgeschlossen ist. Öffnet sie jemand wieder, wird der Zeitpunkt gelöscht. Ab ihm zählt später die Frist für die Uhrabgleiche ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)), die heute noch nichts löscht.
- **Danach:** Ergebnislisten und Urkunden lassen sich weiter erstellen. Das Icon oben links läuft einmal ein (`docs/erscheinungsbild.md`).

## Läuferdatei

Skizzen 13 bis 15 angenommen am 01.01.2027 **[E]**. Umgesetzt wird in drei Schritten: Liste und Einzelseite (gebaut), Zustimmung und automatisches Löschen der Kontaktdaten (gebaut), Aufräumen und Datenausgabe (gebaut).

- **Platz [E]:** „Läufer“ steht in der allgemeinen Navigation neben „Veranstaltungen“, denn die Datei gilt für alle Veranstaltungen.
- **Wer was darf [E]:** Meldestelle und Vereinsverwaltung sehen und ändern die Läufer. Daten ausgeben, löschen und aufräumen darf nur die Vereinsverwaltung. Die Auswertung sieht die Läuferdatei nicht.
- **Zustimmung [E]:** „Meldung eintippen“ hat ein Häkchen, das nicht vorausgewählt ist. Beim Einlesen lässt sich eine Spalte mit der Zustimmung zuordnen. Ändern und zurücknehmen lässt sie sich auf der Einzelseite.
- **Kein Häkchen ist kein Widerruf [V]:** Hat jemand früher zugestimmt und fehlt das Häkchen bei einer neuen Meldung oder in einer Datei, bleibt die Zustimmung. Wer schon gemeldet ist, bekommt durch erneutes Einlesen keine Zustimmung.
- **Vorschläge [E]:** „Meldung eintippen“ schlägt zuerst Personen dieser Veranstaltung vor, danach Personen der Läuferdatei, die zugestimmt haben und einen Jahrgang haben. Ohne Jahrgang wäre die Person nicht sicher wiederzuerkennen.
- **Datei rückgängig machen [V]:** Damit verschwinden auch die Zustimmungen, die nur aus dieser Datei stammen. Sonst blieben alle Personen einer falschen Datei in der Läuferdatei.
- **Kontaktdaten (ADR 0019):** Ohne Zustimmung löscht der Server E-Mail, Telefon und Anschrift 3 Monate nach dem letzten Lauf. Er prüft das beim Start und danach einmal am Tag. Wer von Hand angelegt ist und noch keinen Lauf hat, behält sie. In Sicherungen stehen sie, bis diese gelöscht werden.
- **Tag der Zustimmung [V]:** Gespeichert wird der Tag, an dem jemand das Häkchen setzt. Andere Änderungen lassen ihn stehen.
- **Speichern [V]:** Wie beim Vorbereiten wird jedes Feld beim Verlassen gespeichert. Hat jemand an einem anderen Computer ein anderes Feld derselben Person geändert, bleiben beide Änderungen. War es dasselbe Feld, gilt der fremde Stand, und die Seite sagt das.
- **Frühere Veranstaltungen [V]:** Name, Geschlecht und Geburt gelten auch für vergangene Veranstaltungen, solange sie nicht abgeschlossen sind, denn dort war die Angabe schon immer falsch. Verein und Wohnort gelten erst ab heute. In einer abgeschlossenen Veranstaltung folgt nur der Name.
- **Anlegen [V]:** Ein kleines Fenster fragt nach Name und Geburt und nennt Personen, die schon da sein könnten. Alles Weitere steht auf der Einzelseite.
- **Mehrfach in der Liste:** Wer nicht zugestimmt hat, wird in einer anderen Veranstaltung nicht wiedererkannt (A-34) und steht deshalb einmal je Veranstaltung in der Liste.
- **Löschen [V]:** Die Rückfrage nennt, was gelöscht wird und was bleibt, und warnt, wenn die Person noch für eine kommende Veranstaltung gemeldet ist.
- **Aufräumen (ADR 0019):** Wer seit 3 Jahren an keinem Lauf teilgenommen hat, steht auf der Seite „Aufräumen“. Ein Hinweis unter „Läufer“ führt dorthin. Gelöscht wird nur, was jemand auf dieser Seite bestätigt. Auch wer zugestimmt hat, steht dort, denn die Frist zählt ab dem letzten Lauf.
- **Behalten [E]:** Wer kein Häkchen hat, bleibt und steht in einem Jahr wieder in der Liste. Sind alle Häkchen weg, heißt die Taste „Alle behalten“ **[V]**.
- **Inzwischen wieder gemeldet [V]:** Meldet jemand eine Person an, während die Liste offen ist, wird sie nicht gelöscht.
- **Ohne jede Meldung [V]:** Bei Personen, die von Hand angelegt wurden, zählt die Frist ab dem Tag des Anlegens.
- **Frist [V]:** 1 bis 10 Jahre, voreingestellt 3. Sie steht in den Einstellungen unter „Läufer“ und gilt für den ganzen Verein.
- **Daten ausgeben [V]:** Die PDF enthält alle gespeicherten Angaben, auch solche, die auf keiner Seite stehen (Anschrift, Nationalität), und alle Meldungen mit Ergebnis und dem Grund einer Disqualifikation. Bei der Person steht ausdrücklich, was nicht gespeichert ist. Wer mehrfach in der Liste steht, braucht je Eintrag eine PDF.

## Vereine zusammenführen (A-09)

Skizze 20 angenommen am 01.01.2027 **[E]**. Die Seite „Vereine“ ist über einen Knopf auf der Seite „Läufer“ erreichbar.

- **Wer was darf [E]:** nur die Vereinsverwaltung, denn eine Änderung betrifft die Listen aller Veranstaltungen. Dafür gibt es ein eigenes Recht, damit sich das später leicht ändern lässt.
- **Zusammenführen [E]:** Man wählt zwei oder mehr Vereine aus und entscheidet, welcher Name bleibt. Vorausgewählt ist der mit den meisten Läufern. Die anderen Namen bleiben als Schreibweisen gespeichert und führen künftig zum richtigen Verein, auch beim Einlesen.
- **Abgeschlossene Veranstaltungen [E]:** Auch ihre Listen zeigen danach den gewählten Namen. Schon gedruckte Listen können davon abweichen.
- **Nicht rückgängig zu machen [E]:** Die Rückfrage sagt das vorher.
- **Umbenennen [E]:** Der alte Name bleibt als Schreibweise. Gehört der neue Name schon einem anderen Verein, lehnt die Seite ab und verweist auf das Zusammenführen.
- **Vorschläge [E]:** RunnersDesk nennt ähnliche Namen, führt aber nie selbst etwas zusammen. Nach „Verschiedene Vereine“ kommt derselbe Vorschlag nicht wieder.
- **Was als ähnlich gilt [V]:** gleiche Wörter in anderer Reihenfolge, mit oder ohne „e. V.“ und Gründungsjahr, oder ein einzelner Tippfehler. Verschiedene Zahlen gelten als verschiedene Vereine, zum Beispiel „Lauftreff 1“ und „Lauftreff 2“. Ein Name ohne „SV“ davor fällt nicht auf, dafür gibt es die Auswahl von Hand.
- **Viele Vorschläge [V]:** Zuerst stehen drei da, ein Knopf zeigt alle.
- **Anzahl der Läufer [V]:** Gezählt wird, wer heute für den Verein startet oder es in einer Veranstaltung getan hat, jede Person einmal.
- **Übungslauf [V]:** Erfundene Vereine erscheinen nicht auf der Seite. Ein Name, den nur der Übungslauf benutzt, ist frei.

## Name, Logo und Farbe des Vereins (A-67)

Skizze 21 angenommen am 01.01.2027 **[E]**. Die Seite „Verein“ steht als erste in den Einstellungen.

- **Wer was darf [E]:** nur die Vereinsverwaltung. Dafür gibt es ein eigenes Recht, damit sich das später leicht ändern lässt.
- **Nur eine Farbe [E]:** zuerst die Hauptfarbe. Zweitfarbe und Schrift der Überschriften kommen später.
- **Zu helle Farbe [E]:** Ist sie für Schrift auf weißem Papier zu hell, erscheinen Überschriften dunkel. Nur der Tabellenkopf behält die Farbe. Die Seite sagt das sofort.
- **Wo Logo und Farbe erscheinen:** auf Ergebnislisten, Startlisten und Urkunden. Das Logo steht außerdem oben links neben dem Icon, in schmalen Fenstern anstelle des Namens. Die PDF mit den Daten einer Person zeigt nur die Farbe.
- **Urkunde ohne Logo [V]:** Ein Häkchen beim Erstellen lässt es weg, zum Beispiel für Papier, auf dem schon eines ist.
- **Welche Bilder gehen [V]:** alles, was der Browser anzeigen kann, zum Beispiel PNG, JPEG oder SVG. Der Browser verkleinert das Bild auf höchstens 800 Pixel und macht ein PNG daraus. Eine Grenze für die Größe der Datei braucht es deshalb nicht, und Angaben wie der Aufnahmeort eines Fotos fallen weg. Der Server prüft vor dem Speichern, ob eine PDF das Bild zeigen kann.
- **Farben aus dem Logo [V]:** Die Seite bietet bis zu drei an, die häufigste zuerst. Weiß, Grau und Schwarz zählen nicht.
- **Dunkles Design [V]:** Das Logo steht dort immer auf einer weißen Fläche. Die meisten Logos sind für Papier gemacht.
- **Neuer Name [V]:** Er gilt sofort für alle, die angemeldet sind. Schon erstellte PDFs ändern sich nicht.

Noch nicht dabei: Zweitfarbe, Schrift der Überschriften, die Hauptfarbe als Akzent in der Oberfläche, Logo in der Live-Anzeige.

## Ausgabe als Excel-Datei (A-08)

Skizzen angenommen am 01.01.2027. Die Technik steht in [ADR 0052](../adrs/0052-excel-dateien-mit-spreadcheetah-schreiben.md).

| Knopf | Inhalt | Wer |
|---|---|---|
| Meldeliste (Excel) | alle Meldungen oder ein Wettbewerb, nach Wettbewerb und Name sortiert | alle, die die Meldeliste sehen |
| Ergebnisliste (Excel) | je Wettbewerb ein Blatt, oder nur der angezeigte | alle, die die Ergebnisse sehen |
| Läufer (Excel) | alle Angaben zur Person | nur die Vereinsverwaltung |

- **Namen der Knöpfe [E]:** Sie heißen wie die der PDFs, nur mit „(Excel)“.
- **Wieder einlesen [E]:** RunnersDesk erkennt die Spalten der Meldeliste und der Läufer selbst. Anschrift, E-Mail, Telefon und Nationalität liest es noch nicht ein.
- **Meldeliste auf einem Blatt [E]:** Der Wettbewerb ist eine Spalte, weil sich beim Einlesen nur ein Blatt wählen lässt. Die Liste ist für den Verein selbst und zeigt deshalb alle Namen. Der Dialog verweist zum Aushängen auf die Startliste.
- **Ergebnisse wie in der PDF [E]:** Es gelten die Spalten der letzten Ergebnisliste und dieselben Möglichkeiten, Namen zu kürzen oder auszublenden. Dazu kommt der Platz bei den Frauen oder Männern. Wer keinen Platz hat, steht mit dem Grund am Ende. Ein noch nicht entschiedener Platz bleibt leer, und wer keine Zeit hat, fehlt **[V]**.
- **Läufer [E]:** Vorausgewählt ist „Nur wer zugestimmt hat“. Hat niemand zugestimmt, gibt es nur „Alle“ **[V]**. Der Dialog weist darauf hin, dass die Daten in der Datei nicht mehr verschlüsselt sind.
- **Gelöschte Personen [V]:** In der Meldeliste bleiben Startnummer, Wettbewerb und Altersklasse stehen, sonst nichts.
- **Übungslauf [V]:** Der Name jedes Blatts beginnt mit „Übung“.
- **Zahlen, Zeiten und Datum:** Sie stehen als Werte in der Datei, damit Excel damit sortieren und rechnen kann.

## Eigene Urkunden (A-64)

Skizzen 23 bis 25 angenommen am 01.01.2027 **[E]**. Der Bereich „Urkunden“ steht in den Einstellungen unter „Verein“. Alles hier ist **[V]**, wo nichts anderes steht.

- **Wer was darf [E]:** Vorlagen ändert vorerst nur die Vereinsverwaltung, mit einem eigenen Recht. Wer Urkunden druckt, wählt eine Vorlage aus.
- **Mehrere Vorlagen [E]:** zum Beispiel eine für die Kinderläufe. Die mitgelieferte Urkunde lässt sich nicht ändern, aber kopieren. Die Kopie ist eine eigene Vorlage und übernimmt spätere Änderungen an Farbe und Texten nicht.
- **Hintergrund [E]:** eine PDF oder ein Bild, oder weißes Papier. Bei einer PDF gelten die erste Seite und deren Größe. Gespeichert wird sie so, wie man sie im PDF-Programm sieht, also auch gedreht oder zugeschnitten.
- **Bilder:** Der Browser macht daraus ein JPEG mit höchstens 3508 Pixeln, das reicht für A4 mit 300 dpi. Angaben wie der Aufnahmeort eines Fotos fallen dabei weg.
- **Grenzen:** 10 MB je Hintergrund, weil er in jeder Sicherung steckt, 60 Felder je Urkunde, 5 cm bis 1 m je Seite.
- **Andere Größe:** Die Felder wandern mit und behalten ihren Platz auf der Seite, die Schrift passt sich an.
- **Gestalten [E]:** Felder lassen sich mit der Maus ziehen, mit den Pfeiltasten um 1 mm bewegen und mit Entf löschen. Beim Ziehen rasten sie in der Mitte ein. Ein Rest bleibt immer auf der Seite, damit man das Feld wiederfindet.
- **Angaben in eckigen Klammern [E]:** „[Name]“ füllt RunnersDesk für jede Person aus. Kennt es ein Wort in Klammern nicht, nennt die Seite das sofort und speichert den Text so lange nicht.
- **Kein Knopf zum Speichern [E]:** Jede Änderung gilt sofort. „Rückgängig“ geht 30 Schritte zurück, ein getipptes Wort oder einmal Ziehen ist ein Schritt. Ein neuer Hintergrund oder eine andere Größe lässt sich damit nicht zurücknehmen.
- **Ansicht wie gedruckt:** Die Seite benutzt dieselben Schriften wie die PDF. Ein Häkchen zeigt einen sehr langen Namen, und „Probe als PDF“ erstellt eine Urkunde für eine erfundene Person.
- **PDF im Browser:** Zum Anzeigen dient pdf.js von Mozilla (Apache-2.0). Es ist rund 1,9 MB groß und wird nur geladen, wenn eine Vorlage eine PDF als Hintergrund hat.
- **Name der Datei:** RunnersDesk speichert ihn nicht. Auf der Seite steht deshalb „Eigene PDF“ oder „Eigenes Bild“ statt des Namens aus der Skizze.
- **Drucken [E]:** Nennt eine Vorlage keinen Platz, entfällt die Frage danach. Linien für Unterschriften und Logo gehören zur Vorlage, deshalb gibt es diese Häkchen nur bei der mitgelieferten Urkunde.

Noch nicht dabei: eigene Schrift (A-108), Felder mit mehreren Zeilen, Bilder auf der Urkunde außer Hintergrund und Logo.

## Eigene Altersklassen (A-23, A-25)

Skizzen 29 bis 32 angenommen am 02.01.2027 **[E]**. Der Bereich „Altersklassen“ steht in den Einstellungen zwischen „Verein“ und „Urkunden“. Die Grundlage steht in [ADR 0015](../adrs/0015-konfigurierbare-altersklassen.md).

- **Wer was darf [E]:** Nur die Vereinsverwaltung legt an, ändert und löscht, mit einem eigenen Recht. Auswählen darf, wer „Vorbereiten“ ändern darf.
- **Anfangen [E]:** mit einer Kopie, mit „Walking: bis 64 und ab 65“ oder mit einer einzigen Klasse für jedes Alter. Ganz leer geht es nicht, weil mindestens eine Klasse nötig ist **[V]**.
- **Klassen [E]:** Eingetragen wird nur, ab welchem Alter eine Klasse gilt. Die Seite zeigt daneben, bis wohin sie reicht. Die Namen für Frauen, Männer und nicht-binäre Personen stehen in eigenen Spalten. Bleibt einer leer, gibt es diese Klasse nicht.
- **Gemeinsame Wertung [E]:** Ohne das Häkchen „getrennt werten“ hat jede Klasse nur einen Namen.
- **Klasse hinzufügen [E]:** Das Fenster schlägt Namen im Stil der vorhandenen vor und sagt, was mit der Klasse davor passiert. Beginnt eine neue Klasse mitten in der U14, heißt der ältere Teil weiter U14 und der jüngere zum Beispiel U12. Ein Alter oder ein Name, den es schon gibt, wird abgelehnt.
- **Speichern [E]:** erst mit dem Knopf, anders als auf den meisten Seiten. Eine halb fertige Änderung würde sonst schon Meldungen ändern. Vorher nennt ein Fenster die betroffenen Veranstaltungen mit der Zahl der Meldungen. Wer die Seite ohne Speichern verlässt, wird gefragt **[V]**.
- **Löschen [E]:** Danach lassen sie sich nicht mehr auswählen. Veranstaltungen, die sie verwenden, behalten sie. In der Auswahl steht dann „(Stand dieser Veranstaltung)“ **[V]**.
- **Ein Wettbewerb mit eigenen Klassen [E]:** Das steht im Fenster des Wettbewerbs. Ohne Wertung entfällt die Auswahl.
- **Ausprobieren:** Ein Jahrgang zeigt, in welcher Klasse jemand in diesem Jahr läuft. Zählt das Alter am Tag des Laufs, nennt die Seite beide möglichen Klassen.
- **Grenzen [V]:** 20 Zeichen je Name und ein Alter bis 120. In den PDFs wächst die Spalte „AK“ mit dem längsten Wort.

Noch nicht dabei: Höchststrecken je Klasse, andere Altersgrenzen je Geschlecht.
