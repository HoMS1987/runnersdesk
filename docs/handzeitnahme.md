# Handzeitnahme: was die Regeln sagen

Stand: 23.12.2026. Recherche und Vergleich mit unserem Entwurf. Was daraus folgt, steht in [ADR 0037](adrs/0037-zeiten-runden-und-plaetze.md).

## Auf einen Blick

- Handzeitnahme ist in den Leichtathletikregeln ein offiziell anerkanntes Verfahren, mit klaren Vorgaben.
- Zeiten werden immer aufgerundet: auf der Straße auf die volle Sekunde, auf der Bahn auf die Zehntelsekunde (Abschnitt 2).
- Der Platz richtet sich nach dem Einlauf, nicht nach der gerundeten Zeit; zwei Läufer mit gleicher Zeit können also Platz 5 und 6 haben.
- Weichen genau zwei Uhren voneinander ab, gilt nach der Regel die längere Zeit; A-55 ist jetzt daran angepasst (Abschnitt 4).
- Wer einen Lauf beim Verband genehmigen lässt, verpflichtet sich auf diese Regeln; für andere Läufe sind sie eine gute Richtschnur.
- Handys als Stoppuhr sind weder ausdrücklich erlaubt noch verboten.
- Der Eigentümer hat die Regeln als Standard übernommen, das Runden bleibt einstellbar (Abschnitt 6). Offen sind fünf Fragen an die Vereine (Abschnitt 7).

## 1. Für wen die Regeln gelten

Maßgeblich sind in Deutschland die [Internationalen Wettkampfregeln (IWR)][iwr], Stand 01.11.2025, und die [Deutsche Leichtathletik-Ordnung (DLO)][dlo], Stand 25.07.2026. Im Antrag auf Genehmigung einer Veranstaltung verpflichtet sich der Veranstalter, dass die IWR eingehalten werden (DLO, Anhang 2, Nr. 2.5). Veranstaltungen außerhalb des Stadions müssen laut DLO § 14.6 über den Landesverband angemeldet werden. Ob ein Lauf ganz ohne Verband an die Regeln gebunden ist, ließ sich nicht belegen.

| Thema | Regel | Stelle in den IWR |
|---|---|---|
| Verfahren | Handzeitnahme ist anerkannt | TR19.1 |
| Gerät | Von Hand bedienbare elektronische Zeitmesser mit Digitalanzeige | TR19.5 |
| Start | Die Uhr läuft ab Blitz oder Rauch der Startpistole, nicht ab dem Knall | TR19.7 |
| Ziel | Es zählt der Rumpf an der Ziellinie, nicht Kopf, Arme oder Füße | TR19.2 |
| Wer | Alle Läufer im Ziel bekommen eine Zeit | TR19.3 |
| Anzahl der Uhren | Drei Zeitnehmer für den Sieger und für Rekorde | TR19.8 |
| Runden | Immer aufrunden | TR19.10 |
| Abweichende Uhren | Zwei von drei gleich: diese Zeit. Drei verschiedene: die mittlere. Nur zwei und verschieden: die längere. Verglichen wird nach dem Runden | TR19.11 |
| Platz | Reihenfolge im Ziel; nicht trennbare Läufer sind gleichauf | TR18.2, TR21.1 |
| Automatischer Start | Startet die Uhr automatisch, wird am Ziel aber von Hand gestoppt, sind die Zeiten nicht offiziell | TR19.18 |

Ein Handy mit Zeitanzeige passt dem Wortlaut nach zu TR19.5. Das ist unsere Auslegung, eine Aussage der Verbände dazu wurde nicht gefunden. Den Start von Hand auszulösen (A-43) ist nach TR19.18 richtig. Eine Schusserkennung wäre für genehmigte Läufe ein Rückschritt.

## 2. Runden

| Gemessen | Straße und Gelände | Bahn |
|---|---|---|
| 24:31,00 | 24:31 | 24:31,0 |
| 24:31,01 | 24:32 | 24:31,1 |
| 24:31,98 | 24:32 | 24:32,0 |

Für die Straße nennen die IWR selbst das Beispiel 2:09:44,3 wird 2:09:45. Ausnahme ist die Straßenmeile mit Zehntelsekunden.

Folgen für die Berechnung:

1. Genau speichern und erst die fertige Laufzeit einmal runden, nie Start und Ziel einzeln.
2. Mit ganzen Millisekunden rechnen, damit 24:31,000 nicht durch Rechenfehler zu 24:32 wird.
3. Plätze aus den ungerundeten Zeiten bilden.
4. Von Hand eingetragene volle Sekunden bleiben unverändert. Bei gleicher Zeit entscheidet dann die Reihenfolge, die der Verein angibt.

## 3. Stundenlauf

- Eine Minute vor Schluss und am Ende gibt es ein Signal. Markiert wird die Stelle, die der Fuß zuletzt berührt hat (TR18.3).
- Die Strecke wird auf ganze Meter **abgerundet**: 37 Runden zu 400 m und 150,7 m ergeben 14.950 m.
- TR18.3 gilt laut nationaler Bestimmung nur für Läufe, in denen Rekorde geführt werden. Für kleine Stundenläufe ist es eine Richtschnur.
- Bei Ultraläufen der [DUV][duv] dürfen nicht nur volle Runden zählen.

