# Sicherung und Wiederherstellung

Stand: 24.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen.

## Auf einen Blick

- Das Programm sichert auf dem Laptop von selbst: beim Start und danach stündlich, wenn sich etwas geändert hat **[V]**.
- Von heute bleiben alle Sicherungen, von früheren Tagen je die letzte, nach 30 Tagen werden sie gelöscht **[V]**.
- Diese Sicherungen liegen auf demselben Laptop; gegen einen kaputten oder verlorenen Laptop hilft nur die Kopie auf einem USB-Stick, an die das Programm erinnert **[E]**.
- Eine Sicherung lässt sich mit einem Klick erstellen und wiederherstellen **[E]**, vorher sichert das Programm immer den aktuellen Stand **[V]**.
- Nach dem Wiederherstellen schicken die Handys ihre Zeiten von selbst noch einmal, damit keine fehlt, die nach der Sicherung ankam **[V]**.
- Auf einem Server mit PostgreSQL sichert der Betreiber, RunnersDesk beschreibt nur, wie **[V]**.
- Offen sind fünf Entscheidungen (Abschnitt „Offene Entscheidungen“).

## Ziel

Ein Klick erstellt eine Sicherung oder stellt sie wieder her (A-94). Zusätzlich sichert die Software von selbst und erinnert an die Kopie auf einen USB-Stick (A-118). Beides ist im [Gesamtdesign](2026-12-18-gesamtdesign-design.md), Abschnitt 6.9, entschieden **[E]**; Zeitpunkt und Zahl der Kopien waren dort offen.

Heute gibt es nur eine Kopie vor einem Update der Datenbank ([ADR 0035](../adrs/0035-ein-modell-zwei-migrationssaetze.md)). Sie wird nicht geprüft und nie gelöscht, und zurückspielen lässt sie sich nur von Hand.

## Nicht-Ziele

- Keine Sicherung in eine Cloud und keine Zugangsdaten für fremde Speicher.
- Keine Einstellungen für Zeitpunkt oder Anzahl. Eine sinnvolle Vorgabe genügt.
- Kein Wiederherstellen einzelner Veranstaltungen oder Personen, immer der ganze Stand.
- Vorerst kein Format, das von der Datenbank unabhängig ist. Es kommt mit dem Umzug vom Laptop auf den Server, wenn das Datenmodell steht **[V]**.
- Keine Sicherung der Demo-Datenbank ([oberflaeche.md](../oberflaeche.md)).

## Ablauf

Die Karte steht im Bereich „Sicherung“, die erste Zeile auch in der Übersicht:

```
┌──────────────────────────────────────────────────┐
│ Sicherung                                        │
│                                                  │
│  Letzte Sicherung: heute, 14:00 Uhr              │
│  Letzte Kopie auf USB-Stick: vor 34 Tagen        │
│                                                  │
│  ! Bitte einen USB-Stick anstecken und eine      │
│    Kopie anlegen.                                │
│                                                  │
│  [ Auf USB-Stick kopieren ]  [ Herunterladen ]   │
│                                                  │
│  Wiederherstellen                                │
│   heute, 14:00 Uhr       2,1 MB  [Wiederherst.]  │
│   heute, 13:00 Uhr       2,0 MB  [Wiederherst.]  │
│   gestern, 18:00 Uhr     1,8 MB  [Wiederherst.]  │
│   [ Datei auswählen ]                            │
└──────────────────────────────────────────────────┘
```

**Automatisch:** Niemand muss etwas tun. Schlägt eine Sicherung fehl, zum Beispiel weil die Festplatte voll ist, steht das oben in der Übersicht. Die Zeitnahme läuft weiter.

**USB-Stick:** Anstecken, „Auf USB-Stick kopieren“ antippen, fertig. Das Programm erstellt dafür eine frische Sicherung und prüft die Kopie auf dem Stick. Bei mehreren Sticks gibt es eine Auswahl. Ist die Seite nicht am Laptop selbst geöffnet, bleibt „Herunterladen“.

**Erinnerung:** Sie erscheint, wenn sich seit der letzten Kopie etwas geändert hat und diese älter als 30 Tage ist oder eine Veranstaltung abgeschlossen wurde **[V]**. Sie steht in der Übersicht und unterbricht nichts.

**Wiederherstellen:** Das Programm zeigt, von wann die Sicherung ist und was seitdem dazukam, und fragt nach. Danach sichert es den aktuellen Stand, tauscht die Daten aus und ist nach wenigen Sekunden wieder da. Wer sich vertan hat, stellt die eben angelegte Sicherung wieder her.

**Neuer Laptop:** RunnersDesk starten, Stick anstecken, Datei auswählen.

## Wie es funktioniert

