# Releasing

Publishing a GitHub release tests ExcelGen and publishes the package to nuget.org.

1. Create a release on GitHub from `master` with a new tag, for example `v0.1.0-preview.1` or `v1.0.0`.
2. Tick *Set as a pre-release* when the version has a suffix such as `-preview.1`.
3. Publish the release. The *Release* workflow takes the version from the tag, runs all checks, and publishes the package they produced.

A version on nuget.org can be hidden but never replaced or reused, so fix mistakes with a new version.

## One-time setup

1. On nuget.org, open *Trusted Publishing* from the account menu and add a policy with repository owner `RVerheggen`, repository `ExcelGen` and workflow file `release.yml`. Leave the environment empty.
2. On GitHub, add a repository variable (not a secret) called `NUGET_USER` with the nuget.org profile name, not the email address.