## 4. Vergleich mit unserem Entwurf

Stand vor der Entscheidung vom 23.12.2026:

| Thema | Stand |
|---|---|
| Zeit ab Startsignal, Start von Hand und korrigierbar (A-43) | passt |
| Zeit und Startnummer getrennt erfassen, Prüfliste (A-44, A-49) | passt |
| Zeit ohne Nummer im Pulk (A-101), Stoppuhr als zweite Quelle (A-51, A-52) | passt |
| Runden der Zeiten | Lücke, mit Abschnitt 2 zu schließen |
| Platz bei gleicher Zeit, gleicher Platz für zwei Läufer | Lücke |
| Hinweis für Helfer: Rumpf an der Linie, Blitz statt Knall | Lücke |
| Stundenlauf: Signal eine Minute vor Schluss, Strecke abrunden | Lücke |
| Zwei Geräte erfassen denselben Läufer (A-55) | weicht ab: bei uns gilt die frühere Zeit, nach TR19.11 die längere |
| Fehlende Reststrecke zählt still als 0 m | besser mit Hinweis, damit sie niemand vergisst |

A-55 ist kein klarer Verstoß. TR19.11 meint Zeitnehmer, die bewusst denselben Läufer stoppen. A-55 meint ein versehentliches doppeltes Tippen. Für zwei verschiedene Geräte liegt die Regel trotzdem nahe, weil sie sich leicht begründen lässt. Der Unterschied beträgt höchstens eine Sekunde, darüber entscheidet ohnehin die Prüfliste.

Die Zeitnahme auf mehreren Handys ist keine unabhängige Kontrolle: Nach dem ersten Tipp verschwindet die Kachel überall (A-103). Wer kontrollieren will, nimmt eine Stoppuhr dazu (A-52).

## 5. Tipps für das Ziel

- **Zeit und Nummer zusammen** nur bis etwa 10 Läufer pro Minute, darüber getrennt und mit einer Zielgasse in Einlaufreihenfolge ([RACE RESULT][rr], Herstellerangabe).
- **Bei getrennter Erfassung** ab und zu eine Nummer zur Zeit notieren. Das erleichtert das Zusammenführen ([RACE RESULT][rr]).
- **Reserve:** eine durchlaufende Stoppuhr und eine Kamera auf die Ziellinie.
- **Start:** Wer drückt, soll die Startperson sehen. Der Schall braucht für 100 m etwa 0,3 Sekunden.

## 6. Entscheidungen des Eigentümers vom 23.12.2026

1. Aufrunden nach der Regel ist der Standard. Der Verein kann es ändern, weil kleine Vereine es vielleicht immer anders gehandhabt haben (A-110).
2. Der Platz richtet sich nach dem Einlauf, ein gleicher Platz nur, wenn der Verein ihn setzt (A-111).
3. Am selben Gerät gilt der erste Tipp, bei zwei Geräten die längere Zeit (A-55).

Einzelheiten stehen in [ADR 0037](adrs/0037-zeiten-runden-und-plaetze.md).

## 7. Fragen an die Vereine

Sie stehen auch in den [Anforderungen](anforderungen-verein.md), Fragen 18 bis 22.

1. Meldet ihr eure Läufe beim Landesverband an, und ist die Strecke amtlich vermessen?
2. Wie rundet ihr heute die Zeiten?
3. Stoppen mehrere Personen dieselben Läufer, und welche Zeit gilt dann?
4. Wer gibt den Start, und wie weit ist der Laptop entfernt?
5. Wie messt ihr beim Stundenlauf die Reststrecke, und wie lang ist die Runde?

## 8. Wie belastbar das ist

Die Regeln aus IWR und DLO in den Abschnitten 1 bis 3 sind am Originaltext geprüft. Die Angaben von DUV und RACE RESULT hat ein automatischer Rechercheschritt gelesen, sie sind nicht nachgeprüft.

Merkblätter der Landesverbände zur Handzeitnahme wurden nicht gefunden. Gesucht wurde nur mit zwei allgemeinen Websuchen, einzelne Verbandsseiten wurden nicht durchgesehen. Der Landesverband des Vereins ist deshalb die beste Adresse für Rückfragen. Regeln für Österreich und die Schweiz sind nicht untersucht.

[iwr]: https://www.leichtathletik.de/fileadmin/user_upload/002_Wettkaempfe/06_Service/01_Regeln-Bestimmungen/IWR_Internationale-Wettkampfregeln.pdf
[dlo]: https://www.leichtathletik.de/fileadmin/user_upload/006_Wir-im-DLV/03_Struktur/DLV_Satzung_Ordnungen/Deutsche_Leichtathletik-Ordnung.pdf
[duv]: https://www.ultra-marathon.org/images/dokumente/DUV-Sport/regelwerk/Durchfhrungsbestimmungen_der_DUV_V2026_10_13_NEU_3.pdf
[rr]: https://raceresult.com/en/documents/ManualTimingGuide.pdf
