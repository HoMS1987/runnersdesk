# 0012. OSI-Lizenzen und Code-Signatur über SignPath

Datum: 2026-12-18

## Status

Accepted

## Kontext

Code-Signatur ist nötig, damit Windows das Programm nicht blockiert. Kostenpflichtige Wege sind
teuer oder für Einzelpersonen in der EU nicht verfügbar. Die SignPath Foundation signiert
kostenlos, verlangt aber OSI-Lizenz, öffentliches Repository und keine proprietären
Abhängigkeiten. Eine kleine Aufwandsentschädigung (z. B. bezahltes Hosting) soll möglich bleiben.

## Entscheidung

- Alle Abhängigkeiten müssen OSI-lizenziert sein und kommerzielle Nutzung erlauben; CI prüft das.
- Windows-Pakete werden über SignPath signiert.
- Die Projektlizenz wird kurz vor der Veröffentlichung gewählt; Favorit ist AGPL-3.0.
- Bis zum ersten Release bleibt das Repository privat. Bis zur Lizenzwahl keine Fremdbeiträge
  ohne Zustimmungserklärung.

## Konsequenzen

- Kostenlose Signatur, aber Veröffentlichung des Quellcodes nötig.
- Einschränkung bei der Wahl von Bibliotheken.
- Die Lizenzentscheidung bleibt offen, bis mehr Klarheit über das Geschäftsmodell besteht.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
