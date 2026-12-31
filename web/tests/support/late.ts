import { late } from '../../src/parts/late';

// untold failures outlive their test like they outlive their view
export function forgetLate(): void {
  while (late.newest) late.close(late.newest.key);
}
