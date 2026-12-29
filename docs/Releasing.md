# Releasing

Publishing a GitHub release tests ExcelGen and publishes the package to nuget.org.

Before a version without a suffix, such as `1.0.0`, move the compiler messages in `src/ExcelGen.Generator` from `AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under a heading such as `## Release 1.0.0`. Merge that first, because the release stops if there are still messages in the unshipped file. Previews skip this step.

1. Create a release on GitHub from `master` with a new tag, for example `v0.1.0-preview.1` or `v1.0.0`.
2. Tick *Set as a pre-release* when the version has a suffix such as `-preview.1`.
3. Publish the release. The *Release* workflow takes the version from the tag, runs all checks, and then waits.
4. Approve the deployment on the page of the workflow run. The package that was tested is then published.

A version on nuget.org can be hidden but never replaced or reused, so fix mistakes with a new version.

## One-time setup

1. On nuget.org, open *Trusted Publishing* from the account menu and add a policy with repository owner `RVerheggen`, repository `ExcelGen` and workflow file `release.yml` and environment `nuget`. Allow it to push new packages and versions of `ExcelGen`.
2. On GitHub, add a repository variable (not a secret) called `NUGET_USER` with the nuget.org profile name, not the email address.
3. On GitHub, create an environment called `nuget` under *Settings > Environments*. Add yourself as required reviewer, and under *Deployment branches and tags* allow only tags that match `v*`. Releases run from their tag, so a rule for `master` would block them.

Do not publish a release before the environment is protected, because GitHub creates a missing environment without any rules.

## Documentation site

The *Documentation* workflow publishes the site to https://rverheggen.github.io/ExcelGen/ when the documentation or the public code changes on `master`. This does not wait for a release, so mention the version with new features, such as "from version 1.2".

To view the site on your own computer, run this in the root of the repository and open http://localhost:8080:

```powershell
dotnet tool restore
dotnet docfx docfx.json --serve
```

New pages in `docs` also need a line in `docs/toc.yml` to appear in the menu.

One-time setup: on GitHub, choose *GitHub Actions* as the source under *Settings > Pages*. Publishing fails until this is done.
