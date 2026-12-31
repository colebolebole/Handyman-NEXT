# Handyman-NEXT roadmap

Target PC V3.5.0 b16. Electricity comes first. The client asset pack for original models is part of the planned release. Functional tests currently reuse built-in models.

## Verified baseline
- [x] Local server with a real player, unloaded fuel use, relay interruption and cold restart. See relay-results.csv.
- [x] Measure generator capacity, long spans and branching. See research/electricity.md.
- [x] Separate industrial bank, wire tool and meter with provisional workbench recipes.
- [x] Demonstrate branch metering and virtual payments across cold restart in a controlled world.
- [x] Inspect Electric Company and Hybrid Energy Substation in Navezgane without modifying their quest infrastructure.
- [x] Run a real prefab reset in a disposable world. Equipment sharing an edge chunk disappeared on restart. A separate exterior chunk passed.
- [x] Test virtual customer offers, privacy, overload discounts, removal, named plant reporting and account persistence.
- [x] Verify series switches, charging in both update orders, battery depletion with cached and refreshed demand, and generator fuel forecasts at 48 operating points.
- [x] Create and inspect an original HM-07 model with Sculta. Integration into the client pack remains open.
- [x] Verify metering on 100 pairs of trigger states and give both parties a private cost preview before acceptance.

- [x] Verify two simulated paying customers share one bank without cross-billing during overload or reconnection.

- [x] Verify two saved physical customer branches across two cold restarts, including a branch cut before a restart and reconnected after it.
- [x] Tell both parties when billing ends and warn bank owners about low fuel, with delivery held for offline players.

- [x] Pool Handyman-NEXT solar, battery and generator equipment behind a plant switchboard, with honest battery losses.
- [x] Load eight original models at runtime without Unity, including three working lights, and render them in the game engine.

## Development priorities

1. Verify timed activation and actual sensor detection with a player. Compare battery discharge and upstream charging with the normal scheduler.
2. Validate dedicated-server chat, account ownership, crafting, long-wire placement and visibility with a stock client. Test two distinct connected players before treating the economy as multiplayer-ready.
3. Confirm inspection during an actual player quest. The simulator used the running state on the original generator. Extend commissioning to other verified sites.
4. Tune pooled plants in play. Machines now join with the stock wire tool, in chains if wanted, and the cables stay visible. Decide whether generators should be able to charge batteries and whether 40 m suits real plant layouts.
5. Payments use Dukes, paid in advance. The owner chose to shut a line off when the balance runs out, and a server setting turns that off. Tune prices in play: a new meter starts at about 225 Dukes for a real hour at 500 W.
6. Check the original models in a client: placement rotation, collisions, wire attachment, lights switching and distant visibility. Then test joining without the mod. Original icons and the HT-8 transmission pole are built.
7. Breakers are built for switchboard lines and the HP-9 wall panel. The owner chose manual reset. Check hand wiring and ally access to a wall panel with a second player.
   The HP-2 transfer switch is built: own power first, grid as backup. Next in that line is selling spare solar back to the grid, which needs its own price and a meter that counts both ways.
8. Central HVAC works on a test server: air conditioner, heat pump, gasoline furnace, vents and a thermostat, with sealed rooms, leaks, weather-based power use and drift. Each machine has its own start, loop and stop sounds, all original. The owner chose take B for the diesel and furnace. The owner asked to rework the temperature system so this equipment is worth using. A roof now takes 10 degrees off the weather instead of 30, and a powered, comfortable room gives a small lasting bonus. Both are server settings. Machines are now linked by hand with the Duct Tool, ducts are visible and lose air, and buildings and basements hold steadier temperatures. Four seasons set every biome's weather, with patchy snow in the forest in winter. The Duct Tool links in any order. Blasts and smashed ceilings break ducts, and storms bring down long pole lines, unless the server turns that off. Still open: nothing here has been tried with a second player.
9. The Handyman-NEXT Manager app is built: install, update, switch mods on and off, and change roof protection, the comfort bonus, seasons, season length, shut-off and storm damage. Next: more settings as they become worth changing, and a signed download before a public release.

## Much later

- Craftable electric cars and bikes with a home charger. The charger is an ordinary load, so charging shows on the owner's meter and bill.

## Open choices

- Player companies are in scope. Wholesale markets and competing interconnected grids have no agreed rules yet.
- A quest reset can erase an installation. Decide whether sites become protected concessions or rely on service equipment outside the reset area.
- Provisional rates use server power updates. Choose an in-world billing unit after measuring time scaling.
- Decide how rental and permission should work. Customer disconnection is settled: no Dukes, no power.
