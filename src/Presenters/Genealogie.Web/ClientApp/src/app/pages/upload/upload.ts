import { Component, effect, inject, input, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UploadStore } from './upload.store';

/** The page an upload ticket leads to: its holder takes a photo or chooses a file, on any device, and sends it. */
@Component({
  selector: 'app-upload',
  imports: [RouterLink],
  providers: [UploadStore],
  templateUrl: './upload.html',
})
export class Upload {
  protected readonly store = inject(UploadStore);
  readonly ticket = input.required<string>();

  constructor() {
    effect(() => {
      const ticket = this.ticket();
      untracked(() => this.store.load(ticket));
    });
  }

  protected choose(event: Event): void {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    // Emptied so that choosing the same file again, after a failure, is noticed.
    field.value = '';
    if (file) this.store.choose(file);
  }

  protected size(bytes: number): string {
    return bytes < 100_000 ? `${Math.ceil(bytes / 1000)} ko` : `${(bytes / 1_000_000).toFixed(1).replace('.', ',')} Mo`;
  }
}
