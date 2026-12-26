import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Brand } from '../../core/brand';

/** The frame of the pages shown outside the application itself: logging in, registering, authorising an assistant. */
@Component({
  selector: 'app-welcome',
  imports: [Brand, RouterOutlet],
  template: `
    <header class="w-full max-w-5xl pt-6 pb-4"><app-brand /></header>
    <router-outlet />
  `,
  host: { class: 'flex w-full flex-col items-center' },
})
export class Welcome {}
