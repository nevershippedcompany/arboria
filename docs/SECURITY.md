# Security

## Personal data in the event store

Events are append-only and kept forever (see [ARCHITECTURE.md](ARCHITECTURE.md#event-sourcing)).
Personal data written in clear inside an event would therefore stay readable by anyone with access to
the event log, in every backup and copy of it, and could never be erased.

- **In production, user information is encrypted in the event store.** Any data that identifies or
  describes a user (name, email address, phone number, postal address, free text they wrote, …) is
  encrypted before the event is appended and decrypted only when it is read back.
- **In local development, it may be stored in clear.** Encryption can be turned off locally to make
  events easy to read and debug. This is a configuration choice of the environment, never a code
  path: the business layer does not know whether encryption is on.
- **Tags never carry personal data in clear.** Tags are used to query the event log, so they reference
  subjects by id, not by an email address or a name.
- **Encryption belongs to the infrastructure.** Domain events hold plain values; the event store
  implementation encrypts and decrypts them. Use cases and projections are not aware of it.
- **Erasure is done by forgetting the key.** Since events cannot be deleted, a user's data is encrypted
  with a key specific to that user. Deleting that key makes all their data unreadable
  (crypto-shredding) without touching the event log; projections must cope with data that can no
  longer be decrypted.
- **Keys use a dedicated volume.** The master key comes from deployment secrets and wraps each
  subject key. The event log and document binaries have their own volumes. Missing subject keys
  currently stop replay. See the [recovery procedure](OPERATIONS.md).

## Sessions

Logging in to the API opens a session, so that the account holder is not asked for a new code at each
visit. Sessions are a mechanism of the API, not a business concept: another presenter may prove who is
acting in its own way.

- **Access tokens are short-lived.** An access token cannot be revoked, so it lives only a few minutes;
  what keeps the holder logged in is the session behind it.
- **A session is renewed with its key, and each key works once.** Renewing swaps the key for a new
  one: a copied key stops working as soon as its holder renews. A session left unused for 30 days
  ends, and logging out ends it on the API, not only on the device.
- **Only the fingerprint of a session key is kept.** The key itself is known to its holder alone; the
  session store keeps its hash, so reading the stored sessions gives no way into one.
- **Sessions are not events.** They change at every renewal and are forgotten once ended, so they are
  kept in their own store, which drops ended sessions, and never in the append-only event log.
- **A refused key says nothing about why.** An unknown, used, expired or closed key gets the same
  answer, so a guessed key learns nothing.

## Access given to an assistant

An assistant, Claude or ChatGPT, acts on the accounts of a holder through the MCP server of the API, once the holder
has agreed to it through OAuth. The API is the authorization server; the web client shows the page where the holder
agrees.

- **A code is only ever sent back to Claude or ChatGPT.** Any client may register, but an authorization code goes
  only to their callback addresses, or to the machine of the holder (a loopback address, for Claude Code): a link
  crafted to send it elsewhere is refused before the holder is asked anything.
- **The holder sees where the code goes.** The authorization page names the site it sends the holder back to, and
  warns when it is a program of their own computer.
- **A code works once, for a few minutes, and only with its PKCE verifier**, so a code caught on its way back is
  worth nothing.
- **Every answer names the authorization server** (the `iss` parameter of RFC 9207), so that a client cannot be
  handed a code from another server.
- **An assistant's tokens are a session for the MCP server only.** The access token is short-lived and its audience
  is the MCP server: it opens no other endpoint of the API, and the tokens of the web client do not open the MCP
  server. The refresh token is the key of a session opened for the MCP server, swapped at each renewal, and never
  renewed as a session of the web client.
- **An assistant reaches the tree of its holder only**, for reading and for writing.

## One tree per account

Anyone may register with an email address and a one-time code. Each account has a tree of its own, empty at first, and
there are no roles: the holder reads and writes everything in their tree, and nothing in any other,
except for what a relative [invited them to read](#invited-relatives).

- **Every access names the owner of the tree.** Each genealogy event carries a `tree:<account id>` tag.
  `GenealogyJournal` is the only way to the events and requires the owner, so events of another tree are filtered out
  before they are even decrypted.
- **The owner comes from the access token**, from the share link presented, or from the invitation the account accepted,
  never from the request.
- **An identifier of another tree is an unknown one.** It gets the same "missing" answer, so a guess learns nothing.
- **Events older than separate trees belong to whoever recorded them.** They carry no tag, and the log is never
  rewritten: the event store gives them their tree when it loads the log.
- **`TreeIsolationTests` tries every MCP tool against the tree of another account**, and fails when a new tool is not
  tried.
- **Privacy and access levels only describe** a person or a source. They hide nothing: only the owner, whoever
  holds a link to the tree, and invited relatives for their family, see it.
- **Asking for a login code says whether an address has an account.** Requests for codes are limited per IP address.
  Nothing limits yet how much an account can store.

### Saying "this is me"

An account holder can say which person of their tree they are, from that person's record.

- **It is a statement, not a proof, and it grants nothing.**
- **Only a person of their own tree can be named.**
- **It stays with the account.** It is encrypted under the key of the account, shown to its holder alone, and neither
  a share link nor an assistant can set it.
- **An assistant cannot move it either.** The record the holder says is theirs can be neither withdrawn nor absorbed by a
  merge, and neither can the record of an invited relative.

### Starting a tree

- **What a new holder types as their place of birth reaches a public service**, `geo.api.gouv.fr`, to find the commune. The
  API sends it itself: the service gets the text alone, neither the account nor the IP address of the person.
- **Searching needs a session, and is limited per account.**
- **An assistant cannot start the tree for the holder**: it would say who they are.

### Invited relatives

An account holder can invite a living person of their tree, from that person's record, by email address. The relative
reads the part of the tree about their family with their own account, once they accept.

- **The owner of the tree says who the relative is**, never the relative: claiming a record would otherwise open the
  family of anyone.
- **The email address gives the access, not the page sent.** An account proves its address with a code when it is opened,
  so a forwarded message opens nothing. The person may register after being invited: the invitation waits for the address.
- **The inviter is not told whether the address has an account**, only whether the invitation was accepted.
- **The API reduces the tree, not the client** (`Kinship`, `FamilyTree`): all ancestors, every descendant of the
  great-grandparents and nearer, and the partners of all these, without the partners' own family. Links ruled out open
  nothing. It is computed at each read, so it follows the tree.
- **What could name someone else is left out**: notes, sources, evidence, documents, witnesses, and facts shared with
  someone outside the family. A residence or a move stays, without the others. The wording of dates and places is kept.
- **An account has at most 10 invitations emailed in 24 hours**, sent again or withdrawn since included, as anyone can
  register and an email goes to an address nobody has verified. It names the inviter's account, never the person invited.
- **It only reads, and stops at the next request once withdrawn.**
- **Invitations are managed from the web client only**, for the same reason as share links.
- **The address is encrypted under a key of the invitation**, and tagged by its fingerprint.

### Share links

An account holder can open their tree to people without an account by giving them a link, from the `/sharing` page.

- **A link shows everything its owner reads**: living people, notes, private and mixed sources and their documents.
  This is the owner's choice, and the page says so. It shows their tree only.
- **A link only reads.** Its key is accepted by the two `/api/shared` routes, both reads, and by nothing else.
- **Holding the link is enough**, so a forwarded link works too. It has no expiry: it opens the tree until its owner
  withdraws it, which takes effect on the next request. What was already read or downloaded cannot be taken back.
- **The key stays out of server logs.** It follows the `#` of the address, which browsers do not send, and reaches the
  API in the `X-Share-Key` header.
- **Only the fingerprint of the secret is recorded.** The address is shown once, when the link is created. The label,
  which usually names someone, is encrypted like any personal data.
- **Links are managed from the web client only.** There is deliberately no MCP tool: a text read by an assistant must
  not be able to make it open the whole tree to a stranger.

The API and web responses carry `X-Robots-Tag: noindex, nofollow`. Data API responses use
`Cache-Control: no-store`. The app checks the account even when reached at its public URL.
The SPA shell and assets contain no family data. The signed-in Angular route fetches the tree
with a session token.

The production API accepts the `File` or `Loops` sender. The private
`File` sender associates the code with its verification reference in a
restricted tmpfs. The operator reads it through the private administrative
connection to the container. This retrieval deletes the file, and the API
consumes the challenge when it accepts the code. Codes keep a
ten-minute lifetime. The `Log` sender is restricted to Development, and
production logs contain no codes. The
[operations guide](OPERATIONS.md) explains the first login and the switch to
Loops.

Document tickets are bound to an account, serve once and expire after 15 minutes.
The link to the upload page carries the ticket, which is useless without a session
of that account. Withdrawing a document erases its encrypted file.
Binary document encryption uses the same source key as its metadata, with
the document ID bound to the binary. The download route serves attachments
with `nosniff` and a sandboxed CSP. Format checks screen for recognized
signatures and obvious combinations of formats. The web app downloads the
file without opening it inline. External source links are references.
