import { Directive, ElementRef, afterNextRender, inject } from '@angular/core';

/**
 * Focuses its element as soon as it is shown. The `autofocus` attribute is not enough for an element shown after the
 * page loaded: browsers honour it only once per page.
 */
@Directive({ selector: '[appAutofocus]' })
export class Autofocus {
  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef);
    afterNextRender(() => element.nativeElement.focus());
  }
}
