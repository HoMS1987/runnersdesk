# 0046. Installer für Windows mit Inno Setup

Datum: 2026-12-26

## Status

Proposed. Gilt als angenommen, sobald „Für alle Benutzer“ auf dem Surface funktioniert hat ([Handtests](../handtests/installer.md)).

## Kontext

[ADR 0013](0013-auslieferung-und-plattformen.md) sieht einen Installer für Windows vor und lässt das Werkzeug offen. Der Eigentümer hat am 25.12.2026 festgelegt, was er können muss (A-122):

- Er richtet RunnersDesk für alle Benutzer oder nur für einen ein.
- Er erkennt eine vorhandene Installation beider Arten und bringt sie auf den neuen Stand, ohne dass jemand Daten kopiert.
- Bei „für alle“ arbeiten alle Windows-Benutzer mit demselben Verein.

Bedient wird er von Ehrenamtlichen, die das vielleicht einmal im Jahr tun. Verlorene Daten eines Vereins wiegen schwerer als jede andere Schwäche.

### Weitere geprüfte Wege

Die Belege zu den Werkzeugen stehen im [Entwurf](../specs/2026-12-25-start-tray-installer-design.md).

| Weg | Warum nicht |
|---|---|
| Velopack | Für alle Benutzer nur über ein zweites Paket im Format MSI. Ob es die vorhandene Art erkennt, beschreibt die Doku nicht. Es beendet ein laufendes Programm ohne eigene Warnung und entfernt beim Deinstallieren seinen ganzen Ordner. Dafür brächte es Updates aus der Oberfläche mit. |
| NSIS | Erkennen, Aktualisieren und die Wahl der Art wären selbst zu bauen (Einschätzung). |
| Nur das ZIP | Kein Eintrag im Startmenü und keine gemeinsamen Daten, und nach jedem Update fragt die Firewall erneut. |

## Entscheidung

- **Werkzeug:** Inno Setup 6, Skript in `build/installer/RunnersDesk.iss`. Die Ausnahme bei der Lizenz steht in [ADR 0012](0012-lizenzen-und-code-signatur.md).
- **Ein Installer für alles:** Dieselbe Datei richtet ein, aktualisiert, repariert und geht nach einer Warnung auf eine ältere Version zurück. Sie enthält genau das Programm aus dem ZIP.
- **Art:** „Nur für mich“ ist die Vorgabe und braucht keinen Administrator. Ist RunnersDesk schon eingerichtet, fragt der Installer nicht nach der Art, sondern nimmt die vorhandene.
- **Daten:** Bei „nur für mich“ liegen sie in `%LocalAppData%\RunnersDesk`, bei „für alle“ in `%ProgramData%\RunnersDesk`, wo alle Benutzer des Computers ändern dürfen. Das Programm erkennt die Art an der Datei `shared-data` neben sich. Beim Entfernen bleiben die Daten immer liegen. Führt der gemeinsame Ordner als Verknüpfung woandershin, richtet der Installer nichts ein, denn sonst gäbe er einen fremden Ordner für alle frei.
- **Kein Wechsel der Art im Installer:** Der Weg führt über Sichern, Entfernen, neu Einrichten und Wiederherstellen. Der Installer verschiebt keine Daten.
- **Laufendes Programm:** Der Installer fragt, bevor er RunnersDesk beendet. Lässt es sich nicht beenden, etwa weil es bei einem anderen angemeldeten Benutzer läuft, bittet er darum oder bricht ab, bevor er etwas geändert hat.
- **Firewall:** Bei „für alle“ legt der Installer die Freigabe an, auch wenn die Firewall gerade ausgeschaltet ist. Sonst fragt das Programm beim ersten Start ([ADR 0045](0045-start-und-symbol-in-einem-prozess.md)).

## Konsequenzen

- Bei „für alle“ kann jeder Windows-Benutzer des Computers die Dateien des Vereins lesen, ändern und löschen, auch an RunnersDesk vorbei. Das ist so gewollt: Wer einrichtet, entscheidet das für den Verein **[E]**, 26.12.2026. Der Installer sagt es deshalb bei der Auswahl. Wer es nicht möchte, wählt „nur für mich“.
- Hat ein anderer Windows-Benutzer RunnersDesk nur für sich eingerichtet, sieht der Installer das nicht. Beide Installationen haben dann eigene Daten.
- Nach „nur für mich“ bleibt die Freigabe in der Firewall beim Entfernen stehen, denn sie zu löschen braucht einen Administrator. Sie gilt nur für das entfernte Programm.
- Das Update aus der Oberfläche (A-123) ist selbst zu bauen. Es kann denselben Installer laden und starten.
- Inno Setup läuft nur auf Windows. Die CI hat dafür einen eigenen Job auf einem Windows-Rechner, dessen Minuten mehr kosten als die auf Linux. Er läuft deshalb nur vor einem Release oder wenn sich etwas ändert, von dem der Installer abhängt ([ADR 0034](0034-releases-aus-main-per-ci.md)).
- Die CI nimmt die Version von Inno Setup, die auf dem Rechner von GitHub vorinstalliert ist. Das Skript verlangt mindestens 6.7.
- Automatische Tests prüfen, ob Skript, Texte und Programm zusammenpassen. Derselbe Job richtet RunnersDesk ohne Fenster ein, für alle und für einen, aktualisiert es im laufenden Betrieb und entfernt es wieder. Was jemand am Bildschirm sieht und entscheidet, wird [von Hand](../handtests/installer.md) geprüft, ebenso ein zweiter Windows-Benutzer.
- Installer für Linux und macOS brauchen ein anderes Werkzeug.

Siehe auch: [Entwurf](../specs/2026-12-25-start-tray-installer-design.md)
