import { Component, ElementRef, effect, inject, input } from '@angular/core';
import { IconNode, createElement } from 'lucide';

/** A Lucide icon, drawn in the current text colour at the size of its host (`size-5` unless the host says otherwise). */
@Component({
  selector: 'app-icon',
  template: '',
  host: { class: 'inline-block size-5 shrink-0', 'aria-hidden': 'true' },
})
export class Icon {
  readonly icon = input.required<IconNode>();

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    effect(() => host.replaceChildren(createElement(this.icon(), { width: '100%', height: '100%' })));
  }
}
