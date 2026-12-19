# 0017. Ausleihe von Veranstaltungen zwischen Server und Laptop

Datum: 2026-12-18

## Status

Accepted

## Kontext

Ein Verein kann auf einem Server arbeiten und am Lauftag offline mit einem Laptop am Ziel stehen.
Der Abgleich soll einfach sein, gleichzeitiges Hochladen verhindern und gleichzeitige
Wettkämpfe erlauben.

## Entscheidung

- Ein Laptop leiht eine Veranstaltung vom Server aus und lädt dafür Meldungen, Personen,
  Altersklassen-Standard und Vorlagen herunter.
- Der Server sperrt nur diese Veranstaltung für eine Installation; sie ist dort bis zur Rückgabe
  nur lesbar. Andere Veranstaltungen bleiben frei.
- Bei der Rückgabe werden Ereignisprotokoll, Meldungen und Personenänderungen in einem Schritt
  übernommen.
- Konflikte bei Personen-Stammdaten landen in einer Prüfliste.
- Ein Vereinsadmin kann eine Ausleihe im Notfall aufheben; ein späterer Upload wird dann nur als
  Prüffall angenommen.

## Konsequenzen

- Einfaches Modell ohne laufende Synchronisation.
- Derselbe Änderungsmechanismus dient später für laufenden Abgleich, Cup-Freigabe und
  Online-Anmeldungen während der Ausleihe.
- Während der Ausleihe sind auf dem Server keine Änderungen an der Veranstaltung möglich.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
