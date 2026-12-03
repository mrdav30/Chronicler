# Releasing Chronicler

## Package publishing

Publishing a GitHub release starts the
[NuGet workflow](../.github/workflows/publish-nuget.yml), which validates the
tag and pushes packages through NuGet trusted publishing. Let GitVersion set the
package versions. To retry publishing, dispatch the workflow with the release
tag.

After a successful push to NuGet, the
[Discord workflow](../.github/workflows/github-release-to-discord.yml) posts the
published GitHub release notes and link. Create a webhook for the release
channel and save its URL as the `WEBHOOK_URL` repository secret under **Settings
→ Secrets and variables → Actions**. Republishing a tag with a published GitHub
release can post another announcement.

## Local release archives

From the repository root, with the .NET SDK and the global `GitVersion.Tool`
tool on `PATH`, run:

```powershell
./.assets/scripts/set-version-and-build.ps1
```

The script builds Release and ReleaseLean and writes ZIPs under
`artifacts/releases/`, one per project, target framework, and configuration. For
example, `Chronicler-v1.0.0-netstandard2.1-releaselean.zip` contains the Lean
`netstandard2.1` build of Core.
