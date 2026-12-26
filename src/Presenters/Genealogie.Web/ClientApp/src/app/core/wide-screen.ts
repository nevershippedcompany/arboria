import { DestroyRef, inject, Signal, signal } from '@angular/core';

/** Whether the window is at least as wide as the `lg` breakpoint of the templates, as on a computer. */
export function injectIsWideScreen(): Signal<boolean> {
  const isWide = signal(false);
  // jsdom does not implement media queries.
  if (typeof matchMedia === 'undefined') return isWide;
  const query = matchMedia('(min-width: 64rem)');
  const update = () => isWide.set(query.matches);
  update();
  query.addEventListener('change', update);
  inject(DestroyRef).onDestroy(() => query.removeEventListener('change', update));
  return isWide;
}
