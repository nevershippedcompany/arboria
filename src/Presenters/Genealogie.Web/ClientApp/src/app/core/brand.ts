import { Component } from '@angular/core';

@Component({
  selector: 'app-brand',
  template: `
    <img class="size-9 shrink-0" src="/favicon.svg" width="36" height="36" alt="" />
    <span>Arboria</span>
  `,
  host: { class: 'inline-flex items-center gap-2 font-display text-xl font-extrabold tracking-tight' },
})
export class Brand {}
