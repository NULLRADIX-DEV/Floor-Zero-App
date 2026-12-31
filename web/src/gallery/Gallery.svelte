<script lang="ts">
  import '../look/base.css';
  import Ask from '../parts/Ask.svelte';
  import Button from '../parts/Button.svelte';
  import Card from '../parts/Card.svelte';
  import Check from '../parts/Check.svelte';
  import Chips from '../parts/Chips.svelte';
  import Copy from '../parts/Copy.svelte';
  import Field from '../parts/Field.svelte';
  import List from '../parts/List.svelte';
  import ListField from '../parts/ListField.svelte';
  import Markdown from '../parts/Markdown.svelte';
  import Menu from '../parts/Menu.svelte';
  import Meter from '../parts/Meter.svelte';
  import Row from '../parts/Row.svelte';
  import Say from '../parts/Say.svelte';
  import SecretField from '../parts/SecretField.svelte';
  import Sheet from '../parts/Sheet.svelte';
  import SignButton from '../parts/SignButton.svelte';
  import Swap from '../parts/Swap.svelte';
  import Switch from '../parts/Switch.svelte';
  import When from '../parts/When.svelte';
  import {
    answer,
    ago,
    hostile,
    kinds,
    longSentence,
    longWord,
    nothing,
    orders,
    people,
    projects,
    recentSteps,
  } from './samples';

  const steps = recentSteps();

  let name = $state('Ada');
  let search = $state('');
  let reason = $state('Der zweite Schritt fehlt.\nBitte auch leere Zeilen zählen.');
  let folders = $state(['C:\\work', 'work', 'C:\\work\\shop']);
  let noFolders = $state<string[]>([]);
  let secret = $state<string | null>(null);
  let missing = $state<string | null>(null);
  let plan = $state(true);
  let own = $state(false);
  let motion = $state(true);
  let detail = $state(false);
  let kind = $state('all');
  let chosen = $state(['shop']);
  let done = $state<string[]>(['sum']);
  let open = $state(false);
  let wide = $state(false);
  let part = $state(0.72);
  let asking = $state(false);
  let stopping = $state(false);

  const sorted = $derived(
    orders.toSorted((one, other) => +done.includes(one.id) - +done.includes(other.id)),
  );
  const tick = (id: string, checked: boolean) => {
    done = checked ? [...done, id] : done.filter((other) => other !== id);
  };
</script>

