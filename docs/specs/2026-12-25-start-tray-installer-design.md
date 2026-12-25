# Start, Symbol im Infobereich und Installer

Stand: 25.12.2026, Entwurf. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen, **[getestet]** = am 25.12.2026 ausprobiert.

## Auf einen Blick

- Ein Klick auf das Symbol startet RunnersDesk und öffnet die Oberfläche im Browser. Läuft es schon, öffnet der Klick nur die Oberfläche **[E]** (A-120).
- Ein Symbol neben der Uhr zeigt, dass RunnersDesk läuft. Darüber lässt es sich öffnen und beenden **[E]** (A-121).
- Symbol und Server laufen auf Windows in einem gemeinsamen Programm **[V]**. Ein Versuch damit hat funktioniert **[getestet]**.
- Ein Installer richtet neue Versionen von selbst ein, ohne dass jemand Daten kopiert **[E]** (A-122). Als Werkzeug wird Velopack ausprobiert **[V]**.
- Die Firewall ist der heikelste Punkt: Fragt Windows jemanden ohne Administratorrechte, sperrt es die Handys aus, egal was die Person antwortet. Das Programm holt die Erlaubnis deshalb selbst ein, bevor Windows fragt **[V]**.
- Gebaut wird in drei Schritten; der erste braucht keinen Installer (Abschnitt „Schritte“).
- Offen sind vier Fragen an den Eigentümer (Abschnitt „Fragen“).

## Ausgangslage

- Das ZIP-Paket enthält `start.cmd`. Es öffnet ein schwarzes Fenster, das offen bleiben muss, und den Browser öffnet man selbst.
- Für eine neue Version muss der Ordner `data` von Hand kopiert werden.
- Ein zweiter Start öffnet zuerst die Datenbank und bricht danach ab, weil der Anschluss belegt ist **[getestet]**. Ist das zweite Programm neuer, hätte es die Datenbank dann schon umgestellt **[Einschätzung]**.
- [ADR 0004](../adrs/0004-lokaler-server-mit-browser.md) entscheidet: lokaler Server, normaler Browser, Symbol im Infobereich. [ADR 0013](../adrs/0013-auslieferung-und-plattformen.md) entscheidet: Installer und ZIP, Windows zuerst, Werkzeug offen.

## Nicht-Ziele

- Kein eigenes Programmfenster für die Oberfläche, es bleibt beim Browser (ADR 0004).
- Kein Windows-Dienst und kein Start mit Windows **[V]**. RunnersDesk läuft nur, wenn jemand es braucht.
- Kein Symbol auf Linux, in Docker und auf dem Server **[V]**.
- Kein Installer für macOS und Linux in diesem Entwurf.

## Ablauf

### Starten

1. Klick auf das Symbol auf dem Desktop oder im Startmenü.
2. Das Symbol neben der Uhr erscheint sofort, mit dem Hinweis „RunnersDesk startet …“.
3. Sobald der Server antwortet, öffnet sich die Oberfläche im Standardbrowser. Im Versuch dauerte das 2 Sekunden, mit neuer Datenbank **[getestet]**.

**Läuft schon:** Der Klick öffnet nur die Oberfläche. Das zweite Programm beendet sich, bevor es die Datenbank anfasst.

**Klappt der Start nicht,** erscheint ein kleines Fenster mit dem Grund und dem Knopf „Protokoll öffnen“. Ohne schwarzes Fenster sähe sonst niemand etwas. Fälle:

| Fall | Meldung |
|---|---|
| Der Anschluss ist von einem anderen Programm belegt | „Ein anderes Programm benutzt den Anschluss 5080.“ |
| Ein RunnersDesk mit anderen Daten läuft, z. B. vom USB-Stick | „Auf diesem Computer läuft schon ein RunnersDesk mit anderen Daten.“, Knopf „Dieses öffnen“ |
| Die Datenbank stammt von einer neueren Version | „Diese Daten gehören zu einer neueren Version von RunnersDesk.“ |

Eine beschädigte Datenbank bleibt wie heute: Das Programm startet und zeigt die Seite zum Wiederherstellen.

### Symbol neben der Uhr

```
┌──────────────────────────────┐
│ RunnersDesk öffnen           │  fett, auch per Doppelklick
│ Gerät verbinden              │  öffnet die Seite mit dem QR-Code
│ Jetzt sichern                │
│ ──────────────────────────── │
│ Beenden                      │
└──────────────────────────────┘
```

- „Gerät verbinden“ und „Jetzt sichern“ öffnen die passende Seite. Dort gelten Anmeldung und Sperre wie sonst **[V]**. Das Menü selbst führt nichts davon aus, damit es keinen Weg an der Sperre vorbei gibt.
- Fährt die Maus über das Symbol, steht dort „RunnersDesk läuft, 3 Geräte verbunden“.
- Windows versteckt neue Symbole oft hinter dem Pfeil neben der Uhr. Deshalb steht „Beenden“ zusätzlich im Menü der Oberfläche, nur direkt am Laptop und nicht gesperrt **[V]**.

