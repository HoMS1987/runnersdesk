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

Ergänzt am 24.12.2026 **[E]**: Das Chart entsteht zuerst im privaten Repository von RunnersDesk unter `charts/runnersdesk` und wird auf dem Cluster des Eigentümers erprobt. Der Beitrag bei TrueCharts folgt später, dort zuerst im Bereich `incubator`.

Ergänzt am 24.12.2026: Hinter dem Ingress erfährt der Server das ursprüngliche Protokoll und die Adresse des Aufrufers nur aus den Kopfzeilen `X-Forwarded-Proto` und `X-Forwarded-For`. Das Chart schaltet das Auswerten mit `ASPNETCORE_FORWARDEDHEADERS_ENABLED` ein. Der Server glaubt dann jedem Absender, deshalb darf sein Port nur über den Ingress erreichbar sein. Bei der lokalen Installation bleibt es aus.

Geändert am 24.12.2026 **[E]**: Den CronJob gibt es nicht. Der Betreiber sichert PostgreSQL selbst, zum Beispiel mit den geplanten Sicherungen, die die Bibliothek `common` mitbringt ([ADR 0041](0041-sicherung-als-gepruefte-kopie.md)).

## Konsequenzen

- Gepflegter Rahmen durch TrueCharts, aber Abhängigkeit von dessen Regeln und Review.
- Klare Trennung zwischen Testbetrieb und späterem Produktivbetrieb.
- Noch offen: Die Bibliothek `common` nennt in ihrer `Chart.yaml` die Lizenz `BUSL-1.1`, das Repository von TrueCharts steht aber unter AGPL-3.0. Die Bibliothek hatte dort bis zum 09.10.2025 eine eigene Lizenzdatei mit BUSL-1.1, die bei einem Aufräumen gelöscht wurde. Ob die Angabe nur übrig geblieben ist, ist nicht geklärt. BUSL ist keine OSI-Lizenz ([ADR 0012](0012-lizenzen-und-code-signatur.md)). Das ist vor einer Veröffentlichung des Charts mit TrueCharts zu klären.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
