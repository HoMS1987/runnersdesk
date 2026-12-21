# 0022. Website auf dem eigenen Server

Datum: 2026-12-19

## Status

Accepted, ergänzt durch ADR 0031 (Sprachwahl mit eigenem Skript) und ADR 0032 (Website von `dev`)

## Kontext

Unter `runnersdesk.com` soll schon vor der Software eine einfache Platzhalterseite stehen. Später läuft dort auch die
Testinstallation. Zur Wahl standen das statische Hosting von Cloudflare und der eigene Server, ein Kubernetes-Cluster,
dessen Konfiguration in einem öffentlichen Repository liegt.

## Entscheidung

- Die Seite läuft auf dem eigenen Server. Domain, Zertifikat und DNS werden für die Testinstallation ohnehin gebraucht.
- Ihre Dateien liegen in diesem Repository unter `website/`. Der Cluster holt sie sich mit einem Schlüssel, der nur
  dieses Repository lesen darf. Eine Änderung auf `dev` geht ohne weiteren Schritt online (bis 2026-12-21: `main`, siehe ADR 0032).
- Im öffentlichen Cluster-Repository stehen Domain und Adresse dieses Repositorys nur verschlüsselt.
- Der Cloudflare-Proxy ist eingeschaltet, damit die DNS-Einträge nicht auf den Heimanschluss zeigen.
- Die Seite besteht aus einfachen Dateien ohne Skripte, Cookies und fremde Server. Die Schrift Archivo liegt mit ihrer
  Lizenz (SIL Open Font License) dabei.

## Konsequenzen

- Fällt der eigene Server aus, ist auch die Seite nicht erreichbar.
- Alles unter `website/` ist öffentlich, sobald es auf `dev` liegt, auch wenn das Repository privat ist.
- Aus diesem Repository lassen sich im Cluster nur die Dateien der Seite ändern, nichts anderes.
- Neue Dateien müssen in `website/kustomization.yaml` eingetragen werden. Zusammen dürfen sie höchstens 1 MiB groß sein.
- Cloudflare verarbeitet die Zugriffe auf die Seite. Impressum und Datenschutzhinweis sind vor der Nutzung durch
  Vereine zu klären.
