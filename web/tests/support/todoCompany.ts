import type { OrderView } from '../../src/api/types.gen';
import { sampleCompany, type Company } from '../../src/sample/company';
import { pushingSample } from './pushing';

// the sample company marks only finished orders as to-dos, the host marks every order of the CTO
export function todoCompany(): Company {
  const company = sampleCompany();
  const orders = company.sections.orders.map((order) => ({ ...order, isTodo: true }));
  const part = (number: number, title: string, state: OrderView['state']): OrderView => ({
    ...orders[1]!,
    id: `part-${number}`,
    number,
    title,
    state,
    parentId: orders[1]!.id,
    isTodo: false,
    urgent: false,
  });
  const parts = [part(13, 'Spalte finden', 'done'), part(14, 'Zahlen addieren', 'running')];
  return { ...company, sections: { ...company.sections, orders: [...orders, ...parts] } };
}

// a sample source that can tell what another device did
export function pushingSource(company: Company = todoCompany()) {
  const { source, push } = pushingSample(company);
  return {
    source,
    company,
    push: (name: string, items: unknown[], removed: string[] = []) =>
      push({ name, items, removed }),
  };
}
