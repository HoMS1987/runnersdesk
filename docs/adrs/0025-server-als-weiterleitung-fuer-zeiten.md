# 0025. Server als Weiterleitung für Zeiten einer ausgeliehenen Veranstaltung

Datum: 2026-12-21

## Status

Accepted. Umsetzung später, die Vorgaben für Stufe 1 gelten sofort.

## Kontext

Läuft RunnersDesk auf einem Server, sollen Handys ihre Zeiten auch über das Mobilfunknetz schicken können, mit dem WLAN
am Ziel als Rückfallweg (A-107). Das hilft vor allem einem Vorposten außerhalb der WLAN-Reichweite (A-104).

Am Ziel arbeitet aber meist ein Laptop, der die Veranstaltung vom Server ausgeliehen hat
([ADR 0017](0017-ausleihe-von-veranstaltungen.md)). Solange die Ausleihe besteht, ist die Veranstaltung auf dem Server nur
lesbar. Würden Handys ihre Zeiten direkt in die Veranstaltung auf dem Server schreiben, gäbe es zwei Stellen, an denen
Ergebnisse entstehen, und die Sperre wäre aufgehoben.

## Entscheidung

- Für eine ausgeliehene Veranstaltung ist der Server nur eine Weiterleitung. Er nimmt Zeitnahme-Ereignisse von Geräten
  entgegen, legt sie in einem Postfach je Veranstaltung ab und gibt sie an den ausleihenden Laptop weiter, sobald dieser
  Internet hat. In die Veranstaltung selbst schreibt er nichts.
- Der Laptop bleibt die einzige Stelle, an der Ergebnisse entstehen. Die Sperre aus ADR 0017 bleibt unverändert.
- Auf demselben Weg kann der Server die gemeinsame Warteliste zwischen Geräten im Mobilfunk und im WLAN weiterreichen
  (Gesamtdesign 6.4), über den Laptop als Mittelpunkt.
- Ein Handy kennt beide Adressen, Server und Laptop, und sendet an die, die gerade erreichbar ist. Es darf auch an beide
  senden.
- Ist die Veranstaltung nicht ausgeliehen, arbeitet der Server wie in der Betriebsart „Server“ vorgesehen und übernimmt die
  Ereignisse direkt.

Vorgaben für Stufe 1, damit die Weiterleitung später ohne Umbau dazukommt:

- Jedes Ereignis trägt eine eigene Kennung, Gerät und laufende Nummer (schon in
  [ADR 0006](0006-zeitnahme-als-eigene-web-app.md)). Doppelt ankommende Ereignisse übernimmt der Laptop nur einmal.
- Die Freigabe eines Geräts (Einladungstoken im QR-Code) muss sich später auch vom Server prüfen lassen, z. B. mit einem
  Schlüssel, den der Server beim Ausleihen für diese Veranstaltung ausgibt. Das Format der Freigabe sieht das vor.
- Zeitnahme-Ereignisse enthalten nur Startnummern, Zeiten und Gerätedaten, keine Namen (A-83). Über den Server laufen damit
  keine Personendaten.

## Konsequenzen

- Mobilfunk als Weg und die Ausleihe vertragen sich, ohne Konflikte zwischen zwei Datenständen.
- Die Weiterleitung hilft nur, wenn der Laptop wenigstens zeitweise Internet hat. Ohne Internet am Laptop bleibt das WLAN
  der einzige Weg.
- Wie schnell Meldungen eines Vorpostens über den Server am Ziel ankommen, hängt davon ab, wie oft der Laptop das Postfach
  abholt bzw. ob er eine dauerhafte Verbindung hält. Das ist beim Bau zu messen.
- Der Server braucht ein Postfach je Veranstaltung mit Aufbewahrungsfrist. Nach Rückgabe der Ausleihe und bestätigter
  Übernahme wird es geleert.
- Ein Handy mit zwei Adressen muss sauber anzeigen, ob seine Erfassungen angekommen sind, egal auf welchem Weg.

Siehe auch: [ADR 0014](0014-server-betrieb-docker-helm.md), [ADR 0019](0019-einfaches-loeschkonzept.md),
[Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
