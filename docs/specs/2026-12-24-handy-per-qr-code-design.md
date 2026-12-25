# Handy per QR-Code verbinden

Stand: 24.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen.

## Auf einen Blick

- Am Laptop steht ein QR-Code. Das Handy scannt ihn mit der normalen Kamera, die Zeitnahme öffnet sich und ist verbunden.
- Der Server nimmt Zeiten nur noch von verbundenen Handys an. Ohne Zugang bleiben die Zeiten auf dem Handy und gehen später hinaus, es geht keine verloren.
- Wer nicht scannen kann, tippt denselben Code ein: zehn Zeichen.
- Jedes Handy bekommt beim Verbinden einen eigenen Schlüssel. Ein neuer Code sperrt deshalb niemanden aus, und ein einzelnes Handy lässt sich trennen.
- Den QR-Code sehen nur Angemeldete und bekannte Computer. Das gilt seit der [Anmeldung](2026-12-24-anmeldung-design.md) vom 25.12.2026; dieser Entwurf beschreibt noch den Stand davor.
- Jedes Handy bekommt beim Verbinden eine Nummer, die am Laptop und am Handy steht. Am Laptop kann man ihm einen Namen geben.
- Die Android-App öffnet sich über einen Knopf auf der Seite, die der QR-Code zeigt. App und Browser auf demselben Handy zählen als ein Gerät. Eine Kamera in der App ist nicht nötig.
- Der Eigentümer hat am 24.12.2026 alle Fragen entschieden (Abschnitt „Entscheidungen“).

## Ziel

