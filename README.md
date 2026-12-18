# Moltrax Music

Show the song playing in Spotify for Windows on your own website. A small tray app reads Windows media controls. Your own Cloudflare Worker serves a movable record player with the current track, album art, playback progress and five recent songs.

**Visitors see your listening activity. They can’t change your playback.** There is no Spotify API key, password, audio stream or shared service account.

![The real widget with a sample classical track above an illustrated sunset](docs/images/panel.png)

Try the [example](examples/index.html) locally by serving this repository over HTTP and opening `/examples/`. It uses sample tracks and makes no external requests until you follow a Spotify link.

## Get started

1. Open **Releases** on this repository. Download `Moltrax-Music-Setup-x64.exe` for a Start menu shortcut or extract `Moltrax-Music-Portable-x64.zip`. The Windows runtime is bundled. These files are unsigned. Verify the SHA-256 in the release before running them.
2. Open **Moltrax Music**. Enter the HTTPS address of the website where people will see your music. Save a receiver folder outside your website repository.
3. Install [Node.js 24 LTS](https://nodejs.org/) with npm if needed. Run `Setup.cmd` in the new folder. Confirm your website and the generated Worker name. The script uses the [Wrangler device flow](https://developers.cloudflare.com/workers/wrangler/commands/general/#use-wrangler-login-without-a-local-callback-server). Open the address yourself, verify the code and permissions and choose your Cloudflare account. You need an active workers.dev subdomain.
4. Paste the resulting `https://…workers.dev` address into Moltrax Music. Review the visibility notice, check the consent box and choose **Connect and share**.
5. Choose **Copy website code**. Paste that line before `</body>` on the page and publish it. Start a song in Spotify for Windows. The panel appears when the first song arrives.

Click the record icon by the Windows clock for the code. Right-click it to pause, resume, clear recent songs, update the receiver or disconnect. Start the app manually after signing in to Windows.

## What works

| Source or device | Behavior |
| --- | --- |
| Spotify for Windows, desktop installer or Microsoft Store | Reads a playing session with a title and artist. Artwork and timing depend on the metadata Spotify provides to Windows. |
| Spotify Web Player, browsers, other desktop media players | Ignored. |
| Android, iPhone, macOS, Linux | No sender. Visitors on these devices can view and move the panel in a modern browser. |
| Website hosting | Any HTTPS page where you can add a module script, including a static site. One website origin per receiver. |

The sender targets Windows x64, build 19041 or newer. Keep Windows up to date. Setup uses a Cloudflare account with Workers and Durable Objects. Your account’s [plan and usage limits](https://developers.cloudflare.com/durable-objects/platform/pricing/) apply. A Cloudflare login is required only when deploying a receiver.

## What becomes public

The current title, artist, cover, elapsed time and duration can be public. Five distinct prior tracks remain after playback. The app re-encodes album artwork to a small JPEG. No audio, local music file, computer name or device key is included in the public feed.

Windows can report Spotify ads, podcasts and private sessions. Pause before sensitive playback. Anyone can read or record the public feed over time, including after a link is shared. The website origin limits browser access. It cannot prevent direct requests.

**Pause sharing** stops current activity and keeps the recent list. **Clear shared songs and pause** removes the shared list and its covers. Wait for confirmation. If the app loses its connection, the receiver stops reporting the current song as live after 90 seconds.

## Updates and removal

- To update the desktop app, exit the tray app and run the new installer. Portable users can extract into a fresh folder. The same Windows account keeps its pairing.
- To update the Worker, use **Export receiver folder** and run the new `Setup.cmd`. Keep the original Cloudflare account and subdomain.
- To remove public data, clear the feed while connected and remove the Worker in Cloudflare. Uninstall the Windows app and remove your exported folders. Uninstalling alone leaves the receiver online.

## For developers

See [the widget guide](docs/Widget.md), [build instructions](docs/Development.md), [security and privacy](SECURITY.md) and [release notes](CHANGELOG.md). The project is distributed under the [MIT license](LICENSE). Spotify and Cloudflare are independent services. This project is unaffiliated with them.
