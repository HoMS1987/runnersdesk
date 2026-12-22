# 0032. Arbeit über dev, main nur für Releases

Datum: 2026-12-21

## Status

Accepted, ergänzt durch [ADR 0034](0034-releases-aus-main-per-ci.md): Pre-Releases entstehen auch auf `dev`, und `main` wird per Fast-Forward auf `dev` nachgezogen.

## Kontext

Bisher lagen Code auf `dev`, Dokumente und Website auf `main` ([ADR 0022](0022-website-auf-dem-eigenen-server.md)).
Beim Zeitnahme-Durchstich entstanden Spec, Plan und ADRs auf dem Feature-Branch und kamen mit dem Code nach `dev`,
während Website und andere Dokumente direkt auf `main` landeten. Die beiden Zweige liefen auseinander, und die
Dokumente lagen verteilt auf beiden.

## Entscheidung

- Alle Änderungen, ob Code, Dokumente oder Website, entstehen auf einem Branch und kommen per Pull Request nach
  `dev` **[E]**, 2026-12-21.
- `main` bekommt nur fertige Releases ([ADR 0023](0023-semantische-versionierung.md)).
- Die Website geht von `dev` aus online. Der Cluster holt `website/` aus `dev` statt aus `main`.

## Konsequenzen

- Es gibt nur noch eine Stelle, an der gearbeitet wird. `main` und `dev` laufen nicht mehr auseinander, `dev` ist
  höchstens voraus.
- Auch eine kleine Änderung an Dokumenten oder Website braucht einen Branch und einen Pull Request.
- Alles unter `website/` ist öffentlich, sobald es auf `dev` liegt. Ein Pull Request mit Website-Änderungen ist also
  zugleich die Freigabe zur Veröffentlichung.
- Bis zum ersten Release enthält `main` den Stand vom 2026-12-21 und keinen Code.
