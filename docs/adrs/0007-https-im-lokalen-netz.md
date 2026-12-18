# 0007. HTTP als Basis, optionaler Zertifikatsdienst für HTTPS im lokalen Netz

Datum: 2026-12-18

## Status

Accepted

## Kontext

Browser erlauben Service Worker, PWA-Installation, Wake Lock und Kamera nur in sicheren Kontexten.
`http://192.168.x.x` ist keiner. Geprüft wurden eigene Stammzertifizierungsstelle, gemeinsames
Wildcard-Zertifikat, Let's Encrypt direkt, Plex-Modell und native Hülle ([Technische Analyse](../tech-analyse.md), Abschnitt 3.2).

## Entscheidung

- Die Zeitnahme funktioniert immer über einfaches HTTP, ohne Service Worker.
- Optional stellt ein zentraler Zertifikatsdienst nach dem Plex-Modell pro Installation ein
  Let's-Encrypt-Zertifikat für `*.<id>.<domain>` aus (DNS-01). Ein eigener DNS-Dienst löst
  `192-168-1-10.<id>.<domain>` auf die LAN-IP auf. Der private Schlüssel bleibt in der
  Installation. Test zuerst auf dem Heimserver, umgesetzt nach dem ersten echten Lauf.
- Ein importiertes eigenes Zertifikat ist möglich.
- Eine eigene Stammzertifizierungsstelle nur als Option für vereinseigene Geräte.
- Im Server-Betrieb mit Domain ist die Zeitnahme eine vollständige PWA.

## Konsequenzen

- Ohne Zertifikatsdienst: keine PWA-Installation, kein Wake Lock, keine Kamera.
- Mit Zertifikatsdienst: Handys brauchen Internet für DNS, der Laptop muss vor jedem Lauf zur
  Verlängerung kurz online sein, Router mit DNS-Rebind-Schutz brauchen eine Ausnahme.
- Betrieb eines zentralen Dienstes (Domain, DNS, Ausstellungslimits).

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
