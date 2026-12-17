# Repository settings

GitHub settings that protect `main` and releases, kept in the repository so they are reviewed like code.
Apply them (as a repository admin) with:

```bash
eng/apply-github-settings.sh --dry-run   # show what would change
eng/apply-github-settings.sh
```

The script is idempotent: rulesets are updated in place by name, and the environment is re-applied.

## What they enforce

| Setting | File | Effect |
|---|---|---|
| `main` ruleset | `ruleset-main.json` | Changes reach `main` only through pull requests. CI must pass: `All CI jobs passed`, which fails when any job of `ci.yml` fails or is canceled, and CodeQL's `Analyze (C#)`. Review threads must be resolved. History stays linear, so pull requests merge by squash or rebase. No force pushes or deletion. Admins may bypass only through a pull request. Documentation-only pull requests skip the build jobs through the `changes` job in `ci.yml` (a skipped job counts as passed), so the required check names stay stable. |
| `release-tags` ruleset | `ruleset-release-tags.json` | Only admins can create, move or delete `v*` tags, the tags that publish packages. |
| `nuget-publish` environment | `eng/apply-github-settings.sh` | The publish job waits for approval by the configured reviewer and can only deploy from `v*` tags. |
| Security features | `eng/apply-github-settings.sh` | Secret scanning with push protection, Dependabot alerts and Dependabot security updates. |
| Community | `eng/apply-github-settings.sh` | GitHub Discussions (linked from the issue forms), private vulnerability reporting (the channel in `SECURITY.md`), and head branches deleted automatically after a pull request merges. |
| Workflow token default | `eng/apply-github-settings.sh` | `GITHUB_TOKEN` is read-only unless a workflow job asks for more, and Actions cannot approve pull requests. |

Checked-in automation that complements these settings: Dependabot version updates (`.github/dependabot.yml`), CodeQL (`.github/workflows/codeql.yml`) and OpenSSF Scorecard (`.github/workflows/scorecard.yml`). Every action is pinned to a commit SHA with its version in a comment; Dependabot keeps the pins current.

The publish workflow adds its own checks on top: the ref must be a `vX.Y.Z[-suffix]` tag, the tagged commit must be on `main`, MinVer must compute the same version as the tag, and the Core and Uno test suites must pass.

## Changing them

Edit the JSON (the GitHub [rulesets REST schema](https://docs.github.com/rest/repos/rules)), open a pull request, and run the script after it merges. When a job is added to `ci.yml`, add it to the `needs` list of `ci-result` in the same pull request, or its failure will not block a merge. Renaming `All CI jobs passed` or `Analyze (C#)` also needs a change to `required_status_checks`, or pull requests will wait for a check that never reports.