### Beenden

- Ist kein Gerät verbunden, beendet sich das Programm sofort.
- Sind Geräte verbunden, fragt es: „3 Geräte sind verbunden. Ihre Zeiten bleiben auf den Geräten und kommen erst an, wenn RunnersDesk wieder läuft.“ Knöpfe: „Weiterlaufen lassen“ (vorausgewählt) und „Beenden“.
- Wird Windows heruntergefahren, beendet sich das Programm ohne Frage und schließt die Datenbank sauber.

## Wie es funktioniert

### Ein Programm für Symbol und Server

Ein neues, kleines Projekt nur für Windows (`RunnersDesk.Desktop`) zeigt das Symbol und startet den Server im selben Prozess **[V]**. Das Symbol kommt aus Windows Forms, das zu .NET gehört. Eine neue Bibliothek ist nicht nötig.

| Weg | Dafür | Dagegen |
|---|---|---|
| **Ein Prozess [V]** | Nichts kann einzeln übrig bleiben, „Beenden“ ist eindeutig, eine Firewall-Regel | Ein Absturz der Anzeige trifft auch den Server |
| Zwei Programme | Der Server liefe bei einem Fehler im Symbol weiter | Ein Server ohne Symbol kann übrig bleiben, und niemand sieht ihn |
| Symbol direkt im Server | Kein neues Projekt | Der Server ließe sich nicht mehr gleich für Linux und Docker bauen |

Ergebnis des Versuchs **[getestet]**:

- Server und Symbol laufen zusammen, der zweite Start erkennt den ersten.
- Das Paket wächst entpackt von 124 auf 163 MB.
- Über den Projektverweis allein fehlen die Webseiten im Paket. Der Bau muss Server und Symbol in denselben Ordner legen oder die Seiten ausdrücklich mitnehmen.
- Nicht ausprobiert: Beenden beim Herunterfahren, Verhalten nach Standby, echtes Menü.

Der Server bekommt dafür einen Einstieg, der sich aufrufen und wieder beenden lässt und meldet, wann er bereit ist. `start.sh`, Docker und die Entwicklung benutzen denselben Einstieg.

### Nur einmal je Datenordner

Der Server hält eine Datei `runnersdesk.lock` im Datenordner offen, bevor er die Datenbank öffnet **[V]**. In ihr steht der Anschluss.

- Kann ein zweiter Start sie nicht öffnen, liest er den Anschluss, öffnet den Browser und beendet sich.
- Nach einem Absturz gibt das Betriebssystem die Datei von selbst frei.
- Das schützt auch bei zwei angemeldeten Windows-Benutzern und beim Start über `start.cmd`. Ein Merkmal von Windows (benannter Mutex) gälte entweder nur für einen Benutzer oder für jeden Datenordner zugleich.
- Auf dem Server entfällt sie, dort sorgt die Plattform dafür (ADR 0014).

### Herunterfahren

