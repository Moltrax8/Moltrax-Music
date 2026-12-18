# Security and privacy

Use a dedicated Cloudflare Worker for each device and website. Treat the public feed and every cover as visible to anyone. Browser origin restrictions do not provide private access.

- The app generates a random 256-bit device key locally. Windows Data Protection protects pairing files for the current Windows user. Keep your Windows account secure.
- The exported folder includes a device fingerprint and website origin. Keep it private. The deploy script uses the official Wrangler CLI in a separate authorization profile, requests account and user read access plus Worker script write access, and attempts sign-out after deployment. Review the account and permissions every time.
- The sender accepts the generated HTTPS workers.dev destination and checks the website origin before authenticating. Redirects are disabled. The receiver compares the SHA-256 fingerprint, bounds incoming data and rejects out-of-window updates.
- The Worker has a public read path and device-only writes. The hosted embed executes JavaScript in your page. If you need full control of that code, use the self-hosted module instead.
- The receiver keeps a single current record and up to five prior tracks. An explicit clear deletes the public list and makes its artwork unreachable through the Worker. People who previously copied the data may retain it.
- Pausing and closing the app do not remove old tracks. Disconnecting or uninstalling removes local credentials. To retire the receiver, remove the script and delete the Worker in Cloudflare.

If a key or device is compromised, remove the affected Worker, pair again and update your site. If setup was interrupted, check the authorized applications in Cloudflare and revoke an unused grant.

Report vulnerabilities privately through the repository’s Security tab if available. Never include real credentials, exported kits, private listening data, device codes or account screenshots in issues.
