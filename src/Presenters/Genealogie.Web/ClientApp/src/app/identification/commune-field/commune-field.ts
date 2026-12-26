import { Component, computed, ElementRef, inject, input, model, signal } from '@angular/core';
import { FormValueControl } from '@angular/forms/signals';
import { Birthplace, Commune } from '../identification-api';
import { CommunesStore } from '../communes.store';

/** A place typed freely, or picked among the communes proposed for it. */
@Component({
  selector: 'app-commune-field',
  providers: [CommunesStore],
  templateUrl: './commune-field.html',
  host: { class: 'block' },
})
export class CommuneField implements FormValueControl<Birthplace> {
  readonly value = model<Birthplace>({ wording: '', commune: null });
  readonly inputId = input.required<string>();

  protected readonly store = inject(CommunesStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly isClosed = signal(true);
  protected readonly isOpen = computed(() => !this.isClosed() && this.store.found().length > 0);
  /** The proposal the arrows stopped on. */
  protected readonly active = signal(-1);

  protected type(wording: string): void {
    this.value.set({ wording, commune: null });
    this.active.set(-1);
    this.isClosed.set(false);
    this.store.search(wording.trim());
  }

  protected pick(commune: Commune): void {
    this.value.set({ wording: `${commune.name}, ${commune.within}`, commune });
    this.store.search('');
    this.close();
  }

  protected close(): void {
    this.isClosed.set(true);
    this.active.set(-1);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (!this.isOpen()) return;
    const found = this.store.found();
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      const step = event.key === 'ArrowDown' ? 1 : -1;
      const from = this.active() < 0 && step < 0 ? 0 : this.active();
      this.active.set((from + step + found.length) % found.length);
      this.host.nativeElement.querySelectorAll('[role=option]')[this.active()]?.scrollIntoView?.({ block: 'nearest' });
    } else if (event.key === 'Enter' && this.active() >= 0) {
      this.pick(found[this.active()]);
    } else if (event.key === 'Escape') {
      this.close();
    } else {
      return;
    }
    event.preventDefault();
  }

  /** The postal code typed, when there is one: a town may have several. */
  protected postalCode(commune: Commune): string {
    return commune.postalCodes.find((code) => code === this.value().wording.trim()) ?? commune.postalCodes[0] ?? '';
  }
}
