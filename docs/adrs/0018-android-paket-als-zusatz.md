# 0018. Android-Paket der Zeitnahme als Zusatz zur Web-App

Datum: 2026-12-19

## Status

Accepted

## Kontext

Im lokalen Netz läuft die Zeitnahme über einfaches HTTP. Im Browser fehlen dadurch Wake Lock,
Kamera und Offline-Start ([ADR 0007](0007-https-im-lokalen-netz.md)). Ein Android-Paket kann diese
Lücke auch ohne Zertifikatsdienst schließen. Geprüft wurden:

- **Trusted Web Activity:** braucht eine feste HTTPS-Domain, passt nicht zu wechselnden
  LAN-Adressen.
- **Capacitor:** verpackt denselben Web-Code in eine App, die den Server per HTTP anspricht.
- **iOS-App:** braucht das Apple-Entwicklerkonto (99 $ pro Jahr), macOS für den Build und in der
  Regel Apples Prüfung. Eine freie Verteilung wie beim APK gibt es praktisch nicht.

## Entscheidung

- Die Web-App ([ADR 0006](0006-zeitnahme-als-eigene-web-app.md)) bleibt die Basis. Jedes Handy kann
  ohne Installation mitmachen.
- Zusätzlich gibt es ein Android-Paket (APK) mit Capacitor aus demselben Web-Code. Umgesetzt wird
  es nach dem ersten Feldtest.
- Der Server liefert das passende APK selbst aus. Der QR-Code führt auf eine Beitrittsseite, die auf
  Android „Im Browser starten“ und „App installieren“ anbietet.
- Das APK wird in der CI gebaut und signiert und liegt den Server-Paketen bei. Der Server baut oder
  signiert nichts selbst.
- iOS nutzt weiterhin nur die Web-App.
- Ab Stufe 1 vorbereitet: Die Server-Adresse ist in der Zeitnahme-App einstellbar, und App und
  Server gleichen beim Verbinden ihre Protokollversion ab.

## Konsequenzen

- Die Installation vom Laptop braucht keinen Store, und App und Server passen zur selben Version.
- Das Server-Paket wird um die Größe des APK größer.
- Helfer müssen die Installation aus dem Browser einmalig erlauben. Für den Wettkampftag bleibt der
  Browser der schnelle Weg, das APK eignet sich für Handys, die regelmäßig genutzt werden.
- Google weitet die Entwicklerprüfung 2027 weltweit auf Apps außerhalb des Play Store aus. Für eine
  breite Verteilung ist dann ein geprüftes Konto nötig. Die
  einmaligen 25 $ dafür sind eingeplant.
- Der Signaturschlüssel muss dauerhaft gesichert werden. Ohne ihn sind keine Updates über eine
  installierte App möglich.
- Laufender Aufwand für Android- und Capacitor-Updates und Tests auf echten Geräten.
- Der Server muss Anfragen der App von fremdem Ursprung zulassen (CORS), begrenzt auf die App.

Mit einem Prototyp zu prüfen:

- Wake Lock, Kamera und HTTP im LAN in der Capacitor-App
- Download des APK über HTTP in gängigen Android-Browsern
- Installation ohne Internet, auch mit Googles Entwicklerprüfung

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
