# 0014. Server-Betrieb mit Docker und Helm-Chart bei TrueCharts

Datum: 2026-12-18

## Status

Accepted

## Kontext

Neben dem lokalen Betrieb soll die Software auf einem richtigen Server laufen. Der Eigentümer
betreibt einen Kubernetes-Cluster mit Talos und nutzt TrueCharts.

## Entscheidung

- Multi-Arch-Docker-Image (linux/amd64, linux/arm64).
- Helm-Chart auf Basis der TrueCharts-Bibliothek, eingereicht bei TrueCharts (Beitrag dort
  vorher als Entwurf zur Freigabe).
- Ingress mit TLS über cert-manager, PVC, Secrets, Liveness/Readiness, Datenbank-Sicherung per
  CronJob.
- Testphase und erste Präsentation auf dem Heimserver; später ggf. eigener Talos-Cluster bei
  Hetzner. Kein Cloud-Knoten im Heim-Cluster für den Dauerbetrieb.

## Konsequenzen

- Gepflegter Rahmen durch TrueCharts, aber Abhängigkeit von dessen Regeln und Review.
- Klare Trennung zwischen Testbetrieb und späterem Produktivbetrieb.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
