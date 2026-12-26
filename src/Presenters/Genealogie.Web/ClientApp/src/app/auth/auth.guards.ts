import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore, returnUrl } from './auth.store';

/** Sends a signed-out person to the login page, which brings them back here once signed in. */
export const signedInGuard: CanActivateFn = (_route, state) =>
  inject(AuthStore).isSignedIn() ||
  inject(Router).createUrlTree(['/login'], { queryParams: state.url === '/' ? {} : { returnUrl: state.url } });

/** Takes a signed-in person to the page they were going to, or to the home page. */
export const signedOutGuard: CanActivateFn = (route) =>
  !inject(AuthStore).isSignedIn() || inject(Router).parseUrl(returnUrl(route.queryParamMap.get('returnUrl')));

/** Explains an invitation to a signed-out person, and takes a signed-in one straight to those they received. */
export const invitationGuard: CanActivateFn = () =>
  !inject(AuthStore).isSignedIn() || inject(Router).createUrlTree(['/family-trees']);
