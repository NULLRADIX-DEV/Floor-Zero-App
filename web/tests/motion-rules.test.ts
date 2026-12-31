import { expect, test } from 'vitest';
import { foreignTimes, waitsForAnimation } from './support/rules';
import { read, sources } from './support/source';

const allowed: readonly { file: string; found: string; reason: string }[] = [
  {
    file: 'src/api/live.svelte.ts',
    found: 'setTimeout',
    reason: 'the pause between two connects is no animation',
  },
  {
    file: 'src/api/enter.ts',
    found: 'setTimeout',
    reason: 'the time limit of a connection is no animation',
  },
  {
    file: 'src/api/call.ts',
    found: 'setTimeout',
    reason: 'the time limit of a connection is no animation',
  },
  {
    file: 'src/sample/sampleSource.ts',
    found: 'setTimeout',
    reason: 'the sample sends each moment at its time',
  },
  {
    file: 'src/views/memory/Memory.svelte',
    found: 'setTimeout',
    reason: 'the pause while typing is no animation',
  },
  {
    file: 'src/stage/officeSaver.ts',
    found: 'setTimeout',
    reason: 'the pause between two saves is no animation',
  },
  {
    file: 'src/radio/radio.svelte.ts',
    found: 'setTimeout',
    reason: 'the wait for a silent station is no animation',
  },
  {
    file: 'src/parts/clock.ts',
    found: 'setInterval',
    reason: 'the clock looks for a new minute, it moves nothing',
  },
  {
    file: 'src/parts/Sheet.svelte',
    found: 'width',
    reason: 'the sheet grows to its wide size, the only layout that may move',
  },
];

const outside = sources.filter(
  (file) => !file.startsWith('src/motion/') && file !== 'src/look/tokens.css',
);

function broken(rule: (code: string) => string[]): string[] {
  return outside.flatMap((file) =>
    rule(read(file))
      .filter((found) => !allowed.some((entry) => entry.file === file && entry.found === found))
      .map((found) => `${file}: ${found}`),
  );
}

test('nobody_outside_motion_names_a_time', () => {
  expect(outside).toContain('src/look/base.css');
  expect(broken(foreignTimes)).toEqual([]);
});

test('nobody_waits_for_an_animation', () => {
  expect(broken(waitsForAnimation)).toEqual([]);
});

test.for([
  "import { fade } from 'svelte/transition';",
  "import {\n  flip,\n} from 'svelte/animate';",
  "import { Tween } from 'svelte/motion';",
  "import { cubicOut } from 'svelte/easing';",
  "await import('svelte/transition');",
  'node.animate({ opacity: [0, 1] }, 300);',
  "node.style.transition = 'opacity 0.3s ease';",
  "node.style.transition = 'opacity var(--move)';",
  "const wait = '250ms';",
  'setInterval(tick, 40);',
  'setTimeout(hide, 420);',
  'const options = { duration: 300 };',
  'a { transition: opacity var(--move); }',
  'a { transition: opacity var(--move) ease-in-out; }',
  'a {\n  transition:\n    opacity var(--move) var(--ease),\n    color var(--move);\n}',
  'a { transition: width var(--move) var(--ease); }',
  'a { transition-property: opacity, max-height; }',
  'a { transition-duration: 1s; }',
  'a { transition-timing-function: linear; }',
  'a { transition-timing-function: cubic-bezier(0, 0, 1, 1); }',
])('foreign_time_or_curve_is_found %s', (code) => {
  expect(foreignTimes(code)).not.toEqual([]);
});

test.for([
  'await animation.finished;',
  'animation.onfinish = done;',
  "animation.addEventListener('finish', done);",
  "node.addEventListener('transitionend', done);",
  '<p onoutroend={done}></p>',
  'document.startViewTransition(change);',
])('waiting_for_an_animation_is_found %s', (code) => {
  expect(waitsForAnimation(code)).not.toEqual([]);
});

test.for([
  "import type { TransitionConfig } from 'svelte/transition';",
  '<li animate:shift transition:appear>{name}</li>',
  'a { transition: opacity var(--move) var(--ease), color var(--move-quick) var(--ease); }',
  'a { transition-duration: var(--move); transition-timing-function: var(--ease); }',
  'a { transition-property: opacity, translate, display, overlay; }',
  'a { transition: none; }',
  "const state = 'finish';",
  'const seconds = 90;',
])('usual_code_is_left_alone %s', (code) => {
  expect([...foreignTimes(code), ...waitsForAnimation(code)]).toEqual([]);
});
