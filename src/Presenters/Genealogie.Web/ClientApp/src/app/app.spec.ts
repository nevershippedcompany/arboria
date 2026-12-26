import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { AppConfig } from './core/app-config';

describe('App', () => {
  it('offers the source code of the running version on every page', async () => {
    const sourceUrl = 'https://git.example/arboria/tree/abc';
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AppConfig, useValue: { sourceUrl } }],
    });
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const link = (fixture.nativeElement as HTMLElement).querySelector('footer a');

    expect(link?.getAttribute('href')).toBe(sourceUrl);
  });
});
