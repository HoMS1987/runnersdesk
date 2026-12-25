# 0044. Uhr des Servers in Abschnitten

Datum: 2026-12-25

## Status

Proposed

## Kontext

Alle erfassten Zeiten werden in die Zeit des Servers umgerechnet, also meist in die des Laptops. Der Server hat dafür die Uhr des Betriebssystems abgelesen. Die kann während eines Laufs springen: Der Laptop bekommt Internet und stellt seine Uhr richtig, oder jemand stellt sie um. Alle Zeiten danach wären gegen die davor verschoben. In einer Prüfung am 25.12.2026 fiel auf, dass die Umrechnung Messungen von beiden Seiten eines Sprungs mischt und das Ergebnis trotzdem als genau anzeigt. Dasselbe passiert, wenn ein Ersatz-Laptop mit etwas anderer Uhr übernimmt.

Messungen werden nur angehängt und nie geändert, und ihr Format liegt auch auf den Handys. Was bei der Messung nicht festgehalten wird, fehlt später.

### Weitere geprüfte Wege

| Weg | Warum nicht |
|---|---|
| Vor dem Lauf den Uhrzeitabgleich abschalten lassen | Eine Aufgabe mehr für Helfer, und beim Ersatz-Laptop hilft sie nicht. |
| Die Uhr einmal beim Start ablesen und dann nur noch weiterzählen | Behebt den Sprung, aber nicht den Neustart und den Ersatz-Laptop. Eine beim Start falsche Uhr bliebe außerdem falsch. |
| Den Sprung am Server messen und die Zeiten danach verschieben | Nach einem Neustart oder auf einem anderen Rechner weiß der Server nicht, wie weit seine Uhr vorher abwich. |

## Entscheidung

- Der Server liest die Uhr einmal ab und zählt dann mit der monotonen Uhr weiter. Weichen beide um mehr als 1 Sekunde voneinander ab, beginnt ein neuer **Abschnitt** mit der neuen Uhrzeit. Ebenso nach jedem Programmstart.
- Jede Antwort auf eine Uhrmessung nennt die Kennung des Abschnitts (`serverBase`). Das Handy speichert sie mit der Messung.
- Die Umrechnung verbindet Abschnitte: Die Uhr eines Handys läuft weiter, während die des Servers springt. Ein Handy mit Messungen auf beiden Seiten kennt deshalb den Unterschied, auch für alle anderen Handys. Gibt es mehrere Wege, zählt der genaueste: kurze Laufzeiten und wenig Zeit zwischen den beiden Messungen, denn auch die Uhren von Handy und Laptop laufen langsam auseinander. Gerechnet wird mit höchstens 100 Millionsteln, das ist eine Annahme und nicht an Handys gemessen.
- Verbundene Zeiten richten sich nach dem Abschnitt, der gerade läuft, weil eine Uhr meist umgestellt wird, damit sie stimmt. Gibt es daraus noch keine Messung, zählt der Abschnitt, aus dem zuletzt etwas angekommen ist.

## Konsequenzen

- Abstände zwischen den Zeiten bleiben richtig, wenn die Uhr springt, das Programm neu startet oder ein anderer Laptop übernimmt.
- Nach einem Sprung ändern sich die angezeigten Uhrzeiten auch der früheren Tipps, und zwar alle um denselben Betrag. Was der Server selbst festhält, etwa später der Startschuss am Laptop, muss deshalb auch seinen Abschnitt speichern.
- Hat kein Handy beide Seiten gesehen, bleiben die Abschnitte getrennt, und die Zeiten eines jeden gelten für sich. Das ist der Normalfall bei zwei Lauftagen. Mitten in einem Lauf kann es passieren, wenn alle Handys gerade neu geladen haben oder niemand verbunden war; dann sind Zeiten vor und nach dem Sprung weiter gegeneinander verschoben. Einen Hinweis darauf zeigt die Oberfläche noch nicht.
- Läuft das Programm viele Stunden, können beide Uhren von selbst um 1 Sekunde auseinanderlaufen. Dann beginnt ebenfalls ein neuer Abschnitt, was wegen der Verbindung nicht stört.
- Ein Sprung steht im Protokoll des Servers.
- Messungen aus älteren Versionen haben keinen Abschnitt und werden wie bisher verwendet. Ist die Uhr um mehr als 0,1 Sekunden gesprungen, gelten ihre Zeiten nur noch als ungefähr, weil niemand weiß, auf welcher Seite gemessen wurde.
- Die Ankunftszeiten kommen von der Uhr, die gesprungen ist. Nach einem Neustart kann deshalb bis zur ersten Messung ein falscher Abschnitt den Ton angeben. Dann sind alle Uhrzeiten um denselben Betrag verschoben, ihre Abstände stimmen.
