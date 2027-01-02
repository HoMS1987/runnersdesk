# Sicherung und Wiederherstellung

Stand: 24.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Die Umsetzung steht in [ADR 0041](../adrs/0041-sicherung-als-gepruefte-kopie.md).

## Auf einen Blick

- Der Eigentümer hat den Entwurf am 24.12.2026 freigegeben und die offenen Fragen entschieden (Abschnitt „Entscheidungen“).
- Das Programm sichert auf dem Laptop von selbst: beim Start und danach stündlich, wenn sich etwas geändert hat **[E]**.
- Von heute bleiben alle Sicherungen, von früheren Tagen je die letzte, höchstens 30 Tage und zusammen 500 MB; beides ist einstellbar **[E]**.
- Diese Sicherungen liegen auf demselben Laptop; gegen einen kaputten oder verlorenen Laptop hilft nur die Kopie auf einem USB-Stick, an die das Programm erinnert **[E]**.
- Eine Sicherung lässt sich mit einem Klick erstellen und wiederherstellen **[E]**, vorher sichert das Programm immer den aktuellen Stand.
- Nach dem Wiederherstellen schicken die Handys ihre Zeiten von selbst noch einmal, damit keine fehlt, die nach der Sicherung ankam.
- Auf einem Server mit PostgreSQL sichert der Betreiber; das README beschreibt, wie **[E]**.

## Ziel

Ein Klick erstellt eine Sicherung oder stellt sie wieder her (A-94). Zusätzlich sichert die Software von selbst und erinnert an die Kopie auf einen USB-Stick (A-118). Beides ist im [Gesamtdesign](2026-12-18-gesamtdesign-design.md), Abschnitt 6.9, entschieden **[E]**; Zeitpunkt und Zahl der Kopien waren dort offen.

Heute gibt es nur eine Kopie vor einem Update der Datenbank ([ADR 0035](../adrs/0035-ein-modell-zwei-migrationssaetze.md)). Sie wird nicht geprüft und nie gelöscht, und zurückspielen lässt sie sich nur von Hand.

## Nicht-Ziele

- Keine Sicherung in eine Cloud und keine Zugangsdaten für fremde Speicher.
- Keine Einstellung für den Zeitpunkt **[V]**.
- Kein Wiederherstellen einzelner Veranstaltungen oder Personen, immer der ganze Stand.
- Kein zweites Format für den Umzug auf einen Server. Dafür dient dieselbe Datei **[V]** ([Umzug](2027-01-02-umzug-design.md)).
- Keine Sicherung der Demo-Datenbank ([oberflaeche.md](../oberflaeche.md)).

## Ablauf

Die Seite „Sicherungen“ steht in den Einstellungen im Bereich „Sicherung“. Ist eine Kopie fällig oder eine Sicherung fehlgeschlagen, steht das auch in der Übersicht. Die Kopfzeile zeigt immer, wann zuletzt gesichert wurde.

```
┌───────────────┬────────────────────────────────────────────────────────────┐
│ Sicherung   ^ │ Sicherungen                                                │
│ > Sicherungen │                                                            │
│   Aufbewahrung│ Letzte Sicherung     ✓ heute, 14:00    [ Jetzt sichern ]   │
│               │ Kopie auf USB-Stick  ! 20.11.2026      [ Auf Stick kop. ]  │
│               │                                                            │
│               │ Wiederherstellen                       [ Aus Datei … ]     │
│               │ Heute, 14:00      2,1 MB   Herunterladen  Wiederherstellen │
│               │ Heute, 13:00      2,0 MB   Herunterladen  Wiederherstellen │
│               │ Gestern, 18:00    1,8 MB   Herunterladen  Wiederherstellen │
└───────────────┴────────────────────────────────────────────────────────────┘
```

**Automatisch:** Niemand muss etwas tun. Schlägt eine Sicherung fehl, zum Beispiel weil die Festplatte voll ist, steht das oben in der Übersicht. Die Zeitnahme läuft weiter.

**USB-Stick:** Anstecken, „Auf Stick kopieren“ antippen, fertig. Das Programm erstellt dafür eine frische Sicherung und prüft die Kopie auf dem Stick. Bei mehreren Sticks gibt es eine Auswahl. Ist die Seite nicht am Laptop selbst geöffnet, bleibt „Herunterladen“.

**Erinnerung:** Sie erscheint, wenn sich seit der letzten Kopie etwas geändert hat und diese älter als 30 Tage ist **[E]**. Gibt es noch keine Kopie, erscheint sie, sobald ein Gerät verbunden ist oder es eine Veranstaltung gibt **[E]**. Vorher gibt es nichts, was eine Kopie lohnt. Später kommt der Abschluss einer Veranstaltung als Anlass dazu **[E]**. Sie steht in der Übersicht und unterbricht nichts.