<div class="shade"></div>
<main>
  <h1>Bausteine</h1>

  <section id="button">
    <h2>Button</h2>
    <div class="line">
      <Button tone="strong">Senden</Button>
      <Button>Ansehen</Button>
      <Button tone="plain">Alle Themen</Button>
      <SignButton sign="close" label="Schließen" />
    </div>
    <div class="line">
      <Button tone="strong" busy>Speichern</Button>
      <Button busy>Prüfen</Button>
      <Button tone="plain" busy>Laden</Button>
    </div>
    <div class="line">
      <Button tone="strong" disabled>Freigeben</Button>
      <Button disabled>Prüfen</Button>
      <Button tone="plain" disabled>Laden</Button>
      <SignButton sign="close" label="Gesperrt" disabled />
    </div>
    <div class="line">
      <Button busy={stopping} onclick={() => (stopping = true)}>
        <Swap texts={['Anhalten', 'Hält an']} shown={stopping ? 1 : 0} />
      </Button>
      <Button tone="plain" onclick={() => (stopping = false)}>Zurücksetzen</Button>
    </div>
    <div class="line">
      <Button tone="strong">{longSentence}</Button>
      <Button>{longWord}</Button>
    </div>
  </section>

  <section id="field">
    <h2>Field</h2>
    <Field label="Name" bind:value={name} hint="So steht er in den Änderungen." />
    <Field
      label="Ordner"
      value="work"
      problem="Bitte einen vollständigen Pfad angeben, zum Beispiel C:\work."
    />
    <Field label="Suche" hideLabel type="search" placeholder="Suchen" bind:value={search} />
    <Field label="Grund" grows bind:value={reason} />
    <Field label="Gesperrt" value="db.example.org" disabled />
    <Field label={longSentence} value={longWord} hint={longSentence} />
  </section>

  <section id="list-field">
    <h2>ListField</h2>
    <ListField
      label="Projektordner"
      hint="Darin sucht Floor Zero deine Projekte."
      problem={[{ entry: 1, text: 'Bitte einen vollständigen Pfad angeben.' }]}
      bind:value={folders}
    />
    <ListField
      label="Sperrwörter"
      add="Wort hinzufügen"
      problem="Bitte bestätige die Liste."
      bind:value={noFolders}
    />
  </section>

  <section id="secret-field">
    <h2>SecretField</h2>
    <SecretField label="Passwort" isSet bind:value={secret} />
    <SecretField
      label="API-Schlüssel"
      isSet={false}
      hint="Nur zum Fertigmachen und Sichern."
      bind:value={missing}
    />
    <SecretField
      label="Falsches Passwort"
      isSet
      value=""
      problem="Der Server nimmt das Passwort nicht an."
    />
  </section>

  <section id="check">
    <h2>Check und Switch</h2>
    <Check label="Erst planen" bind:checked={plan} />
    <Check label="Mit Semikolon trennen" hint="Wie in den anderen Dateien." bind:checked={own} />
    <Check label="Gesperrt" checked disabled />
    <Check label={longSentence} checked problem="Nicht gespeichert. Versuch es noch einmal." />
    <Switch label="Bewegung" bind:checked={motion} />
    <Switch label="Auch Einzelheiten" bind:checked={detail} />
    <Switch
      label="Nach jeder Übernahme von selbst ausliefern"
      hint="Dafür braucht das Projekt einen Ablauf."
      checked={false}
      disabled
    />
  </section>

  <section id="chips">
    <h2>Chips</h2>
    <Chips label="Art" hideLabel options={kinds} bind:chosen={kind} />
    <Chips label="Projekte" options={projects} bind:chosen />
    <Chips
      label={longSentence}
      options={[{ value: 'long', text: longWord + longWord }]}
      chosen={['long']}
    />
  </section>

  <section id="menu">
    <h2>Menu</h2>
    <div class="line">
      <Menu
        label="Mehr zu Summe einer Spalte"
        entries={[
          { text: 'Dringend', onclick: nothing },
          { text: 'Gerade nicht möglich', disabled: true, onclick: nothing },
          { text: 'Auftrag beenden', onclick: () => (asking = true) },
        ]}
      />
      <Menu
        label="Ansichten"
        entries={[
          { text: 'Chats', note: '1', onclick: nothing },
          { text: 'To-dos', note: '12', onclick: nothing },
          { text: longWord, note: '3', onclick: nothing },
        ]}
      >
        Ansichten
      </Menu>
    </div>
  </section>

  <section id="ask">
    <h2>Ask</h2>
    <div class="line"><Button onclick={() => (asking = true)}>Auftrag beenden</Button></div>
    <Ask
      bind:open={asking}
      title="Auftrag beenden?"
      text="Kai hört sofort auf. Was bis jetzt fertig ist, bleibt gesichert."
      action="Auftrag beenden"
      cancel="Weiterlaufen lassen"
      onyes={nothing}
    />
  </section>

  <section id="list" class="wide">
    <h2>List und Row</h2>
    <List items={steps} key={({ id }) => id} label="Protokoll">
      {#snippet row({ at, person, text, detail })}
        <Row columns="100px 100px minmax(0, 1fr)" stacks>
          <span class="soft"><When {at} /></span>
          <span>{person}</span>
          <span class="soft">{text}</span>
          {#snippet folded()}<pre>{detail}</pre>{/snippet}
        </Row>
      {/snippet}
    </List>
  </section>

  <section id="todos">
    <h2>Row mit Haken</h2>
    <List items={sorted} key={({ id }) => id} label="To-dos">
      {#snippet row({ id, title, person, state })}
        <Row columns="auto minmax(0, 1fr) auto" label={title} onclick={nothing}>
          <Check
            label="{title} abhaken"
            hideLabel
            bind:checked={() => done.includes(id), (checked) => tick(id, checked)}
          />
          <span>{title}<small>{person}, {state}</small></span>
          <Menu label="Mehr zu {title}" entries={[{ text: 'Dringend', onclick: nothing }]} />
        </Row>
      {/snippet}
    </List>
    <Row columns="auto minmax(0, 1fr)" bind:open>
      <span>Regeln und Vorlieben</span>
      {#snippet folded()}<p class="soft">Vor dem Löschen immer fragen.</p>{/snippet}
    </Row>
    <Row columns="minmax(0, 1fr) auto">
      <span>git push</span><Button tone="plain">Entziehen</Button>
    </Row>
  </section>

  <section id="card">
    <h2>Card</h2>
    <Card tone="mine">Nimm Semikolon statt Komma.</Card>
    <Card tone="other">Verstanden, bin in zehn Minuten so weit.</Card>
    <Card tone="mine"><Markdown text={answer} /></Card>
    <Card tone="mine">{longWord}{longWord}</Card>
    <Card tone="asks">
      <p>Kai will den Ordner <code>out</code> löschen.</p>
      <pre>Remove-Item C:\work\shop\out -Recurse</pre>
      <div class="line">
        <Button tone="strong">Einmal erlauben</Button><Button>Ablehnen</Button>
      </div>
    </Card>
  </section>

  <section id="markdown">
    <h2>Markdown</h2>
    <Markdown text={answer} />
    <Markdown text={hostile} />
  </section>

  <section id="meter">
    <h2>Meter</h2>
    <Meter label="5 Stunden" value={part} />
    <Meter label="Woche" value={0} />
    <Meter label="Voll" value={1} />
    <Meter label="Noch nichts" value={null} />
    <Meter label={longSentence} value={null} />
    <div class="line">
      <Button onclick={() => (part = part > 0.5 ? 0.18 : 0.72)}>Neu messen</Button>
    </div>
  </section>

  <section id="when">
    <h2>When</h2>
    {#each people as { name: who, minutes } (who)}
      <p>{who} <span class="soft"><When at={ago(minutes)} /></span></p>
    {/each}
  </section>

  <section id="say">
    <h2>Say</h2>
    <Say kind="empty" text="Nichts offen. Schreib Helena, was als Nächstes ansteht." />
    <Say
      kind="empty"
      text="Dazu gibt es nichts."
      action={{ text: 'Filter zurücksetzen', onclick: nothing }}
    />
    <Say
      kind="trouble"
      text="Der Verlauf ließ sich nicht laden."
      action={{ text: 'Noch einmal laden', onclick: nothing }}
    />
    <Say kind="trouble" text={longWord + longWord} />
  </section>

  <section id="copy">
    <h2>Copy</h2>
    <Copy text="claude /login" />
    <Copy text="$env:EXAMPLE_FOLDER = 'C:\work\accounts\konto-1'; claude /login" />
  </section>

  <section id="sheet" class="wide">
    <h2>Sheet</h2>
    <div class="sheet">
      <Sheet
        title={wide ? 'acme/shop' : 'Projekte'}
        width={wide ? 'wide' : 'narrow'}
        back={wide ? { text: 'Alle Projekte', onclick: () => (wide = false) } : undefined}
        onclose={nothing}
      >
        {#each projects as { value, text } (value)}
          <Row columns="minmax(0, 1fr) auto" onclick={() => (wide = !wide)}>
            <span>{text}</span><span class="soft">2 offen</span>
          </Row>
        {/each}
        <p class="soft">{longSentence} {longSentence} {longSentence}</p>
      </Sheet>
    </div>
    <div class="sheet">
      <Sheet title={longWord} back={{ text: longSentence, onclick: nothing }} onclose={nothing}>
        <Say kind="empty" text="Hier steht noch nichts." />
      </Sheet>
    </div>
  </section>
</main>

<style>
  main {
    display: grid;
    position: relative;
    z-index: var(--layer-shade);
    grid-template-columns: repeat(auto-fill, minmax(min(var(--sheet), 100%), 1fr));
    align-items: start;
    gap: calc(var(--space-24) * 2) var(--space-24);
    height: 100%;
    padding: var(--space-24) var(--margin);
    overflow: auto;
  }

  h1 {
    grid-column: 1 / -1;
    font-size: var(--text-30);
  }

  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
  }

  .wide {
    container-type: inline-size;
  }

  .line {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
  }

  .soft,
  small {
    color: var(--soft);
  }

  small {
    display: block;
    font-size: var(--text-12);
  }

  pre {
    white-space: pre-wrap;
  }

  #card > :global(.asks) {
    display: grid;
    gap: var(--space-12);
  }

  .sheet {
    height: var(--dock);
  }

  @media (min-width: 1180px) {
    .wide {
      grid-column: span 2;
    }
  }
</style>