Heute tippt der Helfer eine Adresse ein, und der Server nimmt Zeiten von jedem an, der ihn erreicht. Geplant ist, dass ein Handy durch Scannen verbunden wird (A-41) und der Code den Zugang regelt ([ADR 0006](../adrs/0006-zeitnahme-als-eigene-web-app.md)). Am Handy soll das Scannen genügen **[E]** ([https-im-lokalen-netz.md](../https-im-lokalen-netz.md#vorgabe-am-handy-nur-der-qr-code)).

## Nicht-Ziele

- Keine Bindung an Veranstaltung und Aufgabe. Beides gibt es im Programm noch nicht; der Zugang bekommt diese Angaben später dazu.
- Keine Anmeldung für die Verwaltung. Sie kommt mit den Konten und muss vor dem ersten Release da sein **[E]**. Danach sehen nur Angemeldete den QR-Code, „Neuer Code“ und „Trennen“.
- Kein Scanner in der Android-App. Der Eigentümer möchte ihn später **[E]**.
- Kein QR-Code für das WLAN selbst und keine Auslieferung der App durch den Laptop ([ADR 0018](../adrs/0018-android-paket-als-zusatz.md)).
- Kein Schutz gegen jemanden, der den Funkverkehr mitliest. Über einfaches HTTP im WLAN ist das nicht möglich ([ADR 0007](../adrs/0007-https-im-lokalen-netz.md)).

## Ablauf

**Am Laptop** steht über der Live-Liste:

```
┌──────────────────────────────────────────────┐
│ Handy oder Tablet verbinden                  │
│                                              │
│  ███████   Mit der Kamera scannen.           │
│  █ QR  █                                     │
│  ███████   Oder von Hand:                    │
│            192.168.2.80:5080/t/              │
│            Code: K7QF2-M9XPT                 │
│                                              │
│  Netzwerk: [ Ethernet, 192.168.2.80  ▾ ]     │
│  [ Neuer Code ]                              │
├──────────────────────────────────────────────┤
│ Verbundene Geräte                            │
│  Ziel links, Android, 12 Zeiten, gerade eben │
│                      [Umbenennen] [Trennen]  │
└──────────────────────────────────────────────┘
```

**Handy mit Browser:** scannen, Link antippen, fertig. Die Zeitnahme zeigt „Verbunden“.

**Handy mit Android-App:** scannen, Link antippen, auf der Seite „In der App öffnen“ antippen. Die App übernimmt Adresse und Zugang. Der Knopf erscheint nur auf Android. Fehlt die App, kommt die Seite zurück und sagt das; die Zeitnahme geht dann im Browser weiter.

**Von Hand:** Fehlt der Zugang, zeigt die Zeitnahme ein Feld für den Code. In der App stehen dort Adresse und Code.

**Zugang fehlt oder wurde getrennt:** Oben steht „Kein Zugang, bitte den QR-Code am Laptop scannen“. Der Knopf „Zeit“ funktioniert weiter, jede Zeit wird gespeichert und nach dem Verbinden gesendet.

## Wie es funktioniert

- **Code:** zehn zufällige Zeichen ohne verwechselbare (kein 0/O, 1/I/L), das sind rund 49 Bit. Erraten über das Netz ist damit aussichtslos. Er gilt, bis am Laptop „Neuer Code“ gedrückt wird.
- **QR-Code:** `http://192.168.2.80:5080/t/#c=K7QF2M9XPT`. Was hinter dem `#` steht, schickt der Browser nicht an den Server, deshalb landet es nicht im Protokoll. Die Seite entfernt es nach dem Verbinden aus der Adresszeile.
- **Verbinden:** Das Handy schickt den Code einmal an den Server und bekommt einen eigenen zufälligen Schlüssel (256 Bit). Der Server speichert davon nur den Hashwert.
- **Im Browser** liegt der Schlüssel in einem Cookie, das Skripte nicht lesen können (`HttpOnly`, `SameSite=Strict`, über HTTPS auch `Secure`). Das ist auf dem iPhone entscheidend: Beim Ablegen auf dem Home-Bildschirm übernimmt die Web-App ab iOS 17.2 die Cookies aus Safari, aber keinen anderen Speicher ([WebKit](https://webkit.org/blog/14787/webkit-features-in-safari-17-2/)).
- **In der App** wird der Schlüssel gespeichert und bei jeder Anfrage mitgeschickt (`Authorization`), weil die Seite dort nicht vom Server kommt. Er geht nur an den Server, der ihn vergeben hat.
- **Vom Browser in die App:** Der Knopf ist ein Link der Form `intent://join?server=…&code=…`, den nur die App `com.runnersdesk` annimmt. Er nennt auch die Kennung des Browsers. App und Browser haben dadurch dieselbe Nummer und denselben Namen und stehen am Laptop als ein Gerät **[E]**. „Trennen“ gilt für beide.
- **Zeiten im Browser:** Der Browser behält seinen Zugang, denn dort gespeicherte Zeiten kann nur er senden. Solange welche warten, zeigt die Seite statt des Knopfs einen Hinweis.
- **Geschützt** sind Zeiten senden, Uhrabgleich und Protokoll des Handys. Ohne gültigen Schlüssel antwortet der Server mit 401. Für das Handy ist das ein Fehlversuch wie jeder andere, die Zeiten bleiben auf „gespeichert“.
- **Adresse im QR-Code:** Ist die Seite am Laptop über eine Netzadresse oder einen Namen geöffnet, wird genau diese verwendet. Ist sie über `localhost` geöffnet, schlägt der Server die Adressen seiner Netzwerke vor, zuerst die mit Verbindung zum Router. Bei mehreren gibt es eine Auswahl.

## Namen der Geräte

Vom Eigentümer am 24.12.2026 entschieden **[E]**:

- Beim ersten Verbinden bekommt das Handy die nächste freie Nummer: „Gerät 1“, „Gerät 2“. Sie steht am Laptop und oben in der Zeitnahme, der Helfer kann sie vorlesen. Am Handy gibt es keinen zusätzlichen Schritt.
- Am Laptop lässt sich das Handy umbenennen, zum Beispiel in „Ziel links“. Der Name erscheint kurz danach auch am Handy und steht in der Liste der Zeiten. Zwei Handys dürfen nicht gleich heißen.
- Nummer und Name bleiben beim Trennen und erneuten Scannen erhalten. Eine Nummer, unter der Zeiten stehen, wird nie ein zweites Mal vergeben, sonst stünden Zeiten unter dem falschen Handy. Mit den Veranstaltungen können die Nummern je Veranstaltung wieder bei 1 beginnen.
- Die Oberfläche sagt „Gerät“, weil auch Tablets und Notebooks Zeiten nehmen. Nur die Überschrift am QR-Code nennt „Handy oder Tablet“, damit sofort klar ist, was gemeint ist.
- Dazu steht die Geräteart, etwa „Android“ oder „iPhone“. Das genaue Modell verraten iPhones nie und Chrome auf Android über einfaches HTTP nicht. Größere Android-Tablets melden sich in Chrome als Linux; der Touchscreen verrät, was es ist.
- Die Web-App auf dem iPhone-Home-Bildschirm hat einen eigenen Speicher und meldet sich deshalb als neues Gerät. Sie übernimmt Nummer und Namen mit dem Zugang.
- Gleiche Nummer heißt gleiches Gerät: Die Liste am Laptop fasst solche Einträge zusammen **[E]**. Waren App und Browser schon getrennt verbunden, gilt die Nummer der App für beide.
- Das Eingabefeld schlägt einen Ort oder eine Aufgabe vor, denn der Name eines Helfers wäre ein Personendatum. Ins Protokoll kommt nur die Nummer.

## Was schiefgehen kann

| Fall | Verhalten |
|---|---|
| Laptop wird neu gestartet | Schlüssel stehen in der Datenbank, die Handys bleiben verbunden |
| Datenbank ist neu, oder das Handy wurde erst nach der eingespielten Sicherung verbunden | Die Handys zeigen „Kein Zugang“, behalten ihre Zeiten und werden neu gescannt |
| Laptop bekommt eine andere Adresse | Neu scannen. In der App bleiben alle Zeiten sichtbar; im Browser gehören sie zur alten Adresse, das ist heute schon so |
| Handy scannt den Code zweimal | Es bekommt einen neuen Schlüssel, die gespeicherten Zeiten bleiben |
| Ein Fremder hat den Code fotografiert | „Neuer Code“ und das fremde Handy trennen. Seine Zeiten bleiben gespeichert und sind am Gerät erkennbar |
| Handy ist beim Scannen in der App offline | Die App merkt sich den Code und verbindet sich, sobald der Laptop erreichbar ist, auch nach einem Neustart der App |
| Android beendet die App und startet sie wieder | Der alte Link zählt nicht noch einmal, die App nutzt ihren Schlüssel |

## Ansätze

**Zugang**

| Ansatz | Bewertung |
|---|---|
| A. Alle Handys benutzen denselben Code dauerhaft | am einfachsten, aber ein neuer Code trennt mitten im Lauf alle Handys |
| **B. Code nur zum Verbinden, danach eigener Schlüssel je Handy** | **gewählt [E]**: braucht eine Tabelle mehr, dafür bleiben die anderen Handys verbunden, wenn eines getrennt wird |

**Android-App**

| Ansatz | Bewertung |
|---|---|
| **A. Knopf „In der App öffnen“ auf der Seite** | **gewählt für den Anfang [E]**: ein Tipp mehr, keine Kamera-Erlaubnis, kein zusätzlicher Scanner. Das übliche Verfahren in Chrome ([Doku](https://developer.chrome.com/docs/android/intents)); andere Browser sind zu testen |
| B. Scanner in der App | ein Tipp weniger, wenn die App schon offen ist; braucht Kamera-Erlaubnis und eine Bibliothek, das offizielle Plugin bringt zwei Scanner mit. Kommt später dazu **[E]** |

**Wer den Code sieht**

| Ansatz | Bewertung |
|---|---|
| A. Nur der Laptop selbst | wirkt sofort, wird mit der Anmeldung aber überflüssig und braucht für den Testserver eine Ausnahme |
| **B. Bis zur Anmeldung jeder, der die Hauptseite öffnet** | **gewählt [E]**: nichts zu bauen, was später wieder wegfällt. Bis dahin schützt der Code nicht vor Leuten im selben Netz |
| C. Zuerst die Anmeldung bauen | groß, sie hängt an Konten und Vereinsschlüssel; kommt vor dem ersten Release |

## Umsetzung

Zwei PRs, damit jeder überschaubar bleibt:

1. Server, Seite am Laptop und Web-App. Neue Bibliothek: `uqr` (MIT, ohne weitere Abhängigkeiten) zum Zeichnen des QR-Codes im Browser.
2. Android-App: Knopf auf der Seite, Übernahme von Adresse und Code, Eingabe von Hand. Neue Bibliothek: `@capacitor/app` (MIT) zum Empfangen des Links.

Mit dem ersten PR nimmt der Server von der App `0.1.0-alpha02` keine Zeiten mehr an. Beide gehören deshalb in dieselbe Version.

## Tests

**Automatisch:** Verbinden mit richtigem, falschem und altem Code; Senden ohne, mit und mit getrenntem Schlüssel; ein zweites Handy bleibt beim Trennen verbunden; Zeiten ohne Zugang gehen nach dem Verbinden hinaus. Dazu der ganze Weg im Browser und beide Datenbanken.

**Von Hand, schon vor dem 27.12. möglich:** Der QR-Code erscheint am PC zu Hause und ist über RustDesk zu sehen, das Handy hängt per VPN im Heimnetz.

1. Honor mit Browser: scannen und Zeit nehmen.
2. Honor mit App: scannen, „In der App öffnen“, Zeit nehmen. Mit Chrome und Edge.
3. Handy trennen, Zeit nehmen, neu scannen: Die Zeit kommt an.
4. Surface per VPN als zweites Gerät: bleibt verbunden, wenn das Handy getrennt wird.

**Erst im WLAN zu Hause, ab 27.12.:** iPhone über die HTTPS-Adresse des Clusters scannen lassen, die Seite auf den Home-Bildschirm legen, dort eine Zeit nehmen. Das prüft das Cookie. Per VPN geht es mit diesem iPhone nicht.

## Entscheidungen

Vom Eigentümer am 24.12.2026:

1. Jedes Handy bekommt einen eigenen Schlüssel **[E]**.
2. Die App öffnet sich vorerst über „In der App öffnen“, ein Scanner in der App kommt später **[E]**.
3. Keine eigene Schutzmaßnahme für die Anzeige des QR-Codes, solange RunnersDesk nur im vertrauten Netz läuft. Die Anmeldung löst das vor dem ersten Release **[E]**.
4. Der Code gilt vorerst, bis jemand „Neuer Code“ drückt. Ein Ablauf kommt mit den Veranstaltungen dazu **[E]**.
5. Handys bekommen automatisch eine Nummer und lassen sich am Laptop umbenennen **[E]**.
6. App und Browser auf demselben Handy zählen als ein Gerät **[E]**.
