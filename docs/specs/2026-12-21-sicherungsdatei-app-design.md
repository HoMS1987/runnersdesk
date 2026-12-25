# Sicherungsdatei für Zeiten in der Android-App

Datum: 2026-12-21. Kurze Spec, vom Eigentümer am 2026-12-21 freigegeben **[E]**, einschließlich Variante B.

## Ziel

In der Android-App liegen die Zeiten bisher nur im Speicher des WebViews (IndexedDB). Das WebView kann keinen
dauerhaften Speicher zusagen (Handtest 2026-12-21, [Tech-Analyse 3.5](../tech-analyse.md)). Jede Zeit soll deshalb
zusätzlich in einer eigenen Datei der App stehen. Ist der Speicher des WebViews leer oder verloren, holt die App die
Zeiten aus der Datei zurück und sendet sie erneut. Keine erfasste Zeit darf verloren gehen.

## Nicht-Ziele

- Kein Schutz gegen „Speicher löschen“ oder Deinstallieren: Beides entfernt auch die Datei, weil sie im Speicher der App
  liegt. Eine Datei außerhalb der App (z. B. im Ordner „Dokumente“) braucht Berechtigungen und ist nach einer
  Neuinstallation nicht mehr lesbar. Das bleibt offen **[O]**.
- Kein Ersatz für IndexedDB. Im Browser ändert sich nichts.
- Keine Wiederherstellung einzelner fehlender Zeiten, wenn IndexedDB noch Daten hat.

## Ansätze

| Ansatz | Bewertung |
|---|---|
| A. SQLite statt IndexedDB in der App | eine Datenquelle, aber zweite Umsetzung des Speichers und ein Community-Plugin |
| **B. IndexedDB bleibt, dazu eine Datei, an die jede Zeit angehängt wird** | gewählt: kleinste Änderung, passt zu Zeiten, die nie geändert werden |
| C. IndexedDB plus SQLite als Sicherung | Nachteile von A und B zusammen |

## Entscheidungen

- **Eigenes kleines Plugin statt `@capacitor/filesystem`.** Das offizielle Plugin schreibt über eine Bibliothek von
  Ionic. Ob es die Daten sofort auf den Speicher schreibt (fsync), ist nicht dokumentiert. Ein eigenes Plugin in der App
  (Java, etwa 60 Zeilen) hängt eine Zeile an, ruft `FileDescriptor.sync()` auf und kommt ohne neue Abhängigkeit aus.
- **Datei:** `runnersdesk-events.jsonl` im privaten Ordner der App (`getFilesDir()`). Eine Zeile je Zeit, als JSON mit
  allen Feldern außer dem Upload-Status: id, Gerätekennung, seq, Art, Zeitbasis, Zeitstempel, Payload.
- **Speichern:** Erst IndexedDB (vergibt id und seq), dann die Datei. „Gespeichert“ gilt erst, wenn beides fertig ist.
  Schlägt die Datei fehl, steht die Zeit trotzdem in IndexedDB. Die App zeigt dann deutlich „Sicherungsdatei nicht
  geschrieben“, damit der Helfer Bescheid geben kann.
- **Wiederherstellen:** Beim Öffnen liest die App zuerst die Datei. Wird die Datenbank dabei neu angelegt, übernimmt sie
  die Gerätekennung aus der Datei, setzt die nächste seq hinter die größte und legt alle Zeiten mit Status `saved` an.
  Das geschieht in derselben Transaktion, in der die Datenbank entsteht. Das Handy bleibt so dasselbe Gerät.
- **Erneut senden:** Wiederhergestellte Zeiten gehen wie neue an den Server. Er erkennt bereits gespeicherte an id und
  Inhalt und bestätigt sie, ohne sie doppelt anzulegen (`EventStore.cs` am Server).
- **Keine Kopie durch Android**, ergänzt am 25.12.2026: Android sichert die Daten der App nicht in die Cloud und überträgt sie nicht auf ein neues Handy. Ein alter Stand oder zwei Handys mit derselben Kennung würden Nummern doppelt vergeben.
- **Beschädigte Zeilen:** Eine unvollständige letzte Zeile (Absturz beim Schreiben) oder kaputtes JSON wird übersprungen.
- **Nur in der App:** Im Browser gibt es keine Sicherungsdatei, die Erkennung nutzt `isNativeApp()`.
- **Später SQLite möglich:** Die Oberfläche kennt nur zwei Schnittstellen: `EventStore` (der Speicher, heute IndexedDB)
  und `EventBackup` (die Sicherung mit `append` und `readAll`, heute die Datei). Beide lassen sich unabhängig austauschen.
  Ein späterer Umstieg auf SQLite wäre eine weitere Umsetzung von `EventStore` für die App. Die vorhandenen Zeiten holt
  sie beim ersten Start über `readAll` aus der Sicherungsdatei, genau wie bei der Wiederherstellung. Die Datei bleibt
  bewusst einfach: eine JSON-Zeile je Zeit, mit allen Feldern, die der Server kennt.

## Tests

- Vitest mit einer Sicherung im Speicher statt der Datei: Speichern schreibt in beide, Wiederherstellen übernimmt
  Gerätekennung, seq und Zeiten, kaputte Zeilen werden übersprungen, ein Fehler der Datei zeigt den Hinweis.
- Das Java-Plugin wird von Hand auf dem Handy geprüft. Die CI baut dafür zusätzlich ein Debug-APK, signiert mit
  demselben Schlüssel. Es installiert sich über die normale App, und nur mit ihm lässt sich das WebView am Rechner unter
  `chrome://inspect` öffnen. Dort wird nur die IndexedDB gelöscht, die App neu gestartet und
  geprüft, dass alle Zeiten wieder da sind und am Laptop genau einmal ankommen. Die Oberfläche bekommt dafür keinen
  versteckten Knopf.

## Ergebnis des Handtests

Bestanden am 23.12.2026 auf einem Honor Magic5 Pro (Android 16). Vor dem Löschen der Datenbank waren 2 Zeiten übertragen und 3 nur auf dem Handy gespeichert. Nach dem Neustart standen alle 5 wieder in der Liste. Die 3 offenen Zeiten kamen mit ihrer ursprünglichen Uhrzeit an, am Server liegt jede Zeit genau einmal. Gerätekennung und Nummerierung liefen ohne Lücke weiter.

Hinweise für eine Wiederholung: Die offene App blockiert das Löschen. Deshalb zuerst in der Konsole `location = '/icon-192.png'` ausführen, dann `indexedDB.deleteDatabase('runnersdesk-timing')`. In Edge ging das Fenster nur über „inspect fallback“ auf.

## Für den Umsetzenden offen

- Wortlaut und Ort des Hinweises in der Oberfläche.
