# LG V20 Quick Start (Experimental)

## One-command install

This repository must be public for unauthenticated one-command installation. In Termux, run:

```bash
curl -fsSL https://raw.githubusercontent.com/denisgoksel/Sentinel/main/install-termux.sh | bash
```

The script installs PRoot-Distro in Termux, creates a Debian userland, installs the .NET 10 SDK, downloads the repository source, and starts the minimal ASP.NET Core test page.

Open the local URL printed by the page/API on the phone or another device on the same Wi-Fi network.

## Notes

- Experimental proof of concept; not a production emergency service.
- No router port forwarding is needed for same-Wi-Fi access.
- The app listens on port 8080 on all interfaces inside the Debian userland.
- Android may suspend or kill Termux/PRoot processes. Disable battery optimization for Termux for testing; this is an Android setting and cannot safely be automated by the install script.
- Docker is not used on the LG V20. The same API project can later be packaged in a container for supported hosts.
- The first run needs internet to download Debian packages, the .NET SDK, and source. After installation, the local page itself works without WAN access.
- Confirm the actual device ABI and .NET runtime compatibility before relying on this target.
