# 0038. Übersetzungen mit vue-i18n

Datum: 2026-12-23

## Status

Proposed

## Kontext

Die Oberfläche soll es auf Deutsch und Englisch geben, weitere Sprachen wie Polnisch später (A-95). In den Testseiten für Laptop und Handy standen die Texte fest im Code. Der Eigentümer hat die Umstellung am 2026-12-23 freigegeben, bevor weitere Oberfläche dazukommt.

## Entscheidung

- Beide Oberflächen verwenden [vue-i18n](https://vue-i18n.intlify.dev/) (MIT). Eine eigene Lösung wäre kleiner, müsste aber Mehrzahlformen selbst regeln; Polnisch hat davon mehr als zwei.
- Texte stehen je Oberfläche in `src/locales/de.json` und `src/locales/en.json`. Komponenten enthalten keine Anzeigetexte, nur Schlüssel.
- Uhrzeiten und Zahlen formatiert `Intl` nach der Sprache, zum Beispiel `10:00:05,3` und `10:00:05.3`.
- Die Sprache kommt vom Browser: die erste bevorzugte Sprache, die es gibt, sonst Englisch. Eine Auswahl in der Oberfläche kommt mit den Anzeige-Einstellungen.
- Tests prüfen, dass beide Dateien dieselben Texte, Platzhalter und Mehrzahlformen haben und dass kein fester Text in einer Vorlage steht.

## Konsequenzen

- Eine weitere Sprache braucht eine Datei je Oberfläche, einen Eintrag in `src/i18n.ts` und bei Bedarf eine Mehrzahlregel.
- Die kleine Datei `i18n.ts` gibt es zweimal, weil beide Oberflächen eigene Projekte sind. Kommt mehr Gemeinsames dazu, lohnt ein geteiltes Paket.
- Der Test auf feste Texte sieht nur sichtbaren Text in Vorlagen, nicht Zeichenketten im Skriptteil und nicht Attribute. Das bleibt ein Punkt für Reviews.
- Der Name der Web-App auf dem Home-Bildschirm („Zeitnahme“) bleibt in jeder Sprache gleich, weil das Manifest nur eine Sprache enthält.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
