# Integration notes for `main`

`main` is the default branch of this standalone project (forked from timiimit/UT4MasterServer; upstream development has stopped and this repo is now developed independently). It was created from `feat/trusted-server-address-override` (deployed commit 7cade5e) and merged with `--no-ff` merge commits.

## Merged
- feat/log-reports and feature/bug-report-logs: same bug-report / log-upload feature (`LogsController`, `ut/api/logs`, `logreports` collection). Both merged; the second is content-identical, with a trivial Program.cs conflict.
- audit/master-fixes: 18 fixes plus unit tests.
- feat/password-reset: email password reset (forgot/reset-password, MailKit, `PasswordResetService`, web page). Conflicts resolved by keeping both sides.
- feat/quickplay: server-driven Quick-Play endpoint.
- feat/cloud-file-inline-editor: admin inline JSON editor for cloud files.
- docs/self-hosting-guide: self-hosting guide.
- itpick-master: docker-compose override for a self-hosted instance (deploy config only, not code).
- smoke-stack-integration and deploy/dev-handoff-2026-06-16: older integration branches. Merged for the parts not already present (friends API fixes, playercard stub, quickplay matchmaker tweaks, ejabberd config, handoff docs). The one conflict, CloudStorageController, kept the safe JObject stats serialization from audit/master-fixes plus the playercard stub.

## Skipped
- snyk-* bot branches.
- wip/nixtop-docs-self-hosting-2026-12-23: only local .env edits and a docker-compose backup file.
- master: old timiimit master, already an ancestor.

## Old vs current production image
- Old, `playit-xffdecl-logs-amd64` (built Aug 1): LogsController and log reports (rate limit, `logreports`). It had no `X-Forwarded-For` trusted-server address override.
- Current, `xff-7cade5e-amd64`: the trusted-server address override, but no log reports. Bug-report uploads (`/ut/api/logs`) are gone from it.
- Neither image has password reset, the audit fixes or the inline cloud-file editor. Both have the older `JoinQuickplay` rating endpoint.
- `main` contains the union of both images plus the extra branches above.

## Verification
- `dotnet build UT4MasterServer/UT4MasterServer.csproj -c Release` succeeds (the solution file can't be built on Linux because of the website project).
- The web SPA builds with `npm ci && npm run build` (needs VITE_API_URL, VITE_BASIC_AUTH and VITE_RECAPTCHA_SITE_KEY).
- XUnit: 46 pass, 7 fail. The same 7 `EloTest.TestTeamEloBalancing` cases fail on the base branch too (probabilistic tests), so they predate this merge.
