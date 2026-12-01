# Continuous integration (#31)

## Behavior

The `CI` workflow in `.github/workflows/ci.yml` runs for pull requests targeting
`main`, commits pushed to `main`, and manual dispatches. Manual dispatch is
available after the workflow is on the default branch.

The `Build and test` job runs on Ubuntu 24.04. It installs the SDK specified in
`global.json`, restores `PetShopApp.slnx`, builds both projects in Release mode,
and runs the automated test suite. A failing command fails the job. Tests run only
after a successful build, so stale binaries cannot hide a compilation error.
MSBuild uses one worker, and the build avoids a reusable compiler server so the
small solution has predictable process usage on an ephemeral runner.

TRX reports are uploaded even when tests fail and are retained for 14 days. If
restore or build fails before tests can run, the job log explains that failure;
there may be no test report to upload. A newer commit cancels an older run for
the same pull request or branch. No path filters exclude documentation-only PRs,
so the required check will not remain pending because a workflow was skipped.

The workflow only needs read access to repository contents. Application accounts,
credentials, production data and developer database paths are not workflow inputs.
Existing test fixtures use in-memory SQLite or unique temporary SQLite files.
There is no application startup, deployment or production migration step.

## View checks, logs and test reports

1. Open a pull request and select **Checks**.
2. Select the **CI** workflow and its **Build and test** job.
3. Expand the first failing step. Restore and build errors appear in their own
   steps; test failures include the failed test name and assertion output.
4. Open the full run in the repository **Actions** tab.
5. In that run's summary, download the `test-results-<run-id>-<attempt>` artifact.
   Extract the archive and inspect the `.trx` file for detailed test results.

Repository runs: <https://github.com/svpontes/petshopApp/actions>

An artifact preserves test results, not a deployed application. This workflow
does not publish the website or replace the manual browser evidence required by
issue #30.

## Reproduce the build locally

Run in the checkout containing the commit under review. The SDK selected by
`global.json` must already be installed.

```powershell
& {
    # Restore packages before building the same configuration used by CI.
    dotnet restore .\PetShopApp.slnx -m:1
    if ($LASTEXITCODE -ne 0) { throw "Restore failed." }

    dotnet build .\PetShopApp.slnx --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    # Generate the same TRX report format as the hosted runner.
    dotnet test .\PetShopApp.slnx --configuration Release --no-build --no-restore -m:1 --logger trx --results-directory TestResults
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}
```

Test counts depend on the commit. Record the actual total from that run instead
of copying a count from a different branch with additional unmerged features.
`TestResults` is generated evidence; do not stage it, local databases or logs in
the configuration PR.

## Require the check before merging

This is a repository setting and is not changed by the YAML file.

After the configuration PR has emitted a successful check, a repository
administrator should edit the existing rule for `main` under **Settings** →
**Branches**, or its existing branch ruleset under **Settings** → **Rules**.
Enable required status checks and select the check emitted by the **Build and
test** job in the **CI** workflow, using its exact displayed name. Preserve the
repository's other review and protection requirements.

Keep the job name unique across workflows and stable after selecting it as a
required check. If existing PRs were opened before CI was added, update their
source branches with current `main` or push their next reviewed commit to trigger
the new workflow. A successful old local test run is not a GitHub check.

## Hosted acceptance record

Local validation of YAML and commands does not establish that the GitHub-hosted
workflow has run. Fill these fields with real links before closing #31.

| Check | Evidence | Status |
| --- | --- | --- |
| Opening the configuration PR starts CI | Run URL | Pending |
| A later PR commit starts another run | Run URL and tested SHA | Pending |
| Build and tests pass | Successful run URL and actual test count | Pending |
| A controlled failing test makes the job fail and preserves TRX | Failed run URL, then reverted probe commit | Pending |
| A controlled compilation error makes the job fail before tests | Failed run URL, then reverted probe commit | Pending |
| Another team member reviews the configuration | Review URL | Pending |
| The administrator selects the required merge check | Recorded setting and check name | Pending |
| The integrated main commit is checked | Push run URL | Pending after merge |

Use a temporary draft PR for deliberate failure probes and revert the probes
before marking it ready. Keep a required CI check enabled while fixing failures.
Do not merge intentional failures or add bypasses to make a run appear green.

## References

- GitHub: [Building and testing .NET](https://docs.github.com/en/actions/tutorials/build-and-test-code/net).
- GitHub: [setup-dotnet](https://github.com/actions/setup-dotnet), including `global-json-file`.
- GitHub: [Storing workflow data as artifacts](https://docs.github.com/en/actions/using-workflows/storing-workflow-data-as-artifacts).
- GitHub: [About protected branches](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches).
