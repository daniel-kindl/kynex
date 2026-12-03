# Kynex

Kynex is a local-first Android workout logger for people who track strength and cardio training.
The [product specification](docs/specifications/kynex-v0.5.md) describes the planned app.
The current project builds a portable .NET library. An Android app is not available yet.

## Build and check

Install the .NET SDK specified in [global.json](global.json). Run these commands from the repository root:

```sh
dotnet restore Kynex.slnx --locked-mode
dotnet build Kynex.slnx --configuration Release --no-restore -warnaserror
dotnet test Kynex.slnx --configuration Release --no-build --no-restore
dotnet format Kynex.slnx --verify-no-changes --no-restore --severity info
```

The solution has no test projects yet. Use the Node.js version in [.node-version](.node-version) to run the repository checks.
The [CI workflow](.github/workflows/verify.yml) lists the checks and their arguments.
The writing check reports the approved v0.5 specification's existing findings separately.
This allowance applies only to the approved text with the bootstrap's dash normalization.

## Contribute

Open an issue for the change. Use a short-lived branch and open a pull request.
Follow dkstack's [version control rules](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/version-control/index.md) and [review rules](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/workflow/review-and-merge.md).

Kynex uses [semantic versioning](https://raw.githubusercontent.com/daniel-kindl/dkstack/v1/versioning/index.md).
See the [changelog](CHANGELOG.md) for changes and the [security policy](SECURITY.md) for private vulnerability reporting.
