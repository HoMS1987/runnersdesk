# 0045. Start, Symbol und Server in einem Prozess

Datum: 2026-12-25

## Status

Accepted

## Kontext

[ADR 0004](0004-lokaler-server-mit-browser.md) sieht einen lokalen Server mit einem Symbol im Infobereich vor. Bisher öffnete das Paket für Windows ein schwarzes Fenster, das offen bleiben musste. Der Eigentümer hat am 25.12.2026 entschieden, dass ein Klick RunnersDesk startet und den Browser öffnet, dass ein weiterer Klick nur die Oberfläche öffnet und dass das Symbol neben der Uhr RunnersDesk öffnet und beendet (A-120, A-121). Den ersten Schritt ohne Installer hat er am selben Tag freigegeben.

Der heikelste Punkt ist die Firewall. Fragt Windows selbst, legt es bei Personen ohne Administratorrechte in jedem Fall Sperrregeln an ([Microsoft](https://learn.microsoft.com/windows/security/operating-system-security/network-security/windows-firewall/rules)). Danach erreicht kein Handy den Laptop, und Windows fragt nicht noch einmal.

### Weitere geprüfte Wege

| Weg | Warum nicht |
|---|---|
| Zwei Programme, eines für das Symbol und eines für den Server | Ein Server ohne Symbol kann übrig bleiben, und niemand sieht ihn. |
| Das Symbol direkt im Projekt des Servers | Der Server ließe sich nicht mehr gleich für Linux und Docker bauen. |
| Ein benannter Mutex statt einer Datei | Er gilt nur für einen Windows-Benutzer oder für jeden Datenordner zugleich. |

## Entscheidung

- **Eigenes Projekt:** `RunnersDesk.Desktop` ist nur für Windows. Es zeigt das Symbol mit Windows Forms, das zu .NET gehört, und startet den Server im selben Prozess. Linux, Docker und die Entwicklung starten den Server wie bisher.
- **Einmal je Datenordner:** Der Server hält `runnersdesk.lock` im Datenordner offen, bevor er die Datenbank anfasst. Der Port steht in `runnersdesk.port` daneben. Ein zweiter Start liest ihn, öffnet den Browser und endet. Sobald RunnersDesk endet, verschwindet die Datei mit dem Port; ein neuer Start wartet dann auf den Datenordner und übernimmt. Im Modus `server` gibt es keine Sperre, dort sorgt die Plattform dafür.
- **Firewall:** Ohne Freigabe ist RunnersDesk nur auf diesem Computer erreichbar. Vorher prüft das Programm die Regeln und erklärt die Frage. Es prüft für jede Art von Netz, deren Firewall eingeschaltet ist, weil der Laptop am Ziel in einem anderen Netz sein kann als beim Start. Nach Zustimmung eines Administrators legt es eine Regel für genau dieses Programm an, nur für TCP und Geräte im eigenen Netz. Fehlt die Freigabe, fragt es bei jedem Start, und die Seite „Zeitnahme“ bietet sie statt des QR-Codes an. Der Server wechselt dann im laufenden Betrieb auf alle Netze und antwortet dabei etwa fünf Sekunden nicht; die Seite wartet so lange.
- **Beenden:** im Menü des Symbols und im Menü der Oberfläche, dort nur am Laptop selbst und angemeldet. Eine Rückfrage kommt nur, wenn sich in der letzten Minute ein Gerät gemeldet hat.
- **Herunterfahren:** Das Programm endet erst, wenn Windows die Sitzung wirklich beendet, nicht schon bei der Anfrage. Ein anderes Programm kann das Herunterfahren noch abbrechen.
- **Texte:** Die wenigen Fenster außerhalb des Browsers haben eigene Übersetzungen (`Texts.resx`, `Texts.de.resx`). Ein Test vergleicht beide.

## Konsequenzen

- Das Paket für Windows wird entpackt etwa 30 MB größer, denn Windows Forms kommt mit.
- Ein Absturz des Symbols beendet auch den Server. Bestätigte Zeiten stehen dann schon in der Datenbank, die anderen bleiben auf den Handys.
- Die Freigabe gilt für einen Ordner. Die tragbare Version fragt nach einem Umstieg deshalb noch einmal.
- Eine Freigabe nur für eine Art von Netz, etwa nur für private, reicht nicht. RunnersDesk fragt dann weiter und bleibt ohne Zustimmung auf diesen Computer beschränkt, auch wenn das aktuelle Netz Geräte durchließe.
- Verwaltet eine Organisation die Firewall zentral, kann die eigene Regel wirkungslos bleiben. Das Programm erkennt das nicht.
- Automatische Tests laufen auf Linux. Sie prüfen den Server, die Entscheidung über die Firewall und die Texte. Fenster, Symbol und die Frage nach dem Administrator werden [von Hand](../handtests/start.md) geprüft.

Siehe auch: [Entwurf](../specs/2026-12-25-start-tray-installer-design.md)
