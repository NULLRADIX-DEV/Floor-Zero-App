import type { OfficeKey } from '../office/office';
import { writingFields } from '../parts/fields';

export interface KeyActions {
  show(panel: string): void;
  write(): void;
  close(): void;
}

export interface KeyBinding {
  key: string;
  name: string;
  run: (actions: KeyActions, down: boolean) => void;
  inFields?: boolean;
  hold?: boolean;
  office?: boolean;
}

const views = [
  ['chats', 'Chats'],
  ['todos', 'To-dos'],
  ['log', 'Protokoll'],
  ['projects', 'Projekte'],
  ['plans', 'Pläne'],
  ['memory', 'Memory'],
  ['accounts', 'Konto'],
  ['settings', 'Einstellungen'],
] as const;

export const keys: readonly KeyBinding[] = [
  { key: '/', name: 'Schreiben', run: ({ write }) => write() },
  ...views.map(([id, name], index): KeyBinding => ({
    key: String(index + 1),
    name,
    run: ({ show }) => show(id),
  })),
  { key: 'Escape', name: 'Oberstes schließen', run: ({ close }) => close(), inFields: true },
];

export function withOffice(office: readonly OfficeKey[]): readonly KeyBinding[] {
  if (!office.length) return keys;
  const own = keys.map((binding) =>
    binding.key === 'Escape'
      ? { ...binding, name: 'Schließen oder einen Schritt zurück' }
      : binding,
  );
  const added = office
    .filter(({ key }) => key !== 'Escape')
    .map(({ key, name, hold, run }): KeyBinding => ({
      key,
      name,
      hold,
      office: true,
      run: (_, down) => run(down),
    }));
  return [...own, ...added];
}

const openMenu = '[popover]:popover-open';
// arrows and signs: a held one acts again, and they scroll a sheet or the chat
const stepKeys: readonly string[] = ['+', '-', 'ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'];

// Shift and Caps Lock must not change a letter
const keyOf = ({ key }: KeyboardEvent) => (key.length === 1 ? key.toLowerCase() : key);

export function keyFor(
  event: KeyboardEvent,
  inDialog: boolean,
  bindings = keys,
): KeyBinding | undefined {
  const { ctrlKey, altKey, metaKey, defaultPrevented, repeat, target } = event;
  if (inDialog || ctrlKey || altKey || metaKey || defaultPrevented) return undefined;
  const key = keyOf(event);
  if (repeat && !stepKeys.includes(key)) return undefined;
  const binding = bindings.find((binding) => binding.key === key);
  const isWithin = (selector: string) => Boolean((target as Element | null)?.closest?.(selector));
  if (!binding?.inFields && isWithin(writingFields)) return undefined;
  if (binding?.office && isWithin(openMenu)) return undefined;
  if (binding?.office && stepKeys.includes(key) && isWithin('[data-part]')) return undefined;
  return binding;
}

// for the way up, which counts wherever the focus is
export function heldBy(
  event: KeyboardEvent,
  bindings: readonly KeyBinding[],
): KeyBinding | undefined {
  const key = keyOf(event);
  return bindings.find((binding) => binding.hold && binding.key === key);
}

const signs: Readonly<Record<string, string>> = {
  Escape: 'Esc',
  ArrowLeft: '←',
  ArrowRight: '→',
  ArrowUp: '↑',
  ArrowDown: '↓',
};

export function keyLabel(key: string): string {
  return signs[key] ?? (key.length === 1 ? key.toUpperCase() : key);
}
