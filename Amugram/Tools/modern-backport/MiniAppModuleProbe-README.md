# Mini App module support probe

This local fixture compares an inline classic script with an inline `type="module"` script. Both dispatch the same named DOM event with fixed marker data. It does not contact a server or any Telegram bot after the page is loaded.

## Serve the fixture

1. On the Windows PC, run `Serve-MiniAppModuleProbe.ps1`. It serves only this HTML file and does not use a browser service or install anything.
2. Find the PC's IPv4 address on the same network as the Lumia. The current workstation Ethernet address is `192.168.1.100`.
3. On Lumia 640, open Edge and navigate to `192.168.1.100:8765`. The probe is served at the root path.
4. Wait at least five seconds and capture the full page. Reload once and capture again to rule out a transient load.
5. Press Ctrl+C in the PowerShell window to stop the local server.

The host listens on all PC interfaces at port 8765. Port 80 on this workstation is already occupied by Skype. If Windows Firewall blocks the phone, do not change firewall policy as part of this test; report that the fixture could not be reached. Do not send the link to a bot or publish the fixture. The app Mini App host can use the same URL only when an authorized Web App launch is available; opening it in Edge first tests the same EdgeHTML generation outside Amugram.

## Interpret the result

- Module support is demonstrated when both script status boxes say `executed` and the event status shows two deliveries, one from `classic` and one from `type=module`. The second delivery includes the module's fixed marker in the dispatched event, which the page listener receives.
- If the classic script runs but the module box times out and only the classic event is received, the module script did not execute in that browser context. This demonstrates a module failure for this exact inline test, but does not establish whether other page scripts depend on modules.
- If neither script runs, or the document is not fully rendered, the result is inconclusive. Check that the page loaded and repeat in Edge and Amugram from the same Lumia.

Record which app opened the page, its displayed statuses, and the capture time. The fixture itself makes no claim about full Mini App compatibility.
