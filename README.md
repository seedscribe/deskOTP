# deskOTP

A Windows desktop companion for [andOTP](https://github.com/andOTP/andOTP) — view your TOTP codes from the system tray.

I've been using andOTP on Android for years and wanted a way to quickly access my 2FA codes from the desktop without reaching for my phone. deskOTP reads your andOTP backup files and displays live TOTP codes in a lightweight popup from the system tray. One click copies the code to your clipboard. Your secrets are stored locally in an encrypted file that only your Windows account can access — nothing leaves your machine.

## Features

- Reads andOTP backup files (plain JSON, AES encrypted, GPG encrypted)
- Live TOTP code generation with countdown timer
- System tray app — click the icon to view codes, click a code to copy
- Search/filter entries
- Export backups (plain JSON, AES, GPG)
- Light and dark themes ([Catppuccin](https://github.com/catppuccin/catppuccin) Latte & Mocha)
- Fetches favicons for easy visual identification (optional — sends issuer names to Google and DuckDuckGo favicon services when enabled)
- OTP secrets stored locally using [Windows DPAPI](https://learn.microsoft.com/en-us/windows/win32/seccrypto/cng-dpapi) encryption — only your Windows user account can decrypt them
- Copied codes are automatically cleared from the clipboard after 15 seconds and excluded from Windows clipboard history (Win+V)
- Single standalone executable, no installation required

> **Note:** Only TOTP entries are supported. HOTP and Steam entries in your andOTP backup will be skipped.

## Screenshot

<!-- TODO: Add screenshot -->

## Download

Grab the latest `deskOTP.exe` from [Releases](../../releases). The executable is self-contained — no .NET runtime installation needed.

> The executable is not code-signed, so Windows SmartScreen may show a warning on first run. You can verify the download using the SHA256 checksum provided with each release.

## Build from Source

### Requirements

- Windows 10/11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Run

```bash
dotnet run --project src/deskOTP/deskOTP.csproj
```

### Publish Standalone Executable

```bash
dotnet publish src/deskOTP/deskOTP.csproj -c Release
```

The output is a single `deskOTP.exe` in `src/deskOTP/bin/Release/net8.0-windows/win-x64/publish/`.

## Usage

1. Run `deskOTP.exe` — an icon appears in the system tray
2. Right-click the tray icon → **Open Backup...** → select your andOTP backup file
3. For AES-encrypted backups, enter your password. For GPG-encrypted backups, select your PGP private key file (.asc, .gpg, .key) and enter its passphrase
4. Left-click the tray icon to show/hide the code list
5. Click any entry to copy its current code to the clipboard

Settings (minimize after copy, favicons, theme) are available in the right-click context menu. Only one instance can run at a time.

## Data Storage

deskOTP stores data in `%LOCALAPPDATA%\deskOTP\`:

| File | Contents |
|------|----------|
| `data.bin` | Your OTP secrets, encrypted with Windows DPAPI (tied to your Windows user account) |
| `settings.json` | User preferences (theme, minimize-after-copy, fetch-favicons) |
| `favicons/` | Cached favicon images |
| `crash.log` | Error logs (no secrets are written here) |

**Important:** If your Windows password is forcibly reset by an administrator (not changed by you), DPAPI keys may be lost, making `data.bin` unrecoverable. Always keep your original andOTP backup as the source of truth.

## Roadmap

deskOTP currently reads and re-exports andOTP backups but does not support adding or editing individual entries. Future development may include:

- Adding and editing OTP entries directly
- Secure sync through cloud storage (Dropbox, Google Drive, etc.)
- QR code scanning for adding new accounts

## Credits

deskOTP is inspired by and compatible with [andOTP](https://github.com/andOTP/andOTP), originally created by Bruno Bierbaumer and maintained by Jakob Nixdorf.

## License

[MIT](LICENSE)
