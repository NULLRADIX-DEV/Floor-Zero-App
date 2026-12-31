export const nothing = (): void => {};

export const ago = (minutes: number): string =>
  new Date(Date.now() - minutes * 60_000).toISOString();

export const longWord = 'Rechtsschutzversicherungsgesellschaften';
export const longSentence =
  'Die Verbindungseinstellungen der Datenbank für alle angeschlossenen Geräte übernehmen';

export const kinds = [
  { value: 'all', text: 'Alles' },
  { value: 'messages', text: 'Nachrichten' },
  { value: 'work', text: 'Arbeit' },
  { value: 'archive', text: 'Archiv' },
  { value: 'decisions', text: 'Entscheidungen' },
];

export const projects = [
  { value: 'shop', text: 'acme/shop' },
  { value: 'docs', text: 'acme/docs' },
];

export const people = [
  { name: 'Helena', minutes: 0 },
  { name: 'Kai', minutes: 24 * 60 },
  { name: 'Mira', minutes: 3 * 24 * 60 },
  { name: 'Timo', minutes: -24 * 60 },
];

export const orders = [
  { id: 'sum', title: 'Summe einer CSV-Spalte ausgeben', person: 'Kai', state: 'in Prüfung' },
  { id: 'empty', title: 'Leere Zeilen überspringen', person: 'Mira', state: 'läuft' },
  { id: 'long', title: longSentence, person: 'Timo', state: 'geparkt, das Konto ist voll' },
];

export const recentSteps = () => [
  { id: 1, at: ago(2), person: 'Kai', text: 'Ändert summe.cs', detail: 'var sum = rows.Sum();' },
  {
    id: 2,
    at: ago(24 * 60),
    person: 'Helena',
    text: `An Paul: ${longSentence}`,
    detail: longSentence,
  },
  { id: 3, at: ago(4 * 24 * 60), person: 'Timo', text: longWord.repeat(4), detail: longWord },
];

export const answer = `# Summe steht

Die Spalte **Betrag** wird jetzt *richtig* gelesen, siehe \`summe.cs\` und [die Seite](https://example.org).

## Geändert

1. Trennzeichen ist das Semikolon
2. Leere Zeilen zählen nicht
   - auch am Ende der Datei

> Nimm Semikolon statt Komma.

| Datei | Zeilen | Bemerkung |
|---|---:|---|
| summe.cs | 12 | liest jede Zeile genau einmal und rechnet danach |
| summe.csv | 3 | Beispiel |

\`\`\`cs
var sum = File.ReadLines("summe.csv").Skip(1).Select(line => line.Split(';')).Sum(cells => decimal.Parse(cells[1]));
Console.WriteLine(sum);
\`\`\`

---

![Skizze der Ausgabe](https://example.org/skizze.png)`;

export const hostile = `<img src=x onerror=alert(1)> <script>alert(1)</script>

[Klick](javascript:alert(1)) und ${longWord.repeat(5)}`;
