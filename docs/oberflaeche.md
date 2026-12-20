# Oberfläche

Stand: 2026-12-20. Anforderungen an Aufbau und Verhalten der Verwaltungsoberfläche. Farben, Icon und Animation stehen in
[erscheinungsbild.md](erscheinungsbild.md). Kennzeichnung: **[E]** vom Eigentümer entschieden oder bestätigt,
**[V]** Vorschlag, **[O]** offen.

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
- Die Übersicht zeigt, was noch zu tun ist, und führt mit einem Klick dorthin.
- Wer von dort in eine Liste springt, sieht sie gleich passend gefiltert: „Nummern vergeben“ zeigt die Meldungen ohne
  Startnummer, „Liste ansehen“ die offenen Zahlungen **[E]**. Der gesetzte Filter ist sichtbar und lässt sich abwählen.
- Läuferdatei und Einstellungen liegen außerhalb der Veranstaltung.
- Verbundene Handys, noch nicht übertragene Zeiten und die letzte Sicherung sind immer sichtbar **[V]**.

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

## Verhalten

Vorschläge **[V]**:

- Änderungen werden sofort gespeichert und lassen sich rückgängig machen. Nachgefragt wird nur, wenn etwas endgültig ist.
- Fehlermeldungen sagen, was zu tun ist.
- Für draußen: große Tasten, starker Kontrast, Schnelleingabe am Laptop komplett per Tastatur.

## Einstellungen

- Anzeige-Einstellungen wie Sortierung, Design und Sprache: Der Verein gibt einen Ausgangswert vor, jede Person kann für sich
  abweichen **[E]**. Ändert der Verein den Ausgangswert, bleibt eine eigene Wahl erhalten.
- Was Ergebnisse oder Daten betrifft, z. B. Altersklassen, Startgebühren und Löschfristen, stellt nur der Verein ein **[E]**.

## Übungsmodus und Online-Demo

- Übungsmodus mit erfundenen Läufern, um den Lauftag vorher durchzuspielen. Er ist auf jeder Seite unübersehbar
  gekennzeichnet. Einplanung in Stufe 1 **[V]**.
- Er eignet sich auch für eine Online-Demo (Idee des Eigentümers), später. Dafür nötig **[V]**: eigener Bereich je Besucher, automatisches Löschen,
  Hinweis gegen echte Namen, Grenzen gegen Missbrauch.

## Begriffe

In der Oberfläche steht für dieselbe Sache immer dasselbe Wort **[E]**:

| Begriff | Bedeutung |
|---|---|
| Läufer | Person in der Läuferdatei, unabhängig von einem Lauf |
| Teilnehmer | wer bei dieser Veranstaltung gemeldet ist |
| Meldung | einzelner Eintrag für eine Strecke; wer zwei Strecken läuft, hat zwei Meldungen |
| Nachmeldung | Meldung am Veranstaltungstag |
| Wettbewerb | z. B. der 10-km-Lauf innerhalb der Veranstaltung |

Teilnehmer und Meldungen werden getrennt gezählt.

## Skizzen

[Klickbare Wegwerf-Skizzen](https://claude.ai/artifact/AP9EX1Dw9Yb8AxfZACDZPE) (nur für den Eigentümer sichtbar) zeigen Übersicht, Meldeliste und
Abgleich am Ziel, hell und dunkel, für Notebook und großen Monitor. Sie sind kein Produktcode. Die Rückmeldungen dazu laufen noch.
