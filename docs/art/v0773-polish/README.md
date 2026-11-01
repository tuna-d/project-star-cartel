# v0.7.7.3 polish: mockups and decisions

Design material for spec #407 (tickets #408 to #426).

- `v0773-polish-grilling.md`: every decision from the grilling session, round by round.
- `index23.html`: the mockups in eight tabs. Tabs 1-4 are round 2 (END TURN, Payment Ledger look, Ledger placement, main menu scenes); tabs 5-8 show the chosen options drawn cleanly: Ledger placement C, main menu A filled out, the crew size stepper, and the payment layout animation (playable, with slow motion and Reduce Motion).
- `frames/`: screenshots of the chosen options, for tickets and PR comparisons:
  - `end-turn-thruster-key.jpg`: END TURN Thruster key, ready state (#409)
  - `ledger-glass-slate.jpg`: Payment Ledger Glass slate look (#415)
  - `ledger-table-layout.jpg`: the Table laid out under the Ledger, landscape and portrait (#415, #416)
  - `payment-animation-frames.jpg`: frames of the payment layout animation (#417)
  - `menu-horizon-arena.jpg`: main menu Horizon Arena with the setup panel (#421)
  - `crew-stepper.jpg`: crew size stepper states, in the panel and on a phone (#420)

Open the HTML file through a local web server so the images in `assets/` load, for example `python -m http.server` in this folder. Adding `#tab.option` to the URL opens a tab directly, for example `index23.html#lk.1` or `index23.html#an`.

The backdrops are placeholder art and a v0.7.7.3 screenshot; drawn parts are mockup vectors, not final art.
