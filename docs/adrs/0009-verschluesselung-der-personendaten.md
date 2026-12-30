# 0009. Verschlüsselung der Personendaten mit dem Vereinsschlüssel

Datum: 2026-12-18

## Status

Accepted

## Kontext

Personendaten sollen ohne Vereinspasswort nicht lesbar sein, auch nicht für den Betreiber eines
Servers. Der Server muss mit den Daten rechnen (Listen, PDFs, Altersklassen). Verglichen wurden:
ganze Datenbank verschlüsseln, Felder in der Anwendung verschlüsseln, Ende-zu-Ende im Browser.

## Entscheidung

- Name, vollständiges Geburtsdatum, E-Mail, Adresse und Telefon werden in der Anwendung
  verschlüsselt, bevor sie in die Datenbank gehen; gleich für SQLite und PostgreSQL.
  Seit dem 30.12.2026 gehören auch Wohnort, Nationalität und der Grund für einen Status dazu ([ADR 0050](0050-meldung-mit-kopie-name-nur-beim-laeufer.md)).
- Lesbar bleiben Startnummern, Zeiten, Geburtsjahr, Altersklasse, Geschlecht und Verein/Team.
- Pro Verein ein zufälliger Datenschlüssel, je Benutzer mit einem aus dem Passwort abgeleiteten
  Schlüssel (Argon2id) verschlüsselt gespeichert. Wiederherstellungsschlüssel zum Ausdrucken.
- Der Datenschlüssel liegt nur im Speicher, solange ein Vereinsbenutzer angemeldet ist oder eine
  Veranstaltung als „läuft gerade“ markiert ist.
- Keine Verschlüsselung der ganzen Datenbankdatei; lokal liegt das beim Eigentümer des Rechners.
- Keine Ende-zu-Ende-Verschlüsselung im Browser.

## Konsequenzen

- Datenbank, Sicherungen und ruhende Installationen enthalten keine lesbaren Namen und
  Kontaktdaten. Die lesbaren Angaben (z. B. Jahrgang, Verein, Zeit) bleiben personenbezogen, siehe
  [ADR 0019](0019-einfaches-loeschkonzept.md) (klargestellt am 2026-12-19).
- Während einer aktiven Sitzung könnte ein Betreiber mit Root-Rechten technisch mitlesen;
  nach außen wird das ehrlich so beschrieben.
- Passwort und Wiederherstellungsschlüssel verloren heißt Personendaten verloren.
- Namenssuche erfolgt nach dem Entschlüsseln im Speicher; bei den erwarteten Datenmengen
  ausreichend.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
