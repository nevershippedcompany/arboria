import { Component, ElementRef, effect, input, output, viewChild } from '@angular/core';
import { X } from 'lucide';
import { Icon } from '../icon';

/**
 * A view over the whole screen, for what needs all the room it can get, such as a diagram; open while `open` is true.
 * It closes with its button or the Escape key, unless `closesOnEscape` is false, when the Escape key is left to what
 * it shows.
 */
@Component({
  selector: 'app-full-screen',
  imports: [Icon],
  template: `
    <dialog
      #dialog
      class="m-0 h-dvh max-h-none w-full max-w-none bg-page text-ink backdrop:bg-black/40"
      [attr.aria-label]="title()"
      (cancel)="cancel($event)"
      (close)="open() && closed.emit()"
    >
      <div class="mx-auto flex min-h-full max-w-7xl flex-col px-4 py-6 sm:px-8">
        <header class="mb-6 flex items-start gap-4">
          <div class="min-w-0 flex-1">
            <h2 class="text-3xl font-extrabold tracking-tight">{{ title() }}</h2>
            @if (subtitle()) {
              <p class="mt-1 text-sm text-muted">{{ subtitle() }}</p>
            }
          </div>
          <button
            type="button"
            class="grid size-10 shrink-0 cursor-pointer place-items-center rounded-full bg-surface text-muted hover:text-ink"
            aria-label="Fermer"
            title="Fermer (Échap)"
            (click)="dialog.close()"
          >
            <app-icon [icon]="closeIcon" />
          </button>
        </header>
        <ng-content />
      </div>
    </dialog>
  `,
})
export class FullScreen {
  readonly open = input(false);
  readonly title = input.required<string>();
  readonly subtitle = input('');
  readonly closesOnEscape = input(true);
  readonly closed = output<void>();

  protected readonly closeIcon = X;

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    effect(() => {
      const dialog = this.dialog().nativeElement;
      if (this.open() && !dialog.open) {
        dialog.showModal();
      } else if (!this.open() && dialog.open) {
        dialog.close();
      }
    });
  }

  protected cancel(event: Event): void {
    if (!this.closesOnEscape()) {
      event.preventDefault();
    }
  }
}
