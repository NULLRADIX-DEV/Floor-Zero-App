import type { OrderView } from '../api/types.gen';

export type OrderSeen = Pick<OrderView, 'state' | 'isTodo'>;

export interface Picture {
  orders: ReadonlyMap<string, OrderSeen>;
  asks: ReadonlySet<string>; // open questions and approvals
}

export interface News {
  trigger: 'asked' | 'done' | 'ordered';
  id: string;
}

const calmLimit = 6;
const over = ['done', 'checkedOff', 'cancelled'];

export function newsBetween(before: Picture, now: Picture): News[] {
  const asked: News[] = [...now.asks]
    .filter((id) => !before.asks.has(id))
    .map((id) => ({ trigger: 'asked', id }));
  const moved = [...now.orders].flatMap(([id, order]): News[] => {
    const known = before.orders.get(id);
    if (order.state === 'done')
      return known && known.state !== 'done' && order.isTodo ? [{ trigger: 'done', id }] : [];
    return !known && !over.includes(order.state) ? [{ trigger: 'ordered', id }] : [];
  });
  const all = [...asked, ...moved];
  // a flood shows only what needs the CEO
  return all.length > calmLimit ? asked : all;
}
