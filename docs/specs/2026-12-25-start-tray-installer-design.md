# Start, Symbol im Infobereich und Installer

Stand: 25.12.2026, Entwurf. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen, **[getestet]** = am 25.12.2026 ausprobiert.

## Auf einen Blick

- Ein Klick auf das Symbol startet RunnersDesk und öffnet die Oberfläche im Browser. Läuft es schon, öffnet der Klick nur die Oberfläche **[E]** (A-120).
- Ein Symbol neben der Uhr zeigt, dass RunnersDesk läuft. Darüber lässt es sich öffnen und beenden **[E]** (A-121).
- Symbol und Server laufen auf Windows in einem gemeinsamen Programm ([ADR 0045](../adrs/0045-start-und-symbol-in-einem-prozess.md)). Das ist gebaut, ohne Installer.
- Der Installer liegt bei jeder Version auf GitHub. Er richtet RunnersDesk für alle Benutzer oder nur für einen ein, erkennt eine vorhandene Installation und bringt sie auf den neuen Stand, ohne dass jemand Daten kopiert **[E]** (A-122). Vorgeschlagen ist Inno Setup ([ADR 0046](../adrs/0046-installer-mit-inno-setup.md)), der Versuch dazu läuft noch (Abschnitt „Installer“).
- Mit Internet zeigt die Oberfläche eine neue Version an und bietet das Update an. Auf einem Server zeigt sie nur den Hinweis **[E]** (A-123).
- Die Firewall ist der heikelste Punkt: Fragt Windows jemanden ohne Administratorrechte, sperrt es die Handys aus, egal was die Person antwortet. Das Programm holt die Erlaubnis deshalb selbst ein, bevor Windows fragt **[V]**.
- Gebaut wird in drei Schritten; der erste braucht keinen Installer (Abschnitt „Schritte“).
- Schritt 1 ist freigegeben und gebaut. Was nur mit echten Geräten geht, steht in den [Handtests](../handtests/start.md). Schritt 2, der Installer, ist seit dem 25.12.2026 freigegeben. Der Teil für einen Benutzer ist ausprobiert, der Teil für alle kommt auf dem Surface dran.

## Ausgangslage

So war es vor Schritt 1:

- Das ZIP-Paket enthält `start.cmd`. Es öffnet ein schwarzes Fenster, das offen bleiben muss, und den Browser öffnet man selbst.
- Für eine neue Version muss der Ordner `data` von Hand kopiert werden.
- Ein zweiter Start öffnet zuerst die Datenbank und bricht danach ab, weil der Port belegt ist **[getestet]**. Ist das zweite Programm neuer, hätte es die Datenbank dann schon umgestellt **[Einschätzung]**.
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
| Der Port ist von einem anderen Programm belegt | „Port 5080 ist belegt. Ein anderes Programm benutzt ihn schon.“ |
| Ein RunnersDesk mit anderen Daten läuft, z. B. vom USB-Stick | „RunnersDesk läuft schon mit anderen Daten“, Knopf „Das laufende öffnen“ |
| Die Datenbank stammt von einer neueren Version | „Diese Daten gehören zu einer neueren Version von RunnersDesk.“ |

Eine beschädigte Datenbank bleibt wie heute: Das Programm startet und zeigt die Seite zum Wiederherstellen.

### Symbol neben der Uhr

```
┌──────────────────────────────┐
│ RunnersDesk öffnen           │  fett
│ Gerät verbinden              │  öffnet die Seite mit dem QR-Code
│ Jetzt sichern                │
│ ──────────────────────────── │
│ Beenden                      │
└──────────────────────────────┘
```

