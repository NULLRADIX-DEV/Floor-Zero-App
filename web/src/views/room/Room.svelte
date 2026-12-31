<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { layout } from '../../frame/layout.svelte';
  import { roomOf, rooms } from '../../office/floor/rooms';
  import type { RoomId } from '../../office/floor/shapes';
  import { deskPlace } from '../../office/labels/deskPlace';
  import { officeControls } from '../../office/ui/officeState.svelte';
  import Button from '../../parts/Button.svelte';
  import List from '../../parts/List.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import Row from '../../parts/Row.svelte';

  const chosen = $derived(
    officeControls.place.level === 'room' ? roomOf(officeControls.place.room as RoomId) : null,
  );
  const placeOf = ({ role, team }: { role: string; team: string }) => deskPlace(role, team);
  const everybody = $derived(
    [...live.section('people').values()].sort(
      (one, other) => placeOf(one).order - placeOf(other).order,
    ),
  );
  const peopleIn = (room: RoomId) => everybody.filter((person) => placeOf(person).room === room);
  const members = $derived(chosen ? peopleIn(chosen.id) : []);

  const count = (people: number) =>
    people === 0 ? 'leer' : people === 1 ? '1 Person' : `${people} Personen`;

  function talkToLead(room: RoomId): void {
    const role = room === 'dev' ? 'dev-manager' : 'cto';
    const lead = everybody.find((person) => person.role === role);
    if (lead) officeControls.talk(lead.id);
  }

  $effect(() => {
    const back = () => officeControls.leaveRoom();
    layout.detail('sheet', chosen ? { title: chosen.title, back } : null);
  });
</script>

{#if !chosen}
  <List items={rooms} key={({ id }) => id} label="Räume">
    {#snippet row(room)}
      <Row
        columns="minmax(0, 1fr) auto"
        onclick={() => officeControls.go({ level: 'room', room: room.id })}
      >
        <span>{room.title}</span>
        <span class="caption">{count(peopleIn(room.id).length)}</span>
      </Row>
    {/snippet}
  </List>
{:else if members.length}
  <p class="caption">{count(members.length)}</p>
  <List items={members} key={({ id }) => id} label="Personen">
    {#snippet row(person)}
      <Row columns="minmax(0, 1fr) auto" onclick={() => officeControls.talk(person.id)}>
        <span>{person.name}</span>
        <span class="caption">{person.title}</span>
        <span class="caption doing">{person.doing}</span>
      </Row>
    {/snippet}
  </List>
  <div class="team">
    <Button tone="strong" onclick={() => talkToLead(chosen.id)}>Nachricht an das Team</Button>
  </div>
{:else}
  <Nothing
    text={chosen.id === 'freelance'
      ? 'Plätze für Leute auf Zeit, gerade leer.'
      : 'Gerade niemand hier.'}
  />
{/if}

<style>
  p {
    padding-bottom: var(--space-12);
  }

  .doing {
    grid-column: 1 / -1;
  }

  .team {
    display: grid;
    padding-top: var(--space-16);
  }
</style>
