// the bar of the acts stays, a part that goes hands its focus over to it
export const holdsFocus = (part: Element | undefined): boolean =>
  part?.contains(document.activeElement) ?? false;

export function handOn(): void {
  const buttons = document.querySelectorAll<HTMLElement>('[data-acts] button');
  [...buttons].find((button) => button.checkVisibility({ visibilityProperty: true }))?.focus();
}