- „Gerät verbinden“ und „Jetzt sichern“ öffnen die passende Seite. Dort gelten Anmeldung und Sperre wie sonst **[V]**. Das Menü selbst führt nichts davon aus, damit es keinen Weg an der Sperre vorbei gibt.
- Das Menü erscheint bei Links- und Rechtsklick und beim Antippen **[E]**, 29.12.2026. Wer RunnersDesk einmal im Jahr benutzt, versucht es zuerst mit links. Einen eigenen Doppelklick gibt es dafür nicht mehr.
- Fährt die Maus über das Symbol, steht dort „RunnersDesk läuft, 3 Geräte verbunden“.
- Windows versteckt neue Symbole oft hinter dem Pfeil neben der Uhr. Deshalb steht „Beenden“ zusätzlich im Menü der Oberfläche, nur direkt am Laptop und nicht gesperrt **[E]**.

### Beenden

- Ist kein Gerät verbunden, beendet sich das Programm sofort.
- Haben sich in der letzten Minute Geräte gemeldet, fragt es: „3 Geräte sind verbunden. Zeiten bleiben auf den Geräten und kommen erst an, wenn RunnersDesk wieder läuft.“ Knöpfe: „Weiterlaufen lassen“ (vorausgewählt) und „Beenden“.
- Wird Windows heruntergefahren, beendet sich das Programm ohne Frage und schließt die Datenbank sauber. Das geschieht erst, wenn Windows wirklich endet: Bricht ein anderes Programm das Herunterfahren ab, läuft RunnersDesk weiter.

## Wie es funktioniert

### Ein Programm für Symbol und Server

Ein neues, kleines Projekt nur für Windows (`RunnersDesk.Desktop`) zeigt das Symbol und startet den Server im selben Prozess ([ADR 0045](../adrs/0045-start-und-symbol-in-einem-prozess.md)). Das Symbol kommt aus Windows Forms, das zu .NET gehört. Eine neue Bibliothek ist nicht nötig.

| Weg | Dafür | Dagegen |
|---|---|---|
| **Ein Prozess [V]** | Nichts kann einzeln übrig bleiben, „Beenden“ ist eindeutig, eine Firewall-Regel | Ein Absturz der Anzeige trifft auch den Server |
| Zwei Programme | Der Server liefe bei einem Fehler im Symbol weiter | Ein Server ohne Symbol kann übrig bleiben, und niemand sieht ihn |
| Symbol direkt im Server | Kein neues Projekt | Der Server ließe sich nicht mehr gleich für Linux und Docker bauen |

Ergebnis des Versuchs **[getestet]**:

- Server und Symbol laufen zusammen, der zweite Start erkennt den ersten.
- Das Paket wächst entpackt von etwa 124 auf 155 MB.
- Über den Projektverweis allein fehlen die Webseiten im Paket. Der Bau muss Server und Symbol in denselben Ordner legen oder die Seiten ausdrücklich mitnehmen.
- Mit dem fertigen Programm ausprobiert: Menü, Beenden, die Fenster bei einem Fehler, Beenden bei der Nachricht von Windows zum Herunterfahren **[getestet]**. Echtes Herunterfahren und Standby stehen in den Handtests.

Der Server bekommt dafür einen Einstieg, der sich aufrufen und wieder beenden lässt und meldet, wann er bereit ist. `start.sh`, Docker und die Entwicklung benutzen denselben Einstieg.

### Nur einmal je Datenordner

Der Server hält eine Datei `runnersdesk.lock` im Datenordner offen, bevor er die Datenbank öffnet. Der Port steht in `runnersdesk.port` daneben, weil die gesperrte Datei auf Linux niemand sonst lesen könnte.

- Kann ein zweiter Start die Sperrdatei nicht öffnen, liest er den Port, öffnet den Browser und beendet sich.
- Nach einem Absturz gibt das Betriebssystem die Datei von selbst frei.
- Das schützt auch bei zwei angemeldeten Windows-Benutzern und beim Start über `start.cmd`. Ein Merkmal von Windows (benannter Mutex) gälte entweder nur für einen Benutzer oder für jeden Datenordner zugleich.
- Auf dem Server entfällt sie, dort sorgt die Plattform dafür (ADR 0014).

### Herunterfahren