**Wiederherstellen:** Das Programm zeigt, von wann die Sicherung ist, und fragt nach. Danach sichert es den aktuellen Stand und tauscht die Daten aus. Das dauert meist weniger als eine Sekunde, bei sehr großen Datenbanken einige Sekunden. Wer sich vertan hat, stellt die eben angelegte Sicherung wieder her.

**Neuer Laptop:** RunnersDesk starten, Stick anstecken, „Aus Datei …“ wählen.

## Wie es funktioniert

- **Eine Sicherung ist eine Datei:** eine vollständige Kopie der Datenbank im Ordner `backups`. Sie entsteht wie heute vor einem Update mit `VACUUM INTO`, während das Programm läuft. Das nimmt auch auf, was noch nicht in der Hauptdatei steht, und lässt gelöschte Inhalte weg ([SQLite](https://www.sqlite.org/lang_vacuum.html)).
- **Erst prüfen, dann zählen:** Die Datei heißt `.partial`, bis sie vollständig und geprüft ist (`integrity_check` und `foreign_key_check`). Danach wird sie gepackt (gzip) und noch einmal zurückgelesen und verglichen. Eine abgebrochene Kopie gilt nie als Sicherung.
- **Aufräumen:** Von heute bleiben alle, von früheren Tagen je die letzte, höchstens 30 Tage. Sind alle zusammen größer als 500 MB, fallen die ältesten zuerst weg, die neuesten drei bleiben aber immer. Das gilt auch für die Kopien vor Updates. Die neueste Sicherung löscht das Programm nie, egal wie alt sie ist: Sie zeigt den aktuellen Stand, also auch alles, was inzwischen gelöscht wurde.
- **Falsches Datum am Laptop [E], 31.12.2026:** Gibt es aus den letzten 30 Tagen nur Sicherungen von heute, löscht das Programm nichts wegen des Alters. Erst eine Sicherung an einem zweiten Tag bestätigt das Datum. So kann ein Laptop, dessen Uhr nach einer leeren Batterie um Jahre falsch geht, nicht mit einem Start alle älteren Sicherungen löschen. Die Grenze für die Größe gilt weiter.
- **Einstellen:** Dauer und Größe lassen sich in der Oberfläche unter Einstellungen › Sicherung › Aufbewahrung ändern **[E]**. Das Programm schreibt sie als `keep_days` und `max_size_mb` in den Abschnitt `[backup]` von `runnersdesk.toml` und lässt den Rest der Datei, wie er ist. Eine Änderung gilt ab der nächsten Sicherung, damit ein Tippfehler nicht sofort etwas löscht. Ist ein Wert in der Datei unbrauchbar, etwa 0, gilt die Vorgabe; mehr als 3650 Tage oder 1 TB zählen als dieser Höchstwert. Hat der Betreiber die Werte über Umgebungsvariablen gesetzt, sind sie nur zu sehen.
- **Größe, gemessen mit erzeugten Daten am 24.12.2026:** 5 Läufe mit je 400 Läufern und 5 Handys ergeben 21 MB, gepackt 6 MB. 12 Läufe mit je 1000 Läufern und 10 Handys ergeben 155 MB, gepackt 42 MB. Fast alles davon sind Uhrabgleiche.
- **Nur bei Änderungen:** Zwei Kopien desselben Inhalts sind Byte für Byte gleich (ausprobiert am 24.12.2026). Das Programm vergleicht die neue Kopie mit der letzten Sicherung und verwirft sie, wenn sie gleich ist.
- **Wiederherstellen ohne Neustart:** Das Programm prüft die gewählte Datei, bringt sie auf den Stand der aktuellen Version und legt sie fertig bereit. Dann lässt es laufende Anfragen zu Ende gehen, neue warten kurz. In dieser Pause sichert es den aktuellen Stand und tauscht die Datei aus. Der im Entwurf vorgesehene Neustart ist damit nicht nötig.
- **Tausch ohne Lücke:** Reste der alten Datenbank (`-wal`, `-shm`) müssen vorher weg, sonst kann die neue beschädigt werden ([SQLite](https://www.sqlite.org/howtocorrupt.html)). Der Tausch selbst ist ein einziger Schritt: Fällt der Strom aus, ist entweder die alte oder die neue Datenbank vollständig da.
- **Betriebsart:** Eine Sicherung ist nicht im WAL-Modus, die laufende Datenbank schon. Das Programm stellt ihn vor dem Tausch ein.
- **Zeiten noch einmal senden:** Ein Handy sendet eine bestätigte Zeit heute nie wieder. Zeiten, die nach der Sicherung ankamen, wären nach dem Wiederherstellen also verloren, obwohl sie auf dem Handy noch liegen. Der Server bekommt deshalb eine feste Kennung und eine zweite, die er bei jedem Wiederherstellen neu auswürfelt, und nennt beide in seinen Antworten. Sieht das Handy beim selben Server eine neue zweite Kennung, sendet es alles noch einmal. Ein Zähler reicht nicht: Wird dieselbe Sicherung zweimal eingespielt, stünde er beide Male gleich. Doppelte erkennt der Server schon heute. Bei einem fremden Server passiert nichts.
- **Verbundene Geräte:** Die Zugänge stehen in der Datenbank. Geräte, die vor der Sicherung verbunden waren, bleiben es. Später verbundene zeigen „Kein Zugang“, behalten ihre Zeiten und werden neu gescannt.
- **Schlüssel des Vereins:** Sobald Personendaten gespeichert werden, liegen die verschlüsselten Schlüssel in derselben Datenbank und damit in der Sicherung. Zum Öffnen gilt das Passwort oder der Wiederherstellungsschlüssel aus der Zeit der Sicherung ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- **Einstellungen:** `runnersdesk.toml` ist nicht dabei, denn darin kann ein Passwort stehen. Für den Betrieb auf dem Laptop reichen die Vorgaben.

## Datenschutz

- Namen und Kontaktdaten sind auch in der Sicherung verschlüsselt. Jahrgang, Verein und Zeiten sind lesbar. Ein verlorener Stick ist deshalb ein Datenschutzvorfall, der zu bewerten ist (keine Rechtsberatung).
- Wer gelöscht wurde, steht noch bis zu 30 Tage in den automatischen Sicherungen, bei längerer Aufbewahrung entsprechend länger, nach einer langen Pause bis zum zweiten Tag mit einer neuen Sicherung. Kopien auf Sticks kann das Programm nicht löschen. Auf beides weist die Hilfe der Seiten hin.
- Nach dem Wiederherstellen werden bekannte Löschungen noch einmal angewendet ([ADR 0019](../adrs/0019-einfaches-loeschkonzept.md)). Dafür liest das Programm sie aus dem Stand, der ersetzt wird. Auf einem neuen Laptop kennt es sie nicht und prüft stattdessen die Fristen. Das ist seit dem 30.12.2026 gebaut; die Prüfung der Fristen fehlt noch. Ist die bisherige Datenbank beschädigt, gilt, was sich daraus noch lesen lässt.
- [ADR 0019](../adrs/0019-einfaches-loeschkonzept.md) sieht vor, Zeiten auf Handys nach der Übertragung zu löschen. Das passt nur zum erneuten Senden, wenn sie bis zum Abschluss der Veranstaltung bleiben **[V]**. Heute löscht das Handy nichts.

## Was schiefgehen kann

| Fall | Verhalten |
|---|---|
| Festplatte voll | Die Sicherung schlägt fehl, die Übersicht zeigt es, die Zeitnahme läuft weiter |
| Laptop fällt während des Laufs aus | Neuer Laptop, Sicherung vom Stick, Handys neu scannen: Sie senden alle Zeiten, die sie noch haben |
| Laptop fällt aus, es gibt keinen Stick | Die Zeiten sind noch auf den Handys, sie senden sie aber nicht von selbst an einen unbekannten neuen Server. Alles andere ist verloren; davor warnt die Erinnerung |
| Ein anderes Programm hat die Datenbank geöffnet | Das Wiederherstellen wird abgelehnt, nichts ändert sich |
| Datei beschädigt oder keine Sicherung | Das Programm lehnt sie vor dem Tausch ab, der aktuelle Stand bleibt |
| Sicherung stammt von einer neueren Version | Ablehnung mit Hinweis, zuerst RunnersDesk zu aktualisieren |
| Aktuelle Datenbank ist beschädigt | Statt einer Sicherung wird die Datei zur Seite gelegt und nicht gelöscht |
| Festplatte kann die Datenbank nicht mehr lesen | Wie eine beschädigte Datenbank, ergänzt am 29.12.2026. Lässt sich die Datei nicht kopieren, bekommt sie nur einen anderen Namen. Fehler beim Schreiben oder Sperren zählen nicht dazu |
| Lesefehler, der vorübergeht, etwa auf einem Netzlaufwerk | Das Programm ändert von selbst nichts. Die Seite rät, RunnersDesk zuerst neu zu starten |
| Wiederherstellen mitten im Lauf | Erlaubt, mit deutlicher Rückfrage; die Handys nehmen weiter Zeiten und senden danach alles |
| Stick wird zu früh abgezogen | Die Kopie bleibt unfertig und zählt nicht als Kopie |

## Ansätze

**Format**

| Ansatz | Bewertung |
|---|---|
| **A. Geprüfte Kopie der Datenbank** | **gewählt [E]**: gibt es im Kern schon, sichert von selbst auch alle künftigen Tabellen |
| B. Archiv, unabhängig von der Datenbank | nötig für den Umzug auf einen Server, muss aber bei jeder Änderung am Datenmodell mitwachsen. Der [Umzug](2027-01-02-umzug-design.md) kommt ohne aus **[V]** |

**Kopie auf den Stick**

| Ansatz | Bewertung |
|---|---|
| **A. Erinnern, dann ein Klick** | **gewählt [E]**: der Verein weiß, wo seine Daten liegen |
| B. Von selbst, sobald ein bekannter Stick steckt | bequemer, aber Daten landen unbemerkt auf einem Stick, den jeder mitnimmt |

**Wiederherstellen**

| Ansatz | Bewertung |
|---|---|
| A. In die laufende Datenbank schreiben | gleichzeitige Zugriffe können stören, und ältere Sicherungen müssten im Betrieb angepasst werden |
| B. Datei tauschen und neu starten | war der Vorschlag im Entwurf; der Neustart im selben Programm war ungeprüft |
| **C. Anfragen kurz anhalten und Datei tauschen** | **umgesetzt**: gleiche Sicherheit wie B, ohne Neustart |

**PostgreSQL**

| Ansatz | Bewertung |
|---|---|
| **A. Der Betreiber sichert, wir beschreiben es** | **gewählt [E]**: er hat meist schon ein Verfahren; ersetzt den CronJob aus [ADR 0014](../adrs/0014-server-betrieb-docker-helm.md) |
| B. Sicherung im Helm-Chart | nur mit Ziel und Zugangsdaten sinnvoll, die jeder Betreiber anders hat; später möglich |

## Umsetzung

Entwurf und Umsetzung kommen zusammen in einen PR **[E]**. Der Rahmen der Oberfläche, in dem die Seite „Sicherung“ liegt, entsteht vorher getrennt.

1. **Server:** sichern, aufräumen, wiederherstellen, Zeitplan. Die Kopie vor Updates nutzt dasselbe.
2. **Handys senden noch einmal:** beide Kennungen im Server, Reaktion in der Zeitnahme.
3. **Oberfläche:** Seite „Sicherung“, Kopie auf den Stick, Erinnerung.
4. **Anleitung für PostgreSQL** im README.

## Tests

**Automatisch:** Sicherung, während Zeiten ankommen; beschädigte, halbe und zu neue Datei; Aufräumen über mehrere Tage mit gestellter Uhr, die neueste bleibt; Abbruch an jeder Stelle des Tauschs; Wiederherstellen einer Sicherung der vorigen Version. Dazu der ganze Weg im Browser: sichern, Zeit nehmen, wiederherstellen, die Zeit kommt vom Handy zurück, auch wenn dieselbe Sicherung ein zweites Mal eingespielt wird, und ein zweites Gerät bleibt verbunden.

**Von Hand:** Stick am Surface anstecken, kopieren, zu früh abziehen; die Kopie auf einem zweiten Rechner wiederherstellen; Laptop während des Wiederherstellens hart ausschalten.

## Entscheidungen

Vom Eigentümer am 24.12.2026 **[E]**:

1. **Wann und wie viele:** beim Start und stündlich bei Änderungen. Von heute bleiben alle, von früheren Tagen je eine, 30 Tage lang und zusammen höchstens 500 MB. Dauer und Größe sind einstellbar, auch in der Oberfläche.
2. **USB-Stick:** erinnern und mit einem Klick kopieren.
3. **Format:** zuerst die geprüfte Kopie der Datenbank. Das unabhängige Archiv war für den Umzug auf einen Server vorgesehen; seit dem 02.01.2027 ist vorgeschlagen, auch dafür die Kopie zu nehmen **[V]** ([Umzug](2027-01-02-umzug-design.md)).
4. **PostgreSQL:** Der Betreiber sichert selbst, mit einer Anleitung von uns. Das Chart von TrueCharts kann das schon.
5. **Freigabe:** Gebaut wird jetzt, einschließlich der Oberfläche, soweit sie zum Testen nötig ist.

Offen **[O]**: Einen USB-Stick erkennt das Programm bisher nur unter Windows sicher. USB-Festplatten zählen dort als feste Laufwerke und fehlen in der Auswahl, dafür bleibt „Herunterladen“.
