import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CodeStep } from './code-step';

describe('CodeStep', () => {
  let fixture: ComponentFixture<CodeStep>;
  let confirmed: string[];

  beforeEach(async () => {
    fixture = TestBed.createComponent(CodeStep);
    fixture.componentRef.setInput('email', 'ada@example.com');
    confirmed = [];
    fixture.componentInstance.confirmed.subscribe((code) => confirmed.push(code));
    await fixture.whenStable();
  });

  async function submitCode(code: string): Promise<void> {
    const element = fixture.nativeElement as HTMLElement;
    const input = element.querySelector<HTMLInputElement>('#code')!;
    input.value = code;
    input.dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
  }

  it('confirms a six-digit code', async () => {
    await submitCode('123456');

    expect(confirmed).toEqual(['123456']);
  });

  it('refuses anything else and says why', async () => {
    await submitCode('12a');

    expect(confirmed).toEqual([]);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Saisissez les 6 chiffres du code.');
  });
});
