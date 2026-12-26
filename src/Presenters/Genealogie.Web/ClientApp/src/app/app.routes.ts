import { Routes } from '@angular/router';
import { invitationGuard, signedInGuard, signedOutGuard } from './auth/auth.guards';
import { Authorization } from './pages/authorization/authorization';
import { Home } from './pages/home/home';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';
import { Shell } from './pages/shell/shell';
import { Upload } from './pages/upload/upload';
import { Welcome } from './pages/welcome/welcome';

export const routes: Routes = [
  {
    path: '',
    component: Shell,
    canActivate: [signedInGuard],
    children: [
      { path: '', pathMatch: 'full', component: Home, title: 'Arboria' },
      {
        path: 'sharing',
        loadComponent: () => import('./pages/share-links/share-links').then(({ ShareLinks }) => ShareLinks),
        title: 'Partage · Arboria',
      },
      {
        path: 'family-trees',
        loadComponent: () => import('./pages/family-trees/family-trees').then(({ FamilyTrees }) => FamilyTrees),
        title: 'Arbres de mes proches · Arboria',
      },
      {
        path: 'family-trees/:invitationId',
        loadComponent: () => import('./pages/family-tree/family-tree').then(({ FamilyTree }) => FamilyTree),
        title: 'Arbre d’un proche · Arboria',
      },
      // A page that carries its own charts, filters or heavy dependencies is loaded when opened, not with the
      // application: give it `loadComponent: () => import('./pages/…').then(({ Page }) => Page)`.
    ],
  },
  // Tried after the frame of the application, which takes the empty path: a frame whose children do not match still
  // takes it, showing nothing but itself.
  {
    path: '',
    component: Welcome,
    children: [
      { path: 'login', component: Login, canActivate: [signedOutGuard], title: 'Connexion · Arboria' },
      { path: 'register', component: Register, canActivate: [signedOutGuard], title: 'Inscription · Arboria' },
      {
        path: 'invitation',
        canActivate: [invitationGuard],
        loadComponent: () => import('./pages/invitation/invitation').then(({ Invitation }) => Invitation),
        title: 'Invitation · Arboria',
      },
      // Open to anyone: the key in the address is what the API checks.
      {
        path: 'shared-tree',
        loadComponent: () => import('./pages/shared-tree/shared-tree').then(({ SharedTree }) => SharedTree),
        title: 'Arbre partagé · Arboria',
      },
      // Former addresses still held outside: share links already given, and assistants that kept the authorization page.
      // Relative, so that the query string and the fragment, which holds the key of a share link, are kept.
      { path: 'arbre-partage', redirectTo: 'shared-tree' },
      { path: 'autorisation', redirectTo: 'authorize' },
      {
        path: 'my-record',
        canActivate: [signedInGuard],
        loadComponent: () => import('./pages/my-record/my-record').then(({ MyRecord }) => MyRecord),
        title: 'Votre fiche · Arboria',
      },
      { path: 'upload/:ticket', component: Upload, canActivate: [signedInGuard], title: 'Envoyer un document · Arboria' },
      { path: 'authorize', component: Authorization, canActivate: [signedInGuard], title: 'Autoriser un assistant · Arboria' },
    ],
  },
  { path: '**', redirectTo: '' },
];
