import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FullScreen } from './full-screen';

@Component({
  imports: [FullScreen],
  template: `<app-full-screen title="Le parcours" [open]="open()" [closesOnEscape]="closesOnEscape()" (closed)="closings = closings + 1; open.set(false)">
    <p>Diagramme</p>
  </app-full-screen>`,
})
class Host {
  readonly open = signal(false);
  readonly closesOnEscape = signal(true);
  closings = 0;
}

describe('FullScreen', () => {
  beforeAll(() => {
    // jsdom does not implement modal dialogs.
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.open = true;
    };
    HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };
  });

  function render(open: boolean, closesOnEscape = true) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.open.set(open);
    fixture.componentInstance.closesOnEscape.set(closesOnEscape);
    fixture.detectChanges();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector('dialog')!;
    return { fixture, dialog };
  }

  it('shows what it holds while it is open', () => {
    const { fixture, dialog } = render(true);

    expect(dialog.open).toBe(true);
    expect(dialog.textContent).toContain('Le parcours');
    expect(dialog.textContent).toContain('Diagramme');

    fixture.componentInstance.open.set(false);
    fixture.detectChanges();

    expect(dialog.open).toBe(false);
    expect(fixture.componentInstance.closings).toBe(0);
  });

  it('tells it is closed with its button', () => {
    const { fixture, dialog } = render(true);

    dialog.querySelector<HTMLButtonElement>('button[aria-label=Fermer]')!.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.closings).toBe(1);
    expect(dialog.open).toBe(false);
  });

  it('leaves the Escape key to what it shows when asked', () => {
    const { dialog } = render(true, false);
    const escape = new Event('cancel', { cancelable: true });

    dialog.dispatchEvent(escape);

    expect(escape.defaultPrevented).toBe(true);
  });

  it('closes with the Escape key otherwise', () => {
    const { dialog } = render(true);
    const escape = new Event('cancel', { cancelable: true });

    dialog.dispatchEvent(escape);

    expect(escape.defaultPrevented).toBe(false);
  });
});
