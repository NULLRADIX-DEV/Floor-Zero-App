import '../src/look/base.css';
import { setMotion } from '../src/motion/timing';
import type { Display } from '../src/office/loop';
import { openOffice, type OpenOffice } from '../src/office/mount';
import type { Place, ViewId } from '../src/office/office';
import { ceoId } from '../src/office/state';
import { Life } from './life';

// The running office with 30 invented people: /live.html?view=dots&manual
declare global {
  interface Window {
    live: {
      office: OpenOffice;
      place: Place;
      change(): void;
      tell(): void;
      tick?(milliseconds: number): void;
    };
  }
}

const asked = new URLSearchParams(location.search);

// frames only when somebody asks, for strips of pictures
function byHand() {
  let time = 0;
  let due: ((time: number) => void) | null = null;
  const display: Display = {
    request: (frame) => ((due = frame), 1),
    cancel: () => (due = null),
    hidden: () => false,
    now: () => performance.now(),
    watch: () => () => {},
  };
  const tick = (milliseconds: number) => {
    time += milliseconds;
    const frame = due;
    due = null;
    frame?.(time);
  };
  return { display, tick };
}

const host = document.body.appendChild(document.createElement('div'));
host.style.height = '100%';
const bar = document.body.appendChild(document.createElement('div'));
Object.assign(bar.style, {
  position: 'fixed',
  left: '12px',
  bottom: '10px',
  display: 'flex',
  gap: '6px',
  zIndex: '100',
});

const manual = asked.has('manual') ? byHand() : null;
const life = new Life();
let view: ViewId = asked.get('view') === 'dots' ? 'dots' : 'solid';
let motion = true;
let streams = true;

const office = openOffice(
  host,
  {
    ready: () => (document.body.dataset.ready = 'yes'),
    failed: () => (document.body.textContent = 'The office cannot be drawn here.'),
    picked: ({ id }) => go({ level: 'person', person: id }),
    moved: (place) => (window.live.place = place),
    viewed: (id) => (view = id),
    steered: () => {},
    nearby: (person) => (talk.textContent = person ? `E: talk to ${nameOf(person)}` : ''),
  },
  { view, motion, streams, now: () => new Date() },
  manual ? { display: manual.display } : {},
);
const change = () => {
  life.change();
  office.update(life.state);
};
const tell = () => office.tell(life.moment());
window.live = { office, place: { level: 'overview' }, change, tell, tick: manual?.tick };

const nameOf = (id: string) => life.state.people.find((person) => person.id === id)?.name ?? '';

function go(place: Place): void {
  window.live.place = place;
  office.go(place);
}

function button(name: string, act: () => void): void {
  const one = bar.appendChild(document.createElement('button'));
  one.textContent = name;
  Object.assign(one.style, {
    padding: '4px 10px',
    background: 'var(--glass)',
    border: '1px solid var(--edge)',
    borderRadius: 'var(--radius-6)',
  });
  one.onclick = () => {
    act();
    one.blur();
  };
}

button('3D / Punkte', () => office.view((view = view === 'solid' ? 'dots' : 'solid')));
button('Übersicht', () => go({ level: view === 'dots' ? 'floor' : 'overview' }));
button('Laufen', () => go({ level: 'walk' }));
button('Du', () => go({ level: 'person', person: ceoId }));
button('Winken', () => office.act('wave'));
button('Tanzen', () => office.act('dance'));
button('Nachrichten', () => office.streams((streams = !streams)));
button('Bewegung', () => {
  motion = !motion;
  setMotion(motion);
  office.motion(motion);
});
const talk = bar.appendChild(document.createElement('span'));

for (const [type, down] of [
  ['keydown', true],
  ['keyup', false],
] as const)
  window.addEventListener(type, (event) => {
    if (event.ctrlKey || event.metaKey || event.altKey) return;
    const key = event.key.length === 1 ? event.key.toLowerCase() : event.key;
    const found = office.keys.find((one) => one.key === key);
    if (!found || (event.repeat && (key === 'v' || key === 'e'))) return;
    event.preventDefault();
    if (key === 'v' && down) view = view === 'solid' ? 'dots' : 'solid';
    found.run(down);
  });

office.cover({ top: 0, right: 0, bottom: 44, left: 0 });
office.update(life.state);
if (!manual) {
  setInterval(change, 1500);
  setInterval(tell, 900);
  setInterval(() => office.say(...life.speech()), 5000);
}
