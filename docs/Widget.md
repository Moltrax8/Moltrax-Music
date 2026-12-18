# Put the player on a page

After pairing, left-click the tray icon and copy the website code. The generated URL looks like this example.

```html
<script type="module" src="https://your-receiver.example/embed.js"></script>
```

Replace the example address with your own receiver. Include the script only once, near the end of the page. The Worker serves the JavaScript, CSS, public feed and covers. The device key stays on the Windows device.

## Self-host the widget files

Extract `Moltrax-Music-Widget.zip`. Upload `moltrax-music.js` and `moltrax-music.css` to the same directory on your site. Use this version when you want to review and host the JavaScript yourself.

```html
<button type="button" id="bring-back-music" hidden>Show music</button>
<moltrax-music src="https://your-receiver.example/music"
  restore="bring-back-music"></moltrax-music>
<script type="module" src="/player/moltrax-music.js"></script>
```

The optional `restore` button makes the hide action available. Add `compact` to the component to start minimized, or `theme="dark"` or `theme="light"` to pin an appearance. Otherwise the panel follows the page’s `data-theme` or system preference. Use `--music-z` on the host to change its stacking order. Respect the browser’s reduced motion preference. The host page can also set `data-still` on the root element.

Drag the panel with a mouse or finger. The move button also accepts arrow keys and offers four positions. Home resets the position. Escape closes an open menu. Only the position, minimized state and hide preference are kept in local storage. Select the cover to search for the track on Spotify. This opens a separate page.

## Troubleshooting

- **No panel yet** — visit your own `/music` URL. An empty list hides the player. Start Spotify for Windows, play a song and check the tray menu. Reload your website or wait up to 45 seconds.
- **The feed works directly but the site is blank** — compare the browser origin with the website you entered. `www` and the bare domain are different. A local file or HTTP preview does not match the production origin. Check the browser console for a Content Security Policy error.
- **Content Security Policy** — allow your receiver’s exact origin in `connect-src` and `img-src`. For the one-line version also allow it in `script-src` and `style-src`. Do not disable the policy.
- **No artwork or progress** — the Windows media session may omit these fields. The widget shows a record illustration and a link when metadata is unavailable.
- **Cloudflare didn’t deploy** — create a workers.dev subdomain in Workers & Pages. Re-run the exported setup from a writable directory. Approve only your own request. Confirm the same Cloudflare account each time.
- **The device changed** — pair the new Windows account, replace the website code, then delete the previous Worker when ready. Never share a generated receiver folder or a Windows pairing file.
