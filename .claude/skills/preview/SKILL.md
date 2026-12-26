---
name: preview
description: Run the branch of the current worktree in Docker and publish it on the user's Tailscale tailnet, so they can try it from their phone or another device. Use when the user asks for a preview, to see or test the branch on their phone, to "serve" or "share on Tailscale" the app, or to stop or list previews.
---

# Preview

Publishes the application built from the **current worktree** at `https://<machine>.<tailnet>.ts.net:<port>`,
reachable only from the user's tailnet (never from the internet: this is `tailscale serve`, not `funnel`).

Everything is done by [`preview.sh`](preview.sh), run from anywhere inside the repository or one of its worktrees.
It runs [`compose.preview.yaml`](../../../compose.preview.yaml) as the compose project `genealogie-preview-<branch>`:
each branch has its own containers, port and event log, and the usual `compose.yaml` (ports 5276/5287) is left
alone. The port is derived from the branch name, so a branch keeps the same address between runs.

## Start or refresh a preview

1. Run `.claude/skills/preview/preview.sh up` (Bash timeout of 10 minutes: the first build is slow). Running it
   again rebuilds the preview with the latest changes of the worktree, uncommitted ones included.
2. If it exits with code **2**, Tailscale is not available (not installed, not running, or not connected): tell the
   user so and stop. Do not fall back to publishing the app another way.
3. On success the output ends with `PREVIEW_URL=<url>` and `LOGIN_URL=<url>`. Give the user both, the login link
   first: opening it logs them in as the test account `johndoe@acme.com` in one click. The device must be connected
   to the same tailnet.
4. The test account is created on the first run and kept with the preview's data. A login link carries a one-time
   code: it works **once, within 10 minutes**. When the user needs a new one (expired, already used, another
   device), run `preview.sh login` and give them the new `LOGIN_URL`.
5. Other accounts can be registered as in local development. One-time codes are not emailed but written to the API
   logs: when the user waits for one, run `preview.sh codes` and give them the latest code for their address.
6. A preview is asked for to try what the branch changes, and an empty account shows nothing. Once the application
   keeps data of its own, add a `preview.sh seed <file>` step here that fills the test account through the API, so
   that a preview always shows something.

If `tailscale serve` fails, HTTPS certificates are probably not enabled for the tailnet: tell the user to enable
them in the Tailscale admin console (DNS › HTTPS Certificates) and retry. The first HTTPS request can take a few
seconds while the certificate is issued.

## Other commands

| Command | Effect |
|---|---|
| `preview.sh status` | lists the previews on this machine and what Tailscale serves |
| `preview.sh login` | prints a fresh one-click login link for `johndoe@acme.com` |
| `preview.sh codes` | prints the last one-time codes sent by the API of this branch |
| `preview.sh down` | removes the preview from the tailnet and stops it, keeping its data |
| `preview.sh purge` | same, and also deletes its data — ask the user first |

Stop a preview when the user says they are done with it; do not leave previews running after the branch is merged.
