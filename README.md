# Pin Leaks 1.1.1

If you enjoy what you see here and would like to support me, you can use these links to donate to me: [Ko-fi](https://ko-fi.com/lnrwk), [Buy Me a Coffee](https://buymeacoffee.com/loonerwikif), or [PayPal](https://paypal.me/loonerwikisupport). Thank you for your consideration, and I do hope you enjoy what I did.

<p align="center">
  <img src="Wiki%20tan%20Money.webp" alt="Wiki-tan with money" width="256">
</p>

**Contact LoonerWiki:** [GitHub](https://github.com/LoonerWiki) · [X](https://x.com/loonerwiki) · [Bluesky](https://bsky.app/profile/loonerwiki.bsky.social) · [Telegram channel](https://t.me/loonerwiki) · Discord: `loonerwiki`

Only inflatables get repairable leaks. These include the beach ball, swim ring, orca, crocodile, flamingo, duck and unicorn floats, plus **Swan** and **Stretching Swan** if installed. Regular balloons, hearts and custom character balloons pop as usual, even after tying.

1. Inflate a pool toy. Press **Tab**, choose the **needle**, then click the inflatable. **E**, a short right-click and needles placed in the room work too.
2. Follow the curls of escaping air to the hole. Point near it and press **P** with any tool selected. You can also click **Patch** at the top of the screen to seal the hole nearest the center of your view.
3. A pair of crossed bandages covers the hole. Each press seals one leak. Pump again to replace lost air or helium.

Try poking two different spots on a beach ball. Patch one and watch the other keep leaking. A pin through a patch reopens it. When the inflatable empties, the air wisps stop. If you pump again with a hole still open, the leak resumes.

You can tie a leaking inflatable. The holes and repairs go with it. Tied inflatables shrink until patched or flat. A patch preserves the size left at the time of repair. The game only lets you add gas on the hose. A fresh inflatable starts undamaged. Overinflation still uses the usual burst rules.

## Leak speed

Close the game and edit `BepInEx/config/local.balloonpump.pinleaks.cfg`. Each open hole drains at `ValveFraction = 0.2` by default, one fifth of the open valve speed. Try `0.1` to allow more time to patch or `0.4` for a faster leak. The range is `0.02` to `1`. Up to four holes contribute to the rate. Each inflatable can hold 16 marks; a new hole replaces an old patch when space runs out.

## Install or remove

With the game closed, place `PinLeaks.dll` in `BepInEx/plugins/`. Start your modded launcher. The plugin creates its settings file on first launch. To uninstall, close the game and remove `PinLeaks.dll`.

Tested on the Linux x86-64 Mono build of Balloon Pump Simulator, Unity 6000.5.4f1, with BepInEx 5.4.23.6. No other plugins are required.

On the hose, punctures are surface marks that follow the moving skin. The game handles gas loss through its deflation physics. All parts share one gas supply. The game makes a rigid copy when you tie an inflatable, so the plugin scales that copy and its collision shape as it loses gas. New holes on tied objects use their collision surface and may sit slightly above recessed details.
