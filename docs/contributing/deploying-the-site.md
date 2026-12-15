# Deploying the documentation site to Fly.io

This page is for maintainers of this repository. It describes how the public site in `samples/Site` reaches [hyperwidgets.fly.dev](https://hyperwidgets.fly.dev). Apps that use Hyper don't need any of these settings, and the [hosting guide](../hosting.md) covers what every host needs.

## The workflow builds and deploys one container

The [Demo workflow](../../.github/workflows/demo.yml) builds the Docker image for `samples/Site` and runs `samples/Site/smoke.sh` against it on every pull request. A push to `main` deploys the same image to a single 512 MB Fly.io Machine that listens on HTTP port 8080, as `fly.toml` describes.

## Provision a Fly app and the repository secrets

Run these commands from a checkout, with `flyctl` and `gh` signed in:

```sh
flyctl auth login
app=your-fly-app-name
flyctl apps create "$app"
flyctl tokens create deploy --app "$app" --expiry 2160h | gh secret set FLY_API_TOKEN
gh variable set FLY_APP_NAME --body "$app"
```

The workflow passes `Site__PublicOrigin=https://<app>.fly.dev` to the deployment, so canonical URLs and Open Graph metadata name the live host. The sample keeps its counters and todos in memory, so they reset whenever an idle Machine suspends or a new image deploys.