- **Eine Sicherung ist eine Datei:** eine vollständige Kopie der Datenbank im Ordner `backups`. Sie entsteht wie heute vor einem Update mit `VACUUM INTO`, während das Programm läuft. Das nimmt auch auf, was noch nicht in der Hauptdatei steht, und lässt gelöschte Inhalte weg ([SQLite](https://www.sqlite.org/lang_vacuum.html)).
- **Erst prüfen, dann zählen:** Die Datei heißt `.partial`, bis sie vollständig und geprüft ist (`integrity_check` und `foreign_key_check`). Eine abgebrochene Kopie gilt nie als Sicherung.
- **Aufräumen:** Von heute bleiben alle, von früheren Tagen je die letzte, höchstens 30 Tage. Das gilt auch für die Kopien vor Updates. Die neueste geprüfte Sicherung löscht das Programm nie, solange es keine neuere gibt.
- **Nur bei Änderungen:** Ohne neue Daten entsteht keine neue Datei.
- **Wiederherstellen beim Start:** Das Programm prüft die gewählte Datei und legt sie bereit. Dann beendet es die Verbindungen, tauscht die Datei aus und startet innerhalb desselben Programms neu **[V]**. So greift niemand auf die Datenbank zu, während sie ausgetauscht wird, und ältere Sicherungen werden wie bei einem Update angepasst. Ob der Neustart ohne neuen Prozess zuverlässig geht, ist beim Bauen zu prüfen **[O]**.
- **Tausch ohne Lücke:** Reste der alten Datenbank (`-wal`, `-shm`) müssen vorher weg, sonst kann die neue beschädigt werden ([SQLite](https://www.sqlite.org/howtocorrupt.html)). Fällt der Strom während des Tauschs aus, macht der nächste Start dort weiter.
- **Betriebsart:** Eine Sicherung ist nicht im WAL-Modus, die laufende Datenbank schon. Das Programm stellt ihn nach dem Tausch wieder ein.
- **Zeiten noch einmal senden:** Ein Handy sendet eine bestätigte Zeit heute nie wieder. Zeiten, die nach der Sicherung ankamen, wären nach dem Wiederherstellen also verloren, obwohl sie auf dem Handy noch liegen. Der Server bekommt deshalb eine feste Kennung und eine zweite, die er bei jedem Wiederherstellen neu auswürfelt, und nennt beide in seinen Antworten. Sieht das Handy beim selben Server eine neue zweite Kennung, sendet es alles noch einmal. Ein Zähler reicht nicht: Wird dieselbe Sicherung zweimal eingespielt, stünde er beide Male gleich. Doppelte erkennt der Server schon heute. Bei einem fremden Server passiert nichts.
- **Verbundene Geräte:** Die Zugänge stehen in der Datenbank. Geräte, die vor der Sicherung verbunden waren, bleiben es. Später verbundene zeigen „Kein Zugang“, behalten ihre Zeiten und werden neu gescannt.
- **Schlüssel des Vereins:** Sobald Personendaten gespeichert werden, liegen die verschlüsselten Schlüssel in derselben Datenbank und damit in der Sicherung. Zum Öffnen gilt das Passwort oder der Wiederherstellungsschlüssel aus der Zeit der Sicherung ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- **Einstellungen:** `runnersdesk.toml` ist nicht dabei, denn darin kann ein Passwort stehen. Für den Betrieb auf dem Laptop reichen die Vorgaben.

## Datenschutz

- Namen und Kontaktdaten sind auch in der Sicherung verschlüsselt. Jahrgang, Verein und Zeiten sind lesbar. Ein verlorener Stick ist deshalb ein Datenschutzvorfall, der zu bewerten ist (keine Rechtsberatung).
- Wer gelöscht wurde, steht noch bis zu 30 Tage in den automatischen Sicherungen. Kopien auf Sticks kann das Programm nicht löschen; die Seite weist beim Kopieren darauf hin.
- Nach dem Wiederherstellen werden bekannte Löschungen noch einmal angewendet ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)). Dafür liest das Programm sie aus dem Stand, der ersetzt wird. Auf einem neuen Laptop kennt es sie nicht und prüft stattdessen die Fristen. Gebaut wird das mit den Personendaten.
- [ADR 0019](../adrs/0019-einfaches-loeschkonzept.md) sieht vor, Zeiten auf Handys nach der Übertragung zu löschen. Das passt nur zum erneuten Senden, wenn sie bis zum Abschluss der Veranstaltung bleiben **[V]**. Heute löscht das Handy nichts.

## Was schiefgehen kann

| Fall | Verhalten |
|---|---|
| Festplatte voll | Die Sicherung schlägt fehl, die Übersicht zeigt es, die Zeitnahme läuft weiter |
| Laptop fällt während des Laufs aus | Neuer Laptop, Sicherung vom Stick, Handys neu scannen: Sie senden alle Zeiten, die sie noch haben |
| Laptop fällt aus, es gibt keinen Stick | Zeiten sind auf den Handys, alles andere ist verloren; davor warnt die Erinnerung |
| Datei beschädigt oder keine Sicherung | Das Programm lehnt sie vor dem Tausch ab, der aktuelle Stand bleibt |
| Sicherung stammt von einer neueren Version | Ablehnung mit Hinweis, zuerst RunnersDesk zu aktualisieren |
| Aktuelle Datenbank ist beschädigt | Statt einer Sicherung wird die Datei zur Seite gelegt und nicht gelöscht |
| Wiederherstellen mitten im Lauf | Erlaubt, mit deutlicher Rückfrage; die Handys nehmen weiter Zeiten und senden danach alles |
| Stick wird zu früh abgezogen | Die Kopie bleibt unfertig und zählt nicht als Kopie |

## Ansätze

**Format**

| Ansatz | Bewertung |
|---|---|
| **A. Geprüfte Kopie der Datenbank** | **Vorschlag [V]**: gibt es im Kern schon, sichert von selbst auch alle künftigen Tabellen |
| B. Archiv, unabhängig von der Datenbank | nötig für den Umzug auf einen Server, muss aber bei jeder Änderung am Datenmodell mitwachsen; kommt später dazu |

**Kopie auf den Stick**

| Ansatz | Bewertung |
|---|---|
| **A. Erinnern, dann ein Klick** | **Vorschlag [V]**: der Verein weiß, wo seine Daten liegen |
| B. Von selbst, sobald ein bekannter Stick steckt | bequemer, aber Daten landen unbemerkt auf einem Stick, den jeder mitnimmt |

**Wiederherstellen**

| Ansatz | Bewertung |
|---|---|
| A. In die laufende Datenbank schreiben | ohne Neustart, aber gleichzeitige Zugriffe können stören und ältere Sicherungen müssten im Betrieb angepasst werden |
| **B. Datei tauschen und neu starten** | **Vorschlag [V]**: wenige Sekunden Pause, dafür derselbe Weg wie bei jedem Start |

**PostgreSQL**

| Ansatz | Bewertung |
|---|---|
| **A. Der Betreiber sichert, wir beschreiben es** | **Vorschlag [V]**: er hat meist schon ein Verfahren; ersetzt den CronJob aus [ADR 0014](../adrs/0014-server-betrieb-docker-helm.md) |
| B. Sicherung im Helm-Chart | nur mit Ziel und Zugangsdaten sinnvoll, die jeder Betreiber anders hat; später möglich |

## Umsetzung

1. **Sichern:** Dienst mit Prüfung, Zeitplan und Aufräumen, die Kopie vor Updates nutzt ihn mit. Neue ADR, Anpassung von Gesamtdesign 6.9, ADR 0014 und ADR 0040 (dort steht, nach dem Zurückspielen müssten alle Handys neu scannen).
2. **Handys senden noch einmal:** beide Kennungen im Server, Reaktion in der Zeitnahme. Vor dem Wiederherstellen, damit es nie eine Version gibt, in der dabei Zeiten verloren gehen.
3. **Wiederherstellen:** Prüfen, aktuellen Stand sichern, tauschen, neu starten.
4. **Oberfläche:** Karte „Sicherung“, Kopie auf den Stick, Erinnerung.
5. **Anleitung für PostgreSQL.**

## Tests

**Automatisch:** Sicherung, während Zeiten ankommen; beschädigte, halbe und zu neue Datei; Aufräumen über mehrere Tage mit gestellter Uhr, die neueste bleibt; Abbruch an jeder Stelle des Tauschs; Wiederherstellen einer Sicherung der vorigen Version. Dazu der ganze Weg im Browser: sichern, Zeit nehmen, wiederherstellen, die Zeit kommt vom Handy zurück, auch wenn dieselbe Sicherung ein zweites Mal eingespielt wird, und ein zweites Gerät bleibt verbunden.

**Von Hand:** Stick am Surface anstecken, kopieren, zu früh abziehen; die Kopie auf einem zweiten Rechner wiederherstellen; Laptop während des Wiederherstellens hart ausschalten.

## Offene Entscheidungen

1. **Wann und wie viele [O]:** Beim Start und stündlich bei Änderungen, von heute alle, sonst eine je Tag, 30 Tage lang?
2. **USB-Stick [O]:** Erinnern und ein Klick, oder von selbst kopieren, sobald der Stick steckt?
3. **Format [O]:** Zuerst die Kopie der Datenbank, das unabhängige Archiv erst mit dem Umzug auf einen Server?
4. **PostgreSQL [O]:** Sichert der Betreiber selbst, mit einer Anleitung von uns?
5. **Freigabe [O]:** Darf das jetzt gebaut werden, auch die Karte in der Oberfläche, bevor der Verein die Anforderungen geprüft hat?
