# 0050. Die Meldung merkt sich, was das Ergebnis braucht; der Name steht nur beim Läufer

Datum: 2026-12-30

## Status

Accepted

## Kontext

Ein Ergebnis soll zeigen, was am Lauftag galt: Verein, Wohnort, Jahrgang und Altersklasse von damals. Gleichzeitig muss ein Verein eine Person löschen oder ihren Namen berichtigen können (A-87, A-88, [ADR 0019](0019-einfaches-loeschkonzept.md)). Stünde der Name in jeder Meldung, müsste beides an vielen Stellen geschehen. Den [Entwurf](../specs/2026-12-30-datenmodell-design.md) hat der Eigentümer am 30.12.2026 angenommen.

## Entscheidung

- **Name und Kontaktdaten stehen nur beim Läufer** (Ausnahme: Wohnort, siehe unten), verschlüsselt mit dem Vereinsschlüssel ([ADR 0009](0009-verschluesselung-der-personendaten.md)). Nach einer Heirat zeigen deshalb auch neu erstellte Listen früherer Läufe den neuen Namen **[E]**.
- **Die Meldung kopiert Jahrgang, Geschlecht, Team, Wohnort und Altersklasse.** Der Wohnort ist auch dort verschlüsselt. Er steht in Listen bei Läufern ohne Verein, und eine Liste soll sich durch einen Umzug nicht nachträglich ändern **[E]**. Bis zum Abschluss der Veranstaltung folgt sie Änderungen am Läufer, danach nicht mehr. Ausnahme: Werden zwei Schreibweisen desselben Teams zusammengeführt, gilt das auch für alte Meldungen.
- **Beim Löschen einer Person** verliert die Meldung den Verweis, Jahrgang, Team, Wohnort und den Grund für den Status. Die frühere Kennung wird gemerkt, damit eine alte Sicherung die Person nicht zurückbringt. Startnummer, Zeit, Geschlecht und Altersklasse bleiben, damit die Plätze der anderen stimmen.
- **Plätze werden nie gespeichert**, sondern bei jedem Abruf aus Zeit und Status berechnet ([ADR 0037](0037-zeiten-runden-und-plaetze.md)).
- **Verschlüsselt** sind zusätzlich zur Liste in ADR 0009 Wohnort, Nationalität und der Grund für den Status. Später nachholen ließe es sich nicht mit einer gewöhnlichen Migration, weil beim Start der Schlüssel fehlt.
- **Die Datenbank selbst sichert** die Trennung der Vereine bei jeder Verknüpfung, eine Startnummer je Veranstaltung, eine Meldung je Person und Wettbewerb, eine Schreibweise je Team und dass Meldung und Wettbewerb zur selben Veranstaltung gehören.
- **Tabellen- und Spaltennamen der verschlüsselten Werte sind Teil der Verschlüsselung** ([ADR 0036](0036-verfahren-der-verschluesselung.md)). Wer sie umbenennt, muss die Werte neu verschlüsseln.

**Alternativen:**

- **Name in jeder Meldung:** Alte Listen blieben auch nach einer Heirat wie gedruckt, aber Löschen und Berichtigen wären fehleranfällig.
- **Nichts kopieren:** einfacher, aber ein Vereinswechsel würde alte Ergebnisse ändern.
- **Plätze speichern:** schneller zu lesen, könnte aber von den Zeiten abweichen.

## Konsequenzen

- Wer nach Namen sucht oder sortiert, entschlüsselt alle Läufer im Speicher. Bei 5.000 Läufern dauert das auf dem Entwicklungsrechner rund 0,2 Sekunden.
- Ändern sich Tag oder Altersklassen einer Veranstaltung, müssen ihre Meldungen neu berechnet werden (`EntryStore.RefreshAsync`).
- Ohne angemeldete Person ist der Schlüssel nicht offen, und es gibt keine Liste mit Namen.
