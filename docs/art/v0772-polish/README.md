# v0.7.7.2 polish: mockups and decisions

Design material for spec #386 (tickets #387 to #399).

- `v0772-polish-grilling.md`: every decision from the grilling session, round by round.
- `index21.html`: round-2 mockups in six tabs: hand size, Drop Zone, splash, Vault icon, Payment Ledger, main menu. Each tab shows the options; the chosen ones are listed in the decision log.
- `index22.html`: round-3 mockups in three tabs: the emblem set (Eclipse chosen), the main menu with the Command deck panel and its crew-size options (round tables chosen), and the splash preview.
- `frames/`: screenshots of the chosen options, for tickets and PR comparisons:
  - `hand-pip-strip.jpg`: hand size pip strip (#390)
  - `vault-door.jpg`: Vault door icon (#388)
  - `ledger-holo-invoice.jpg`: Payment Ledger holo invoice (#396)
  - `splash.jpg`: splash with the Eclipse emblem (#397)
  - `menu-command-deck.jpg`: main menu scene, title and Command deck panel (#398, #399)
  - `emblem-set.jpg`: the emblem set; Eclipse (B) is the placeholder until the final art lands (art book 9.4)

Open the HTML files through a local web server so the images in `assets/` load, for example `python -m http.server` in this folder. Adding `#tab.option` to the URL opens a tab directly, for example `index21.html#ledger.1` or `index22.html#menu.2`.

The game-screen backdrop in `assets/` is a v0.7.7.0 screenshot; drawn parts are mockup vectors, not final art.
