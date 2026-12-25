# 0040. Zugang der Handys: Code zum Verbinden, eigener Schlüssel je Handy

Datum: 2026-12-24

## Status

Accepted

## Kontext

Bisher nahm der Server Zeiten von jedem an, der ihn erreichte. [ADR 0006](0006-zeitnahme-als-eigene-web-app.md) sieht vor, dass Handys per QR-Code beitreten. Offen war, was der Code genau tut, wo das Handy seinen Zugang aufbewahrt und was mit Zeiten ohne Zugang geschieht. Der Eigentümer hat das [Design](../specs/2026-12-24-handy-per-qr-code-design.md) am 24.12.2026 freigegeben.

## Entscheidung

- **Code nur zum Verbinden:** Der QR-Code enthält die Adresse der Zeitnahme und einen zufälligen Code aus zehn Zeichen. Er gilt, bis am Laptop „Neuer Code“ gedrückt wird.
- **Eigener Schlüssel je Handy:** Für den Code bekommt das Handy einmalig einen zufälligen Schlüssel mit 256 Bit. Der Server speichert nur dessen SHA-256-Hashwert. Ein neuer Code trennt deshalb niemanden, und ein einzelnes Handy lässt sich trennen.
- **Der Code steht hinter dem `#`:** Diesen Teil der Adresse schickt der Browser nicht an den Server, er gelangt in kein Protokoll. Die Seite entfernt ihn nach dem Verbinden.
- **Im Browser ein Cookie** (`HttpOnly`, `SameSite=Strict`, über HTTPS auch `Secure`): Skripte sehen den Schlüssel nicht. Beim Ablegen auf dem Home-Bildschirm übernimmt das iPhone ab iOS 17.2 Cookies, aber keinen anderen Speicher ([WebKit](https://webkit.org/blog/14787/webkit-features-in-safari-17-2/)).
- **In der Android-App der `Authorization`-Header**, weil deren Seite nicht vom Server kommt. Die App bekommt Adresse und Code über einen `intent://`-Link der Seite, die der QR-Code öffnet, und empfängt ihn mit `@capacitor/app` (MIT). App und Browser auf demselben Handy haben je einen Schlüssel, aber dieselbe Nummer, und gelten am Laptop als ein Gerät.
- **Geschützt** sind Zeiten senden, Uhrabgleich und Protokoll des Handys. Ohne gültigen Schlüssel antwortet der Server mit 401. Das Handy behält seine Zeiten und sendet sie nach dem Verbinden.
- **QR-Code im Browser gezeichnet** mit der Bibliothek `uqr` (MIT, ohne weitere Abhängigkeiten).

## Konsequenzen

- Die Schlüssel stehen in der Datenbank, verbundene Handys bleiben nach einem Neustart des Servers verbunden. Mit einer neuen Datenbank müssen sie neu scannen, nach dem Einspielen einer Sicherung nur die, die danach verbunden wurden ([ADR 0041](0041-sicherung-als-gepruefte-kopie.md)).
- Ältere Versionen der Zeitnahme können an einen neuen Server nicht mehr senden. Server und Android-App gehören deshalb in dieselbe Version.
- Den Code sehen seit dem 25.12.2026 nur Angemeldete und bekannte Computer, trennen können nur Angemeldete ([ADR 0043](0043-anmeldung-mit-cookies-und-rechten.md)). Bis dahin konnte das jeder im selben Netz.
- Über einfaches HTTP kann jemand im selben WLAN den Schlüssel mitlesen ([ADR 0007](0007-https-im-lokalen-netz.md)).
- Die Bindung an Veranstaltung und Aufgabe aus ADR 0006 folgt, sobald es beides im Programm gibt.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