Ein Programm mit Symbol bekommt beim Abmelden und Herunterfahren nicht das Signal, auf das der Server heute hört ([Microsoft](https://learn.microsoft.com/en-us/windows/console/setconsolectrlhandler), beschrieben bis Windows 10). Das neue Projekt reagiert deshalb auf die Nachricht an sein Fenster und beendet den Server selbst. Zeiten sind auch bei einem harten Ausschalten sicher, weil sie vor der Bestätigung auf der Festplatte stehen.

### Firewall

Nach der [Beschreibung von Microsoft](https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/rules) legt Windows Sperrregeln an, wenn ein Administrator die Nachfrage ablehnt, und bei Benutzern ohne Administratorrechte in jedem Fall. Danach fragt Windows nicht mehr, und kein Handy kommt durch. Deshalb **[V]**:

1. Beim ersten Start prüft das Programm, ob es eine Freigabe gibt, noch bevor es im Netz erreichbar ist.
2. Fehlt sie, erklärt ein Fenster in zwei Sätzen, wozu sie dient. „Weiter“ löst die übliche Nachfrage von Windows nach dem Administrator aus.
3. Danach legt es eine Regel für genau dieses Programm an, nur für Geräte im eigenen Netz.
4. Lehnt jemand ab oder fehlt das Passwort des Administrators, läuft RunnersDesk nur auf diesem Computer. Die Seite „Zeitnahme“ zeigt das an und bietet die Freigabe noch einmal an.

Ob eine Regel nur für das eigene Netz auch beim Laptop als Hotspot reicht, wird auf dem Surface geprüft **[O]**.

### Installer und Updates

| | Velopack | Inno Setup |
|---|---|---|
| Lizenz | MIT | eigener Text, ob von der OSI anerkannt: **[ungeprüft]** |
| Updates | eingebaut | auf den gelesenen Seiten nicht erwähnt, wäre selbst zu bauen |
| Administrator nötig | nein, Installation je Benutzer | beides möglich |
| Verknüpfungen | Desktop und Startmenü von selbst | einstellbar **[ungeprüft]** |
| Tragbare Version | ja, laut [Doku](https://docs.velopack.io/packaging/overview) auch mit Updates | nein **[ungeprüft]** |

Quellen: [Velopack](https://docs.velopack.io/packaging/operating-systems/windows), [Inno Setup](https://jrsoftware.org/isinfo.php). Empfehlung: Velopack ausprobieren **[V]**. Bestätigt es sich, folgt ein ADR.

**Wo was liegt.** Velopack installiert nach `%LocalAppData%\<Paketname>` und entfernt beim Deinstallieren den ganzen Ordner ([Doku](https://docs.velopack.io/integrating/uninstalling)). Unsere Daten liegen in `%LocalAppData%\RunnersDesk`. Der Paketname wird deshalb ein anderer, z. B. `RunnersDesk.App` **[V]**. Eine Deinstallation lässt die Daten stehen. Ein automatischer Test vergleicht beide Namen, denn eine Verwechslung löscht die Daten eines Vereins.

**Ablauf eines Updates [V]:**

1. Mit Internet sucht das Programm einmal am Tag nach einer neuen Version und lädt sie im Hintergrund.
2. Die Übersicht zeigt „Version 1.3.0 liegt bereit“ mit einem Link zu den Neuerungen.
3. Eingerichtet wird sie beim Beenden. Der nächste Start, vielleicht am Morgen des Laufs, ist dann so schnell wie sonst.
4. Vor einer Umstellung der Datenbank entsteht wie bisher eine Sicherung.
5. Wird nur der Laptop zugeklappt und nie beendet, erinnert die Übersicht nach zwei Wochen. Von selbst startet RunnersDesk nie neu.

Velopack richtet ein geladenes Update sonst beim nächsten Start ein. Das wird abgeschaltet, denn der nächste Start kann am Lauftag sein.

**Zurück zur alten Version** geht nur mit der Sicherung von vor dem Update. Was danach erfasst wurde, fehlt dann ([ADR 0035](../adrs/0035-ein-modell-zwei-migrationssaetze.md)).

**Woher die Updates kommen [O]:** Das Repository ist privat, ein Zugangsschlüssel darf nicht im Programm stecken. Die Dateien müssen also öffentlich liegen, auf runnersdesk.com oder bei GitHub, sobald das Repository öffentlich ist. Der Anbieter sieht dabei die IP-Adresse des Vereins, nicht aber dessen Daten. Die Suche lässt sich in `runnersdesk.toml` abschalten.

**Signatur:** Ohne sie warnt Windows vor dem Installer. Sie ist über SignPath vorgesehen ([ADR 0012](../adrs/0012-lizenzen-und-code-signatur.md)) und verlangt ein öffentliches Repository.

### Tragbare Version

Das ZIP enthält dasselbe Programm. Die Daten bleiben im Ordner `data` daneben. Sie bekommt das Symbol, aber keine Verknüpfungen. Ob sie sich selbst aktualisieren kann, zeigt der Versuch mit Velopack **[O]**.

## Schritte

1. **Start und Symbol:** gemeinsames Programm, Sperrdatei, Browser öffnen, Menü, Beenden, Meldungen, Firewall. Geht schon mit dem ZIP, ohne Installer.
2. **Installer ausprobieren:** Velopack auf dem Surface, erst als Wegwerfversuch mit Installation, Update und Deinstallation. Danach ein ADR.
3. **Updates über das Internet:** sobald feststeht, wo die Dateien liegen.

## Tests

**Automatisch:** zweiter Start mit denselben und mit anderen Daten, belegter Anschluss, Sperrdatei nach einem Absturz, Beenden während eine Zeit ankommt, Paketname ungleich Datenordner, Webseiten im Paket vorhanden, Texte auf Deutsch und Englisch.

**Von Hand** (eigene Liste in `docs/handtests/`, sobald Schritt 1 gebaut ist): Klick auf die Verknüpfung, während RunnersDesk läuft; Herunterfahren mit verbundenen Geräten; Freigabe der Firewall mit und ohne Administratorrechte; Update mit vorhandenen Daten; Deinstallation lässt die Daten stehen.

## Fragen

1. **Update beim Beenden:** Passt das, oder soll das Programm vorher fragen? Empfehlung: ohne Frage, die Übersicht zeigt es vorher an.
2. **Ort der Updates:** auf runnersdesk.com oder bei GitHub, wenn das Repository öffentlich wird? Empfehlung: GitHub. Es kostet nichts und braucht keinen eigenen Dienst. Entscheiden müssen wir das erst vor Schritt 3.
3. **„Beenden“ auch in der Oberfläche:** Empfehlung: ja, weil Windows das Symbol oft versteckt.
4. **Schritt 1 bauen?** Er braucht eine eigene Freigabe, weil er neue Funktionen enthält.
