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
  es nach den ersten Tests mit Vereinen, dann mit möglichst hoher Priorität **[E]**, 2026-12-21. Für die ersten
  Tests reicht die Web-App im Browser.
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

Der Handtest des Durchstichs am 2026-12-21 bestätigt die Lücke: Ohne sichere Verbindung gibt es im Browser
keinen Offline-Start und keinen dauerhaften Speicher, auf Android ohne Browser-Flag genauso wie auf dem iPhone.
Getippte Zeiten kommen trotzdem an, solange die Seite offen bleibt
([tech-analyse 3.5](../tech-analyse.md#35-offline-puffer-synchronisation-konflikte)).

Mit einem Prototyp zu prüfen:

- Wake Lock, Kamera und HTTP im LAN in der Capacitor-App
- Download des APK über HTTP in gängigen Android-Browsern
- Installation ohne Internet, auch mit Googles Entwicklerprüfung

Am 2026-12-21 hat der Eigentümer einen ersten Prototyp vorgezogen **[E]**: dieselbe Zeitnahme als Capacitor-App,
Server-Adresse in der App einstellbar, HTTP im LAN, APK mit Testsignatur aus der CI. Wake Lock, Kamera und die
Auslieferung über den Laptop folgen später ([Spec](../specs/2026-12-21-android-prototyp-design.md)).

Dauerhafter Signaturschlüssel **[E]**, 2026-12-21: Der Eigentümer erzeugt ihn selbst (PKCS12, Alias `runnersdesk`) und
bewahrt ihn in seinem KeePass-Container auf, dazu eine Kopie außerhalb davon. Die CI bekommt ihn nur als Geheimnis
(`ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`) und signiert damit das APK. Fehlen die Geheimnisse, baut sie
ein Debug-APK.

Paketname und Name der App **[E]**, 2026-12-21: Die App heißt `com.runnersdesk` und auf dem Handy „RunnersDesk“, nicht
`com.runnersdesk.timing` und „RunnersDesk Zeitnahme“. Später können Funktionen über die Zeitnahme hinaus dazukommen.
Der Paketname lässt sich nach der Registrierung bei Google nicht mehr ändern, der angezeigte Name jederzeit.

Entwicklerprüfung bei Google, Stand 2026-12-22: Der Eigentümer ist als Privatperson für die vollständige Verteilung
verifiziert, `com.runnersdesk` ist mit dem Fingerabdruck des dauerhaften Schlüssels registriert. Einen Nachweis per
hochgeladenem APK verlangte die Console nicht. Jedes mit diesem Schlüssel signierte APK gilt damit als App eines
verifizierten Entwicklers.

Auslieferung über den Server **[E]**, 2026-12-25: Der Server stellt das APK immer selbst bereit, auf dem Laptop genauso wie auf einem Server. Es gehört also in die Pakete, in den Installer und in das Container-Image. Für die Pakete und das Image ist das gebaut:

- Die CI legt das signierte APK als `app/android/RunnersDesk.apk` hinein. Ohne Signaturschlüssel, etwa in einem Fork, ist es das Debug-APK. Ein Release bricht ab, wenn es nicht genau das signierte ist.
- `GET /api/android-app` gibt die Datei an jeden heraus, denn ein Handy holt sie vor dem Beitreten. Unter `/t/` würde der Service Worker antworten. Einem Server ohne APK, etwa beim Entwickeln, fehlt die Schaltfläche „App installieren“.
- Der QR-Code öffnet auf Android wie bisher die Zeitnahme, sie tritt sofort bei. Darüber liegt die Wahl „Im Browser starten“, „App installieren“ oder „In der App öffnen“ **[V]**. Sie erscheint nur beim Öffnen der Seite. Sie bleibt weg, wenn in diesem Tab schon Zeiten genommen wurden, und schließt sich, sobald sich herausstellt, dass Zeiten auf die Übertragung warten.
- Nach der Installation führt der Weg über dieselbe Seite in die App, weil eine frisch installierte App weder Server noch Code kennt. Android schließt Seiten im Hintergrund oft. Der Code bleibt deshalb im Speicher des Tabs, bis der Tab geschlossen wird.

Offen sind die Handtests APP-12 bis APP-15 ([Android-App](../handtests/android-app.md)): Download über HTTP, Warnungen des Browsers und Installation ohne Internet.

Bildschirm wach halten ist in der App erledigt (seit 2026-12-21, Handtest bestanden): Er bleibt an, solange die App im
Vordergrund ist. Die Kamera ist weiter offen.

WLAN ohne Internet, 2026-12-22: Mit eingeschalteten mobilen Daten verlor die App den Laptop nach kurzer Zeit. Sie bindet
sich deshalb an das WLAN, solange die IP-Adresse des Servers darin liegt. Auf dem Testhandy hält
die Verbindung damit auch nach 5 Minuten und nach einem WLAN-Wechsel (Abnahme 2026-12-23)
([Befund](../https-im-lokalen-netz.md#wlan-ohne-internet)).

Erlaubnis für das lokale Netz **[E]**, 2026-12-23: Ab Android 17 brauchen Apps wie diese `ACCESS_LOCAL_NETWORK`
([Android-Doku](https://developer.android.com/privacy-and-security/local-network-permission)). Die App erklärt den Grund
und fragt nur, wenn das Handy Android 17 oder neuer hat, der Server im lokalen Netz liegt und die Erlaubnis fehlt. Die
Alternative, sich als App für Android 16 auszugeben, käme ohne Nachfrage aus, verschiebt das Problem aber nur. Der Test
auf einem Handy mit Android 17 steht aus.

Protokollversion, umgesetzt am 29.12.2026: Handy und Server tragen je eine ganze Zahl, zurzeit 1. Das Handy nennt sie beim Beitreten und in jeder Sendung, der Server in jeder Antwort darauf.

- Passen die Zahlen nicht, antwortet der Server mit 409 und seiner Zahl und speichert nichts. Das Handy nimmt weiter Zeiten, behält sie und den Code vom Beitreten und versucht es weiter, bis die Versionen passen.
- Unter dem großen Knopf steht dann, was zu tun ist: in der App entweder die neue App über den QR-Code holen oder RunnersDesk am Laptop aktualisieren, im Browser die Seite neu laden. Ist der Server nicht erreichbar, verschwindet der Hinweis, denn dann ließe sich die Seite nicht neu laden.
- Wer keine Zahl nennt, gilt als Version 1. Das sind alle Apps, Seiten und Server von vor dieser Änderung.
- Die Zahl steigt nur, wenn die andere Seite etwas falsch verstehen würde, nicht mit jeder Version und nicht bei einem neuen Feld, das fehlen darf.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
