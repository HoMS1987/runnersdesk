# Was unabhängig von den Vereinen feststeht

Stand: 30.12.2026. Grundlage sind Regelwerke der Verbände, Gesetze und öffentliche Ausschreibungen. Die Vereine haben noch nicht geantwortet. Der Eigentümer hat am 30.12.2026 die Schritte 1 bis 3 der vorgeschlagenen Reihenfolge freigegeben und danach die Regel aufgehoben, dass alles Weitere auf die Vereine wartet.

## Auf einen Blick

- 29 der 113 Anforderungen stehen fest: Regelwerke, Gesetze oder die allgemeine Praxis geben sie vor. Die Vereine beeinflussen dort höchstens die Bedienung.
- Bei weiteren 15 steht der Kern fest, aber eine Einzelheit kommt vom Verein, z. B. die Höhe der Startgebühr oder die Aufbewahrungsfrist.
- 38 hängen wirklich von den Antworten ab, vor allem der Ablauf am Ziel, die Kasse und der Cup.
- 31 betreffen Technik, Anmeldung und Betrieb. Über sie entscheidet der Eigentümer, nicht der Verein.
- Die Deutsche Leichtathletik-Ordnung schreibt vor, was in einem Ergebnisprotokoll steht. Daraus ergeben sich die Pflichtangaben fast von selbst.
- Bei Läufern ohne Verein verlangt sie den Wohnort. Er steht deshalb seit dem 30.12.2026 als freiwillige Angabe in A-06 **[E]**.
- Weitere Altersklassen sind geklärt für die Schweiz und internationale Masters-Wettkämpfe. Für viele Läufe in Polen passt eine neutrale Vorlage mit Zehn-Jahres-Klassen.

## Was die Regelwerke vorgeben

| Thema | Vorgabe | Quelle | Betrifft |
|---|---|---|---|
| Inhalt der Ergebnisliste | Ort und Datum auf jeder Seite, Disziplin, Altersklasse, Uhrzeit, Name, Vorname, Geburtsjahr, Verein, Leistung | DLO, Anhang 2, Nr. 6.2 | A-06, A-10, A-60 |
| Läufer ohne Verein | werden bei Volksläufen mit ihrem Wohnsitz gekennzeichnet | DLO, Anhang 2, Nr. 6.2.3 | A-06 |
| Listenarten | neben dem Gesamtergebnis auch getrennt nach Altersklasse und Geschlecht | DLO, Anhang 2, Nr. 6.3 | A-61 |
| Altersklasse | richtet sich nach dem Geburtsjahr | DLO § 3 | A-20, A-21 |
| Nicht im Ziel | DNS (nicht angetreten), DNF (aufgegeben), DQ (disqualifiziert) | World Athletics, Competition Rules, Regel 25 | A-57 |
| Runden und Plätze | siehe [ADR 0037](adrs/0037-zeiten-runden-und-plaetze.md), schon als Berechnung umgesetzt | IWR TR18, TR19 | A-110, A-111 |
| Auskunft und Löschung | jede Person kann beides verlangen | Art. 15 und 17 DSGVO | A-87, A-88 |

Die DLO gilt für angemeldete Läufe. Ob die Vereine ihre Läufe anmelden, fragt Frage 18. Auch wer das nicht tut, erwartet vermutlich eine Liste in dieser Form **[Einschätzung]**.

## Sortierung aller Anforderungen

