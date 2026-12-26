import { HttpErrorResponse } from '@angular/common/http';

const messagesByCode: Record<string, string> = {
  'account.invalid_email_address': "L'adresse email n'est pas valide.",
  'account.invalid_name': 'Le nom est obligatoire et ne doit pas dépasser 100 caractères.',
  'account.email_already_registered': 'Un compte existe déjà avec cette adresse email. Connectez-vous.',
  'account.not_found': "Aucun compte n'existe avec cette adresse email. Inscrivez-vous.",
  'session.ended': 'Votre session a pris fin. Reconnectez-vous.',
  'verification.invalid_code_format': 'Le code doit contenir 6 chiffres.',
  'verification.not_found': "Ce code n'est plus valable. Demandez-en un nouveau.",
  'verification.expired': 'Ce code a expiré. Demandez-en un nouveau.',
  'verification.too_many_attempts': 'Trop de codes erronés. Demandez-en un nouveau.',
  'verification.wrong_code': "Ce code n'est pas le bon.",
  'oauth.invalid_redirect_uri':
    "Arboria ne renvoie une autorisation qu'à Claude ou ChatGPT : cette demande ne vient pas d'eux.",
  'oauth.invalid_request': "Cette demande d'autorisation est incomplète. Reprenez la connexion depuis votre assistant.",
  'transfer.missing': "Ce lien d'envoi a expiré, a déjà servi ou appartient à un autre compte. Demandez-en un nouveau à votre assistant.",
  'transfer.used': "Ce lien d'envoi a déjà servi. Demandez-en un nouveau à votre assistant.",
  'transfer.storage_full':
    'Votre arbre contient déjà 500 Mo de documents. Retirez-en pour pouvoir en ajouter.',
  'transfer.size': 'Le fichier est vide ou dépasse 8 Mo.',
  'document.invalid_type': 'Seuls les fichiers PDF, JPEG et PNG sont acceptés.',
  'genealogy.source_missing': "La source de ce document n'existe plus.",
  'share_link.invalid_label': 'Indiquez pour qui est ce lien (100 caractères maximum).',
  'share_link.not_found': "Ce lien de partage n'existe pas ou a été retiré.",
  'identification.person_not_found': "Cette personne n'est plus dans l'arbre.",
  'identification.not_a_living_person': 'Cette fiche ne peut pas être la vôtre : un décès y est enregistré, ou elle ne désigne pas une seule personne.',
  'identification.tree_already_started': 'Votre arbre contient déjà des personnes. Ouvrez votre fiche et choisissez « C’est moi ».',
  'identification.invalid_birth_date': 'Vérifiez la date de naissance.',
  'invitation.not_found': "Cette invitation n'existe pas ou a été retirée.",
  'invitation.person_not_found': "Cette personne n'est plus dans l'arbre.",
  'invitation.not_a_living_person': 'Cette fiche ne peut pas être invitée : un décès y est enregistré, ou elle ne désigne pas une seule personne.',
  'invitation.own_address': "C'est l'adresse de votre propre compte.",
  'invitation.person_already_invited': 'Cette personne est déjà invitée. Retirez son invitation pour en changer.',
  'invitation.address_already_invited': 'Cette adresse est déjà invitée pour une autre personne de votre arbre.',
  'invitation.already_accepted': 'Cette invitation est déjà acceptée.',
  'invitation.email_unavailable': "L'envoi n'est pas disponible ici : écrivez vous-même à votre proche depuis la page Partage.",
  'invitation.too_many_emails': 'Vous avez atteint 10 envois en 24 heures. Réessayez demain, ou écrivez vous-même à votre proche depuis la page Partage.',
  'event_store.concurrent_change': 'Une autre opération était en cours. Réessayez.',
};

/** Turns an API failure into a message for the person using the page. */
export function describeError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Une erreur inattendue est survenue.';
  }
  if (error.status === 0) {
    return 'Le serveur est injoignable. Réessayez dans un instant.';
  }
  if (error.status === 403) {
    return "Votre compte n'a pas le droit de faire cette opération.";
  }
  if (error.status === 429) {
    return 'Trop de demandes. Patientez une minute avant de réessayer.';
  }
  const problem = error.error as { code?: string; line?: number } | null;
  const message = (problem?.code && messagesByCode[problem.code]) ?? 'Une erreur inattendue est survenue.';
  return problem?.line ? `Ligne ${problem.line} : ${message}` : message;
}
