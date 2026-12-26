import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { AuthStore } from './auth/auth.store';
import { Home } from './pages/home/home';
import { Login } from './pages/login/login';
import { Shell } from './pages/shell/shell';
import { Welcome } from './pages/welcome/welcome';

describe('routes', () => {
  function router(signedIn: boolean): Router {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), { provide: AuthStore, useValue: { isSignedIn: () => signedIn } }],
    });
    return TestBed.inject(Router);
  }

  /** The components the page shown is nested in, the outermost first. */
  function frames(router: Router): Type<unknown>[] {
    const components: Type<unknown>[] = [];
    let route: ActivatedRouteSnapshot | null = router.routerState.snapshot.root.firstChild;
    while (route) {
      if (route.component) {
        components.push(route.component);
      }
      route = route.firstChild;
    }
    return components;
  }

  it('shows the home page of a signed-in person in the frame of the application', async () => {
    const signedIn = router(true);

    await signedIn.navigateByUrl('/');

    expect(signedIn.url).toBe('/');
    expect(frames(signedIn)).toEqual([Shell, Home]);
  });

  it('brings a signed-out person back to the upload page they were given once they log in', async () => {
    const signedOut = router(false);

    await signedOut.navigateByUrl('/upload/ticket-1');

    expect(signedOut.url).toBe('/login?returnUrl=%2Fupload%2Fticket-1');
  });

  it('brings a signed-out person back to the person an address names once they log in', async () => {
    const signedOut = router(false);

    await signedOut.navigateByUrl('/?person=a');

    expect(signedOut.url).toBe('/login?returnUrl=%2F%3Fperson%3Da');
  });

  it('opens a shared tree without asking to log in', async () => {
    const signedOut = router(false);

    await signedOut.navigateByUrl('/shared-tree#1.secret');

    expect(signedOut.url).toBe('/shared-tree#1.secret');
  });

  it.each([
    ['/arbre-partage?person=a#1.secret', '/shared-tree?person=a#1.secret'],
    ['/autorisation?client_id=claude&state=x', '/authorize?client_id=claude&state=x'],
  ])('still opens the former address %s', async (former, current) => {
    const signedIn = router(true);

    await signedIn.navigateByUrl(former);

    expect(signedIn.url).toBe(current);
  });

  it('explains an invitation to someone who may have no account yet, and takes a signed-in person to theirs', async () => {
    const signedOut = router(false);
    await signedOut.navigateByUrl('/invitation');
    expect(signedOut.url).toBe('/invitation');

    TestBed.resetTestingModule();
    TestBed.overrideComponent(Shell, { set: { template: '<router-outlet />' } });
    const signedIn = router(true);
    await signedIn.navigateByUrl('/invitation');
    expect(signedIn.url).toBe('/family-trees');
  });

  it('keeps the management of share links to signed-in people', async () => {
    const signedOut = router(false);

    await signedOut.navigateByUrl('/sharing');

    expect(signedOut.url).toBe('/login?returnUrl=%2Fsharing');
  });

  it('shows the login page in its own frame', async () => {
    const signedOut = router(false);

    await signedOut.navigateByUrl('/');

    expect(signedOut.url).toBe('/login');
    expect(frames(signedOut)).toEqual([Welcome, Login]);
  });
});