Ein Programm mit Symbol bekommt beim Abmelden und Herunterfahren nicht das Signal, auf das der Server heute hört ([Microsoft](https://learn.microsoft.com/en-us/windows/console/setconsolectrlhandler), beschrieben bis Windows 10). Das neue Projekt reagiert deshalb auf die Nachricht an sein Fenster und beendet den Server selbst. Zeiten sind auch bei einem harten Ausschalten sicher, weil sie vor der Bestätigung auf der Festplatte stehen.

### Firewall

Nach der [Beschreibung von Microsoft](https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/rules) legt Windows Sperrregeln an, wenn ein Administrator die Nachfrage ablehnt, und bei Benutzern ohne Administratorrechte in jedem Fall. Danach fragt Windows nicht mehr, und kein Handy kommt durch. Deshalb:

1. Bei jedem Start prüft das Programm, ob es eine Freigabe gibt, noch bevor es im Netz erreichbar ist.
2. Fehlt sie, erklärt ein Fenster in zwei Sätzen, wozu sie dient. „Weiter“ löst die übliche Nachfrage von Windows nach dem Administrator aus.
3. Danach legt es eine Regel für genau dieses Programm an, nur für Geräte im eigenen Netz.
4. Lehnt jemand ab oder fehlt das Passwort des Administrators, läuft RunnersDesk nur auf diesem Computer. Die Seite „Zeitnahme“ zeigt das an und bietet die Freigabe noch einmal an.

Ob eine Regel nur für das eigene Netz auch beim Laptop als Hotspot reicht, wird auf dem Surface geprüft (St-06) **[O]**.

### Installer

Der Installer liegt bei jeder Version auf der Release-Seite bei GitHub **[E]**. Dieselbe Datei dient für die erste Installation und für ein Update **[E]**:

| Auf dem Computer ist | Der Installer |
|---|---|
| nichts | fragt, ob er RunnersDesk für alle Benutzer oder nur für den angemeldeten einrichtet, und legt die Verknüpfungen an |
| eine ältere Version, für alle oder nur für diesen Benutzer | erkennt sie und bietet an, genau diese zu aktualisieren |
| dieselbe Version | bietet eine Reparatur an |
| eine neuere Version | bietet das Herabstufen an. RunnersDesk startet danach nicht, wenn die neuere Version die Datenbank schon umgestellt hat ([ADR 0035](../adrs/0035-ein-modell-zwei-migrationssaetze.md)) |

**Für alle oder nur für einen:**

- „Für alle“ braucht einen Administrator. Dabei legt der Installer gleich die Freigabe in der Firewall an, und das Programm muss später nicht danach fragen **[V]**.
- „Nur für mich“ geht ohne Administrator. Die Freigabe holt dann das Programm beim ersten Start ein.
- Ein Wechsel von „nur für mich“ zu „für alle“ oder zurück geht über Sichern, Deinstallieren, neu Installieren und Wiederherstellen, denn die Daten liegen je nach Art woanders. Der Installer legt nie eine zweite Installation neben die erste und nennt diesen Weg **[V]**.
- Hat ein **anderer** Benutzer RunnersDesk nur für sich eingerichtet, kann der Installer das ohne Administrator nicht sehen **[Einschätzung]**.

**Läuft RunnersDesk gerade,** fragt der Installer, bevor er es beendet **[V]**. Bestätigte Zeiten sind dann schon gespeichert, und die Handys behalten ihre Zeiten, bis der Server wieder da ist. Möchte jemand es nicht beenden oder läuft es bei einem anderen angemeldeten Benutzer, bricht der Installer ab, bevor er etwas geändert hat.

**Werkzeug [V]:**

| | Velopack | Inno Setup | NSIS |
|---|---|---|---|
| Lizenz | MIT | eigene Lizenz, [von der OSI nicht anerkannt](https://spdx.org/licenses/) | zlib, Teile unter bzip2 und CPL 1.0 ([Quelle](https://nsis.sourceforge.io/License)) |
| Vorhandene Installation aktualisieren | ja, laut Quelltext | ja, schlägt den alten Ordner vor und fragt vor dem Schließen ([Doku](https://jrsoftware.org/ishelp/topic_setup_closeapplications.htm)) | selbst zu bauen **[Einschätzung]** |
| Update aus der Oberfläche | eingebaut, auch direkt von GitHub ([Doku](https://docs.velopack.io/integrating/update-sources)) | selbst zu bauen **[Einschätzung]** | selbst zu bauen **[Einschätzung]** |
| Für alle oder nur für einen | nur über ein zweites Paket im Format MSI ([Doku](https://docs.velopack.io/packaging/installer)) | ja, fragt beim Start ([Doku](https://jrsoftware.org/ishelp/topic_setup_privilegesrequiredoverridesallowed.htm)) | selbst zu bauen **[Einschätzung]** |
| Erkennt, ob für alle oder für einen installiert ist | in der Doku nicht beschrieben | ja, und verwendet dieselbe Art wieder ([Doku](https://jrsoftware.org/ishelp/topic_setup_usepreviousprivileges.htm)) | selbst zu bauen **[Einschätzung]** |
| Läuft das Programm noch | beendet es nach der Frage zum Update ohne weitere Warnung ([Quelltext](https://github.com/velopack/velopack/blob/develop/src/bins/src/commands/install.rs)) | fragt vorher | selbst zu bauen **[Einschätzung]** |

Empfehlung: Inno Setup **[V]**. Es erfüllt die Vorgaben zum Installieren und Erkennen von Haus aus. Das Update aus der Oberfläche lädt dann denselben Installer und startet ihn, das ist überschaubar **[Einschätzung]**.

Dafür gilt eine Ausnahme von unserer Regel, nur Bestandteile mit OSI-Lizenz auszuliefern **[E]** ([ADR 0012](../adrs/0012-lizenzen-und-code-signatur.md)). Der [Lizenztext](https://jrsoftware.org/files/is/license.txt) erlaubt jede Nutzung, auch geschäftlich, und das Ändern und Weitergeben; anerkannt hat ihn die OSI nicht. SignPath signiert solche Installer trotzdem (nächster Absatz). Die Entscheidung steht als Vorschlag in [ADR 0046](../adrs/0046-installer-mit-inno-setup.md). Angenommen wird sie, wenn der Versuch auf dem Surface geklappt hat.

**Wo die Daten liegen.** Heute hat jeder Windows-Benutzer eigene Daten in `%LocalAppData%\RunnersDesk`. Bei „für alle“ sähe ein zweiter Benutzer am selben Laptop deshalb einen leeren Verein. Bei „für alle“ sind die Daten deshalb gemeinsam **[E]**, 25.12.2026, und zwar in `%ProgramData%\RunnersDesk` **[V]**. Eine Deinstallation lässt sie in beiden Fällen stehen. Unter `%ProgramData%` darf ein zweiter Benutzer die Dateien des ersten nur lesen **[getestet]**, an den Rechten des Ordners abgelesen. Der Installer gibt deshalb allen Benutzern des Computers das Recht, dort zu ändern. Ob das reicht, zeigt der Versuch auf dem Surface **[O]**. Damit können alle Benutzer die Dateien des Vereins auch ändern und löschen. Ob das passt, entscheidet, wer einrichtet **[E]**, 26.12.2026; der Installer sagt es bei der Auswahl.

Das Programm erkennt die Art an einer Datei `shared-data`, die der Installer bei „für alle“ neben das Programm legt. Sie gilt für jeden Weg, es zu starten, nicht nur für die Verknüpfung.

**Falls es Velopack wird:** Es installiert nach `%LocalAppData%\<Paketname>`. Beim Deinstallieren entfernt es den ganzen Ordner ([Doku](https://docs.velopack.io/integrating/uninstalling)), und der Installer ersetzt ihn laut Quelltext auch bei einem Update. Unsere Daten liegen in `%LocalAppData%\RunnersDesk`. Der Paketname wird deshalb ein anderer, z. B. `RunnersDesk.App` **[V]**. Ein automatischer Test vergleicht beide Namen, denn eine Verwechslung löscht die Daten eines Vereins.

**Signatur:** Ohne sie warnt Windows vor dem Installer. Sie ist über SignPath vorgesehen (ADR 0012) und verlangt ein öffentliches Repository.

**SignPath und Inno Setup**, geprüft am 25.12.2026:

- Die [Bedingungen](https://signpath.org/terms.html) verlangen eine OSI-Lizenz „for all components“. Wörtlich genommen passt Inno Setup nicht, denn ein kleiner Teil davon steckt in jedem Installer.
- In der Praxis signiert SignPath solche Installer. Von 14 geprüften Installern aus der [Projektliste](https://signpath.org/projects) sind alle 14 mit Inno Setup gebaut, und 13 tragen eine gültige Signatur der SignPath Foundation, darunter Tera Term, Ditto, Pinta und espanso **[getestet]**. Der 14. (HeidiSQL) hat ein eigenes Zertifikat. In 67 von 378 auswertbaren Projekten der Liste liegt ein Skript für Inno Setup.
- Eine schriftliche Zusage ist das nicht. SignPath behält sich vor, die Regeln zu ändern. Gewissheit gibt erst die Annahme unseres Antrags **[O]**.
- Auch die .NET-Laufzeit ist nicht vollständig quelloffen: `coreclr.dll` und `Microsoft.DiaSymReader.Native.amd64.dll` stehen unter der [.NET Library License](https://github.com/dotnet/core/blob/main/license-information-windows.md). Beide liegen heute schon in unserem Paket für Windows. PicView und Servy bringen laut ihren Bauskripten die Laufzeit ebenfalls mit und werden von SignPath signiert. Auch dafür gilt eine Ausnahme **[E]** (ADR 0012).

**Was SignPath noch verlangt** und was daraus folgt:

- Das Programm muss in der Form, die signiert werden soll, schon veröffentlicht sein. Der erste Installer erscheint also ohne Signatur, und Windows warnt davor.
- Herausgeber in der Signatur ist die SignPath Foundation, nicht RunnersDesk.
- Auf der Startseite des Projekts und bei den Downloads steht eine „Code signing policy“ mit den zuständigen Personen und einem Satz zum Datenschutz. Die Suche nach neuen Versionen gehört dort hinein.
- Alle Beteiligten brauchen eine Anmeldung in zwei Schritten bei GitHub und SignPath, und jede Signatur wird von Hand freigegeben.
- SignPath kann die Dateien in einem Installer von Inno Setup nicht selbst signieren, seine [Liste der Formate](https://docs.signpath.io/artifact-configuration/reference) nennt es nicht. Andere Projekte signieren deshalb zuerst die Programme und danach den fertigen Installer, bei jeder Version also mindestens zwei Freigaben. Das Programm zum Deinstallieren braucht laut [Doku](https://jrsoftware.org/ishelp/topic_setup_signeduninstaller.htm) einen eigenen Schritt, aber nur nach einem Wechsel der Version von Inno Setup oder der Gestaltung.

**Kosten:** Inno Setup [bittet](https://jrsoftware.org/inno-setup/purchase) geschäftliche Nutzer um den Kauf einer Lizenz, verlangt sie aber nicht. Gemeint sind Einnahmen über 5000 USD im Jahr, auch aus Spenden.

**Ergebnis des Versuchs** mit Inno Setup 6.7.3 am 25.12.2026 auf Windows 11, nur mit „Nur für mich“ **[getestet]**:

| Versuch | Ergebnis |
|---|---|
| Neu einrichten | 7 Sekunden, ohne Administrator, mit Eintrag im Startmenü. Der Installer ist 60 MB groß (Stand 29.12.2026) |
| Neue Version, während RunnersDesk läuft | findet die vorhandene Installation ohne Nachfrage nach der Art, fragt vor dem Beenden, der Server endet sauber, die Daten bleiben |
| Neue Version, RunnersDesk soll weiterlaufen (26.12.2026) | bittet darum, es zu beenden. Nach „Abbrechen“ läuft die bisherige Version unverändert weiter, nach dem Beenden geht das Update weiter |
| Ältere Version über eine neuere | warnt und geht nur mit ausdrücklicher Zustimmung weiter |
| Entfernen, während RunnersDesk läuft | lehnt ab und nennt den Grund |
| Entfernen | Programm, Verknüpfungen und Eintrag in Windows sind weg, die Daten bleiben |

- „Für alle Benutzer“ hat am 29.12.2026 auf dem Surface funktioniert, mit der Freigabe in der Firewall und einem zweiten Windows-Benutzer ([Handtests](../handtests/installer.md)). Offen ist der Download aus dem Internet.
- Beim Update löscht der Installer die alten Webseiten, weil ihre Namen sich mit jeder Version ändern.
- Der Bau in der CI ist geschrieben, lief dort aber noch nicht. Er nutzt einen Windows-Rechner von GitHub, auf dem Inno Setup vorinstalliert ist (6.7.1, [Liste](https://github.com/actions/runner-images/blob/main/images/windows/Windows2025-VS2026-Readme.md), abgerufen am 26.12.2026). Dort wird auch „Für alle Benutzer“ ausprobiert, ohne Fenster und mit nur einem Windows-Benutzer.
- Velopack ist nicht ausprobiert, weil Inno Setup auf dem Surface alles Verlangte kann.

### Hinweis und Update in der Oberfläche

| Wie RunnersDesk läuft | Hinweis | Update über die Oberfläche |
|---|---|---|
| Installiert auf Windows | ja | ja **[E]** |
| Tragbare Version, Linux | ja | vorerst nein, Link zur Release-Seite **[V]** |
| Server mit Docker oder Helm | ja | nein **[E]**, das macht der Betreiber über Image oder Chart |

**Hinweis:**

- Mit Internet fragt das Programm einmal am Tag bei GitHub nach der neuesten Version **[V]**. Ohne Internet passiert nichts, auch keine Fehlermeldung.
- Die Übersicht zeigt „Version 1.3.0 ist verfügbar“ mit einem Link zu den Neuerungen, aber nur Personen, die Benutzer und Einstellungen verwalten **[V]**.
- Vorabversionen zeigt sie nicht an ([ADR 0023](../adrs/0023-semantische-versionierung.md)).
- GitHub sieht dabei die IP-Adresse, aber keine Daten des Vereins. In `runnersdesk.toml` lässt sich die Suche abschalten **[V]**.

**Update auf Windows [V]:**

1. Ein Klick auf „Jetzt aktualisieren“ lädt die neue Version und prüft, ob sie vollständig und unverändert ist.
2. Das Programm sichert die Daten, beendet sich, richtet die neue Version ein und startet wieder. Die Seite im Browser wartet und lädt dann neu.
3. Scheitert das Laden oder Prüfen, läuft die bisherige Version einfach weiter.

- Von selbst richtet RunnersDesk nie etwas ein. Eine Funktion von Velopack, die geladene Updates beim nächsten Start einrichtet, wird abgeschaltet.
- Solange Geräte verbunden sind, ist der Knopf gesperrt und nennt den Grund. Sobald es Veranstaltungen im Programm gibt, gilt das auch während einer laufenden.
- Der Knopf erscheint nur direkt am Laptop, nicht auf einem anderen Gerät im Netz.

**Auf einem Server** steht statt des Knopfs: „Das Update richtet ein, wer den Server betreibt.“ Der Server kann sich gar nicht selbst aktualisieren, denn diese Funktion steckt nur im Windows-Programm. Es gibt also keinen Schalter, den jemand falsch setzen kann.

**Voraussetzung:** Installer und Hinweis brauchen öffentliche Releases. Solange das Repository privat ist, kommt niemand ohne Anmeldung an die Dateien, und ein Zugangsschlüssel darf nicht im Programm stecken.

**Zurück zur alten Version** geht nur mit der Sicherung von vor dem Update. Was danach erfasst wurde, fehlt dann (ADR 0035).

### Tragbare Version

Das ZIP enthält dasselbe Programm. Die Daten bleiben im Ordner `data` daneben. Sie bekommt das Symbol, aber keine Verknüpfungen. Ob sie sich später auch über die Oberfläche aktualisieren kann, zeigt der Versuch mit Velopack **[O]**.

### Linux und macOS

- Ein Installer für Linux und macOS kommt später **[E]**, 25.12.2026. Bis dahin starten beide wie bisher, ohne Symbol.
- Ein Symbol ist auf beiden möglich, geprüft am 25.12.2026 in der Doku, nicht ausprobiert. Windows Forms kann das nicht. [Avalonia](https://docs.avaloniaui.net/controls/navigation/trayicon) (MIT) zeigt eines auf Windows, in der Menüleiste von macOS und auf Linux.
- Unter Linux hängt es von der Oberfläche ab: KDE zeigt solche Symbole von sich aus, Ubuntu mit einer mitgelieferten Erweiterung. Unter GNOME ohne diese Erweiterung, etwa bei Fedora, bleibt es unsichtbar. Dort muss „Beenden“ im Menü der Oberfläche reichen.
- Vorschlag **[V]**: Windows bleibt bei der gebauten Lösung. Kommt der Installer für Linux und macOS, bekommen beide ein Symbol mit Avalonia. Dann entscheidet ein Versuch, ob Windows dieselbe Lösung übernimmt. Der Server im selben Prozess, die Sperrdatei und „Beenden“ in der Oberfläche sind nicht an Windows gebunden.

## Schritte

1. **Start und Symbol:** gemeinsames Programm, Sperrdatei, Browser öffnen, Menü, Beenden, Meldungen, Firewall. Geht schon mit dem ZIP, ohne Installer. Gebaut am 25.12.2026.
2. **Installer ausprobieren:** auf dem Surface, erst als Versuch, jeweils für alle und nur für einen: neu installieren, über eine ältere Version installieren, auch während RunnersDesk läuft, und deinstallieren. Der ADR dazu und der Bau in der CI sind geschrieben. Auf einem Windows-PC am 25.12.2026 mit „Nur für mich“ ausprobiert.
3. **Hinweis und Update in der Oberfläche:** sobald die Releases öffentlich sind.

## Tests

**Automatisch:** zweiter Start mit denselben und mit anderen Daten, belegter Port, Sperrdatei nach einem Absturz, Beenden während eine Zeit ankommt, Paketname ungleich Datenordner, Webseiten im Paket vorhanden, Ordner und Texte des Installers passend zum Programm, Vergleich der Versionen, Hinweis ohne Internet und bei einer Antwort mit Fehler, kein Update auf dem Server, Texte auf Deutsch und Englisch.

**Von Hand:** Schritt 1 in der [Liste „Start und Symbol“](../handtests/start.md), Schritt 2 in der [Liste „Installer“](../handtests/installer.md). Mit Schritt 3 kommt das Update über die Oberfläche dazu.

## Fragen

Beantwortet am 25.12.2026: Der Installer liegt auf GitHub und aktualisiert eine vorhandene Installation. Die Oberfläche bietet das Update an, auf einem Server zeigt sie nur den Hinweis **[E]**.

- **Stufe von A-123:** Stufe 2. Stufe 2 meint vorerst alles nach dem ersten Release; später lassen sich die Anforderungen genauer auf Versionen verteilen **[E]**.
- **„Beenden“ auch in der Oberfläche:** ja **[E]**.
- **Schritt 1 bauen:** ja **[E]**.
- **Installation:** wahlweise für alle oder nur für einen; eine vorhandene wird erkannt und zum Update angeboten **[E]**.
- **Ausnahmen für die Lizenz von Inno Setup und für die beiden Dateien der .NET-Laufzeit:** ja **[E]** ([ADR 0012](../adrs/0012-lizenzen-und-code-signatur.md)).
- **Schritt 2 anfangen:** ja **[E]**.
- **Gemeinsame Daten bei „für alle“:** ja, sonst hätte jeder Windows-Benutzer einen eigenen, leeren Verein **[E]**.
