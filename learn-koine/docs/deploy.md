# Deploying

Every push to `master` deploys to the staging site: <https://didakey.droplet.smdhub.ws>.

## What happens

The [Deploy workflow](../../.github/workflows/deploy.yml) runs on GitHub Actions:

1. Runs the frontend lint and tests and the backend tests. A failure stops the deploy.
2. Builds the frontend with sign-in turned on (`VITE_AUTH_ENABLED=true`) and no ads.
3. Publishes the API as a self-contained `linux-x64` build (the server has no .NET 10 runtime).
4. Streams a tarball with `web/` and `api/` over SSH to the Salt Marsh hub droplet.
5. Checks `/api/health` and the home page on the live site.

On the server, `/usr/local/bin/deploy-didakey-ci` unpacks the release, runs `LearnGreekAPI --migrate`, switches the `current` symlink, restarts the service and waits for `/api/health`. If the new release does not come up healthy it switches back to the previous one. The newest five releases are kept.

To deploy without a new commit, run the workflow by hand from the repository's Actions tab.

## Server layout

| What | Where |
| --- | --- |
| App root | `/var/www/didakey` (`releases/<timestamp>/{web,api}`, `current` symlink) |
| Settings and secrets | `/var/www/didakey/shared/.env` |
| Service | `didakey.service` (systemd), listening on `127.0.0.1:3034` |
| Logs | `journalctl -u didakey` |
| Web server | nginx: static files from `current/web`, `/api/` proxied to the service |
| Database | PostgreSQL database `didakey` on `db.smdhub.ws` |

Server-side settings (database connection, JWT key, listen address) live only in the `.env` file on the server. See the [backend README](../backend/README.md#configuration) for the variable names.

## Secrets

- `DEPLOY_SSH_KEY` (GitHub Actions secret): a key that can only run the deploy script on the hub.

## Database migrations

Add EF Core migrations as usual and commit them. The deploy applies pending migrations before the new version starts. A migration that fails aborts the deploy and leaves the running version untouched, but migrations that already ran are not undone on rollback, so keep schema changes backward compatible with the previous release.

## Seeding content

Deploys do not seed Greek content. A new database (staging today) is seeded once, by hand, after the deploy that brings the content migration has run. The release folders hold only `web/` and `api/`, not the seed inputs, so copy them to the server first (about 18 MB) from a checkout of the commit being deployed:

```bash
ssh root@167.71.100.78 'mkdir -p /var/www/didakey/shared/seed'
rsync -a --delete SR-usfm content-seed root@167.71.100.78:/var/www/didakey/shared/seed/
```

Then on the server, with the service's settings loaded:

```bash
cd /var/www/didakey/current/api
set -a; . /var/www/didakey/shared/.env; set +a
./LearnGreekAPI --seed-content --source /var/www/didakey/shared/seed --dry-run
./LearnGreekAPI --seed-content --source /var/www/didakey/shared/seed --report /var/www/didakey/shared/seed/report.txt
```

The seed runs in one transaction and takes a few seconds; the running site keeps working while it does. It ends with `ANALYZE` on the content tables, so no separate `ANALYZE` or `VACUUM` is needed afterwards. It refuses to run a second time. To replace content later (new seed inputs or seed logic) add `--reseed`; if editors have changed content since, it is refused unless `--discard-edits` is given too, which loses those changes. Options are listed in the [backend README](../backend/README.md#seeding-greek-content).

The database role in `.env` must own the content tables (it does if it ran the migrations); it does not need superuser rights.
