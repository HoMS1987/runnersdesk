# 0051. CI mit festen Actions und einer Pflichtprüfung vor dem Merge

Datum: 2027-01-01

## Status

Accepted. Ergänzt [ADR 0034](0034-releases-aus-main-per-ci.md).

## Kontext

Das Repository ist seit dem 30.12.2026 öffentlich. Die CI baut alles, was Vereine später herunterladen, und signiert die Android-App. Vier Dinge waren dafür noch offen:

- Die Actions im Workflow standen mit einem Tag wie `@v7`. Wer das Repository einer Action übernimmt, kann so einen Tag auf anderen Code zeigen lassen, und der nächste Lauf führt ihn aus.
- Ein hängender Job lief bis zur Grenze von GitHub, das sind 6 Stunden.
- Nach einem neuen Push lief die Prüfung des alten Standes weiter.
- Ein roter PR ließ sich mergen, denn GitHub verlangte keine Prüfung. Das ist einmal passiert.

## Entscheidung

Festgelegt am 01.01.2027 **[E]**:

- **Feste Commits:** Jede Action steht mit dem vollständigen Commit im Workflow, dahinter die Version als Kommentar. Renovate schlägt neue Versionen vor und ändert beides zusammen. Gemergt wird wie bisher nur nach Freigabe.
- **Zeitgrenze:** Jeder Job hat eine eigene Grenze, mit deutlichem Abstand zur längsten bisher gemessenen Dauer.
- **Überholte Läufe:** Ein neuer Push auf einen PR beendet den Lauf davor. Läufe auf `dev` und `main`, Releases und Läufe von Hand werden nie abgebrochen.
- **Eine Pflichtprüfung:** Der Job `passed` läuft immer, auch nach einem Fehler, und wertet die Ergebnisse aller anderen Jobs aus. `dev` verlangt nur ihn. Kommt ein Job dazu, gehört er in die Liste `needs` von `passed`.
- **PRs nur mit Dokumenten:** Der Workflow startet jetzt bei jedem PR. Ändern sich nur Dateien, die keine Prüfung brauchen, überspringt er Bau und Tests, und `passed` ist nach kurzer Zeit grün.

Warum ein eigener Job: GitHub wertet einen übersprungenen Job als Erfolg. `verified` wird übersprungen, sobald ein Test fehlschlägt, und wäre als Pflichtprüfung deshalb wirkungslos. Ein Workflow, den ein Pfadfilter gar nicht erst startet, lässt eine Pflichtprüfung dagegen für immer warten ([Dokumentation von GitHub](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/collaborating-on-repositories-with-code-quality-features/troubleshooting-required-status-checks)).

## Konsequenzen

- Ein PR mit rotem oder noch laufendem `passed` lässt sich nicht nach `dev` mergen, auch nicht vom Eigentümer.
- Die Regel auf GitHub kann erst eingeschaltet werden, wenn dieser Workflow auf `dev` liegt. PRs, die vorher entstanden sind, müssen danach auf den Stand von `dev` gebracht werden, sonst fehlt ihnen die Prüfung.
- Die Liste der Dateien ohne Prüfung steht zweimal im Workflow: im Pfadfilter für Pushes und im Job `reuse` für PRs. Beide müssen gleich bleiben.
- Ein fester Commit schützt vor verschobenen Tags, nicht vor einer neuen Version, die schon Schadcode enthält. Deshalb bleibt die Freigabe der PRs von Renovate wichtig.
- `main` verlangt die Prüfung nicht. Dorthin kommt nur per Fast-Forward, was schon auf `dev` liegt.
