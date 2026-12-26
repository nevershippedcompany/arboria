import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AppConfig } from './core/app-config';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
  host: { class: 'flex min-h-screen flex-col items-center px-4' },
})
export class App {
  protected readonly sourceUrl = inject(AppConfig).sourceUrl;
}