| Gruppe | Anforderungen |
|---|---|
| **Steht fest** (29) | A-01, A-02, A-03, A-04, A-06, A-07, A-08, A-09, A-10, A-11, A-16, A-18, A-20, A-21, A-22, A-23, A-25, A-30, A-37, A-57, A-60, A-61, A-63, A-66, A-69, A-87, A-88, A-97, A-111 |
| **Kern steht fest, Einzelheit vom Verein** (15) | A-05 (Frist), A-12 (Gebühren), A-13 (Stundenlauf), A-15 (Nummernbereiche), A-31 (Ablauf der Nachmeldung), A-34 (Wortlaut), A-36 (Nummernvorrat), A-54 (Dateien), A-62 (Spalten), A-64 (Vorlage), A-65 (wer eine Urkunde bekommt), A-86 (Fristen), A-89 (Text), A-110 (Rundung), A-124 (Felder) |
| **Hängt vom Verein ab** (38) | A-14, A-17, A-19, A-24, A-32, A-33, A-35, A-38, A-44, A-45, A-48, A-49, A-50, A-51, A-52, A-55, A-56, A-58, A-68, A-70, A-71, A-72, A-73, A-74, A-75, A-76, A-85, A-93, A-100, A-101, A-102, A-103, A-104, A-105, A-106, A-107, A-108, A-109 |
| **Technik, Anmeldung, Betrieb** (31) | A-40, A-41, A-42, A-43, A-46, A-47, A-53, A-67, A-80, A-81, A-82, A-83, A-84, A-90, A-91, A-92, A-94, A-95, A-96, A-112, A-113, A-114, A-115, A-116, A-117, A-118, A-119, A-120, A-121, A-122, A-123 |

Die Zuordnung ist eine eigene Bewertung **[Einschätzung]**.

## Reihenfolge

Schritt 1 bis 3 sind freigegeben **[E]**, 30.12.2026, und umgesetzt ([Datenmodell](specs/2026-12-30-datenmodell-design.md)). Am selben Tag hat der Eigentümer auch die Regel aufgehoben, dass Seiten auf die Rückmeldung der Vereine warten: Gebaut wird zuerst, was am wenigsten davon abhängt **[E]**.

1. **Altersklassen (A-22, A-23):** weitere Vorlagen und Höchststrecken für die Jugend als reine Daten. Einzelheiten in der [technischen Analyse](tech-analyse.md), Abschnitt 4.
2. **Datenmodell ohne Seiten:** Verein und Team, Läufer, Veranstaltung, Wettbewerb, Meldung mit Startnummer und Status. Personendaten verschlüsselt, alle Tabellen mit Zuordnung zum Verein.
3. **Verbinden, was es schon gibt:** eingelesene Datei → Meldungen → Zeiten → Plätze und Altersklassen → Ergebnisliste und Urkunden als PDF.
4. **Seiten der Oberfläche** danach, zuerst für den ersten Testlauf: Veranstaltung anlegen, Dateien einlesen, Ergebnisliste und Urkunden holen. Beim Ablauf am Lauftag zählt die Rückmeldung der Vereine am meisten, er kommt deshalb später. Stand und Entscheidungen: [Entwurf zu den Seiten](specs/2026-12-30-seiten-testlauf-design.md).

Schritt 1 bis 3 entsprechen dem ersten Testlauf aus dem Vereinsdokument: Die Zeitnahme bleibt wie gewohnt, die Software übernimmt Meldungen, Auswertung und Ergebnisliste. Kommt vom Verein ein Zusatzwunsch, ist das meist ein weiteres Feld. Solange keine echten Daten gespeichert sind, lässt sich das Datenmodell ohne Risiko ändern.

Ob jemand Preise in der Gesamt- und in der Altersklassenwertung bekommen kann, regelt jeder Verein selbst. Weder die DLO noch die Schweizer Wettkampfordnung sagt dazu etwas. Eine Anforderung wird daraus nicht **[E]**, 30.12.2026.

## Quellen

- [Deutsche Leichtathletik-Ordnung, Stand 25.07.2026](https://www.leichtathletik.de/fileadmin/user_upload/006_Wir-im-DLV/03_Struktur/DLV_Satzung_Ordnungen/Deutsche_Leichtathletik-Ordnung.pdf), Seiten 4, 13, 17, 32 und 41
- [World Athletics Competition Rules, Fassung vom 09.09.2025](https://www.swiss-athletics.ch/fileadmin/user_upload/www.swiss-athletics.ch/wettkaempfe/Wettkampfsupport/Reglemente_und_Unterlagen/Internationale_Reglemente/World_Athletics_Competition_Rules_e__09.09.2025_.pdf)
- [Art. 15 DSGVO](https://dsgvo-gesetz.de/art-15-dsgvo/), [Art. 17 DSGVO](https://dsgvo-gesetz.de/art-17-dsgvo/)
