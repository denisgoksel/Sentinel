# LG V20 Quick Start (Experimental)

## One-command install

In Termux, run:

```bash
curl -fsSL https://raw.githubusercontent.com/denisgoksel/Sentinel/main/install-termux.sh | bash
```

The installer prepares Debian under PRoot-Distro, installs the .NET 10 SDK, downloads the API, installs the `sentinel` command, and starts the server.

## Port selection and commands

SENTINEL checks these ports in order and selects the first one it can bind: `8080`, `8081`, `8090`, `8181`, `8888`, `9000`, `10080`.

The installer prints the selected port and the phone's local IP addresses. The web page also displays the selected port and LAN URLs.

In a new Termux session, use:

- `sentinel status` — show whether SENTINEL is running and its port.
- `sentinel start` — start SENTINEL if stopped.
- `close sentinel` — stop SENTINEL.

Stopping SENTINEL releases its listening port. Android may still suspend or kill Termux/PRoot processes; disable battery optimization for Termux during testing.

## Notes

- Experimental proof of concept; not a production emergency service.
- No router port forwarding is needed for same-Wi-Fi access.
- Docker is not used on the LG V20. The same API project can later be packaged in a container for supported hosts.
- The first run needs internet to download Debian packages, the .NET SDK, and source. After installation, the local page itself works without WAN access.
- Confirm the actual device ABI and .NET runtime compatibility before relying on this target.
