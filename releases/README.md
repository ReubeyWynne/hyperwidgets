# Publishing HyperWidgets

The three packages share the `Version` in [Directory.Build.props](../Directory.Build.props). A merge into `main` that increases it starts publication. An ordinary merge or a tag push does not publish. Pull requests validate the release plan without publishing.

1. Choose a version above both the current property and the latest release tag. Use `X.Y.Z-preview.N`, `X.Y.Z-rc.N` or `X.Y.Z`.
2. Update the property, the package versions and installation commands in the three READMEs and [getting started](../docs/getting-started.md). Add `releases/<version>.md` with migration advice and update the main README link. Pin preview versions explicitly because the historical `preview2` spelling can sort above dotted previews.
3. Review the release PR and its package smoke test. Merge when ready to publish. The [publish workflow](../.github/workflows/publish.yml) runs the full Build workflow on that commit. Approve the existing `nuget` environment if it requires review.
4. The release job packs once and tests the same files with an isolated consumer, including Native AOT. It reserves a lightweight tag at the verified SHA, uses NuGet Trusted Publishing to push the generator, core and UI in order, and creates the GitHub release. Preview and RC releases receive the prerelease flag.

The job needs permission to write repository contents and request an OIDC token. Keep the NuGet trusted publisher bound to `publish.yml` and the `nuget` environment. Configure `NUGET_USER` there as a secret or variable.

## Recovery

Re-run the original failed workflow on its original commit after fixing a transient failure. For a manual run on `main`, enter the exact version in that commit. This can publish an untagged version even without a new bump. An existing tag must point to the same commit. Duplicate package pushes are skipped so a partial upload can finish. Check all three package listings and the GitHub release afterwards.

Never move a release tag or replace published package contents. If the code needs correction, prepare a higher version. To rehearse locally without publishing, run the following from the repository root with .NET 11, clang and zlib headers installed.

```sh
PACKAGE_VERSION="$(dotnet msbuild Hyper/Hyper.csproj -getProperty:Version)" tests/package-smoke/run.sh
```
