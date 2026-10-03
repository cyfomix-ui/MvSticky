# MvSticky Mobile PWA

A read-only Vue 3 PWA for viewing notes transferred by MvSticky for Windows to the user's Google Drive `appDataFolder`.

- Uses a dedicated Google OAuth **Web application** client, never the Windows Desktop client.
- Requests `openid email profile` and `drive.appdata` only.
- Keeps access tokens in memory only.
- Reads the PascalCase v0.3.38 manifest, note, block, and media JSON models.
- Lazily loads media on the detail screen.
- Supports Firebase Hosting, installable PWA behavior, iOS safe areas, dark mode, and update prompts.

```powershell
Copy-Item .env.example .env.local
npm install
npm run lint
npm run test
npm run build
```

Set `VITE_GOOGLE_WEB_CLIENT_ID` in `.env.local`. Never place a client secret in this browser application.
