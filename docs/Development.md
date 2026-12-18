# Build and verify

Use Node.js 24, the .NET 10 SDK, PowerShell 7 and NSIS 3 on Windows x64. The Windows app embeds the self-service receiver kit. Build it from the repository root.

```powershell
npm ci --ignore-scripts
npm test
npm run check:worker
npm run test:sender
./scripts/Package.ps1
```

`npm run check:worker` compiles the Worker locally. It never signs in or publishes. `node scripts/bundle.mjs` regenerates the embedded receiver kit and the hosted widget from an explicit file list. The app calls this step during each build. `node scripts/icon.mjs` recreates the bundled icon from `assets/music.svg` with Sharp.

The outputs in `dist` are the Windows installer, portable ZIP, widget ZIP and SHA256SUMS.txt. Compare hashes with `Get-FileHash -Algorithm SHA256`. The Windows app is self-contained, as described in the [.NET single-file guidance](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview). The packages include the applicable runtime notices.

You can run **Verify Windows packages** manually in GitHub Actions. It requires a disposable Windows runner. It checks clean install, portable launch, update locking, preservation of local settings during upgrade, removal, simulated pairing and the opt-in interface. It never signs in to Cloudflare or contacts a real music account.

## Layout

- `windows` contains the WinForms interface, media-session listener, thumbnail converter, DPAPI storage and HTTPS sender.
- `receiver` contains the Worker, a single Durable Object and the bounded public projection.
- `setup` deploys a generated receiver folder with Wrangler. The app supplies an origin, randomized Worker name and a one-way device fingerprint.
- `widget` contains the platform web component with a shadow root and companion stylesheet.
- `tests` contains the sender, setup, receiver and Windows checks.

## Timing and resource use

Windows events trigger updates. While a track is playing, a heartbeat refreshes the receiver every 45 seconds. The live lease lasts 90 seconds. A visible widget reads every 20 seconds during playback and every 45 seconds while idle. It pauses requests in background tabs. Artwork is bounded to 192 pixels and 32 KiB. Progress between updates is an estimate.

Use placeholders for examples. Keep pairing files, local Worker configs, exported folders, service URLs, session data and real screenshots out of source control.
