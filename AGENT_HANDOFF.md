# Handyman-NEXT agent handoff

## Current state

The owner asked for work to resume on 23 December 2026. The interrupted alpha6 trial was replaced by the fresh pair base20261223a, which passed on unchanged code. The two-customer persistence experiment then passed over three boots as shared1. The later build adds pooled plants and original models. Its evidence uses the final_ trials, where the untouched suites ran on the build just before the last model surface change. No player session is scheduled.

Updated 23 December 2026. This is a public alpha for PC. Check `git status --short` and `git log -3 --oneline` before editing. The authoritative source is the working tree and the [main branch](https://github.com/colebolebole/Handyman-NEXT). Keep local edits that have not been pushed. The last tested game was 7 Days to Die V3.5.0 b16, Steam build 27246757. Check the installed version again after any game update.

## What the owner wants

Players should build their own power stations or restore existing ones, form electricity companies and sell power to other players. Electricity comes first. HVAC follows later. Explain why a design choice is needed and distinguish measured behavior from proposed gameplay. The owner prefers automated work that does not need them to join. Coordinate a live player session separately.

Use **Sculta** for original models. Do not use Blender. Aim for realistic, worn 7 Days to Die materials. [HM-07](art/README.md) is the first example. The owner requested Gemini 4 Neon and Helium through Antigravity for parallel work where available. Keep private data, game files and credentials out of external prompts.

## Start here

1. Read [player commands and build instructions](README.md), [roadmap](ROADMAP.md) and [test guide](DEVELOPMENT.md).
2. From the project root in PowerShell 7 run `.\unit-tests.ps1`, then `.\package.ps1`. Packaging builds with the Windows .NET Framework compiler, references the installed game and bundled Harmony, reruns the tests and verifies the archive. Keep syntax compatible with that compiler. The zip also holds the Handyman-NEXT Manager app from `app`, built by `build-app.ps1`. Only its Handyman folder belongs in Mods.
3. This machine uses `D:\SteamLibrary\steamapps\common\7 Days To Die`. Override `-Game` for packaging if needed. The lab scripts have their own game path. Use the same game build on the server and client.
4. For model work run `.\art\build.ps1` with native Sculta 0.4.7. Supply `-Sculta` on a fresh checkout. Inspect the regenerated PNG and GLB before committing. The GLB is separate from the playable package. Unity import, collider, wiring offsets, distance rendering, AssetBundle and client compatibility still need work.

## How the prototype works

- `Handyman/Config` adds three items with stock visuals and provisional recipes. An industrial bank supports six 500 W engines. Preserve its 15,000 buffer and 11,250 refill until new tests justify changing them. Smaller buffers caused wraparound. Named plants group independent circuits. The dispatch planner previews assignments without altering wires.
- `src/HandymanMod.cs` hooks the server power update. Vanilla can skip traversing unchanged lines. Count the cached reading once per powered source update. Only the first service meter on a path bills. Exclude its own 1 W and discount partial draws that left devices off. Never advance power from a reporting command.
- `src/Commands.cs` handles /hm and !hm. `UtilityBook`, `ServiceAgreement` and `Statement` track owner and customer identities, offers (a null customer means anyone may accept) and exact payments in millionths of a Duke. `src/Prepaid.cs` holds paid-in balances, shut-off, automatic company names and the chains of machines wired through each other. `src/MeterGate.cs` stops power at a closed or unpaid meter unless `HmShutOff` is false. Version 1 books are migrated: test credits become zero and the old file is kept beside the new one. The whole downstream branch is the customer's responsibility in this pilot.
- Save files are under the world's Handyman folder. `meters.bin` tracks lifetime totals by position. `companies.xml` holds registrations, projects, balances and agreements. The two files are saved separately. Back up the entire world together. Dirty state flushes every 30 seconds and on shutdown. Accounting can suspend after a save error. Preserve the files and inspect the error before restarting.
- `src/WireTool.cs` runs on every client. It lets the stock wire tool join plant machines, which vanilla refuses, by sending a `wire` request to the server. These wires live in `PlantUnit.Wire`, never in the vanilla power tree, because a vanilla node allows one parent. `DuctView` draws them. Client patches must be listed in `HandymanMod.InitMod`: `PatchAll` only runs on the server.
- `src/Staff.cs` decides who may run a company. A company is known by its owner's player id, so everything that belongs to it stores that id. Ask `UtilityBook.Runs(owner, actor)` instead of comparing ids, and use `PlantOperations.FirmOf` for a machine, because an admin may have placed it. Money, the name and the staff are checked against the owner alone.
- `src/SkillPages.cs` turns on the game's hidden pager on the crafting skill page, only for lists longer than its five rows. The electrician list has nine with our tiers.
- `src/Hazards.cs` watches storms, explosions and destroyed blocks. `hmstorm` in the console drops one line for testing. `HmHazards` false turns it all off.
- `PlantOperations`, `Reports`, `StationWork` and `Restoration` provide owner reports, tracing and commissioning. A quest generator provides evidence of a restart. A separate fueled bank supplies the actual circuit. Keep equipment outside all chunks touched by the quest. [Reset trials](research/restoration.md) explain why one block beyond the building can still be unsafe.

## Reproduce the server evidence

Use fresh trial names. Run one server at a time on port 27955. These commands create disposable unlisted, password-protected, EAC-disabled worlds and quit automatically. Restart reuses the saved fixture and its compiled DLL. Start a fresh pair after changing code. Never connect to a lab world or put Z_Lab or the older probe DLLs in a playable save.

```powershell
$tag = Get-Date -Format yyyyMMddHHmmss
.\test-mod.ps1 -Trial "base$tag"
.\test-mod.ps1 -Trial "base$tag" -Restart
.\test-mod.ps1 -Trial "load$tag" -Suite Dynamic
.\test-mod.ps1 -Trial "site$tag" -Suite Survey
.\test-mod.ps1 -Trial "reset$tag" -Suite Reset
.\test-mod.ps1 -Trial "reset$tag" -Restart
.\test-mod.ps1 -Trial "shared$tag" -Suite Shared
.\test-mod.ps1 -Trial "shared$tag" -Restart
.\test-mod.ps1 -Trial "shared$tag" -Restart
.\test-mod.ps1 -Trial "pool$tag" -Suite Pool
.\test-mod.ps1 -Trial "pool$tag" -Restart
.\test-mod.ps1 -Trial "breakers$tag" -Suite Breakers
.\test-mod.ps1 -Trial "breakers$tag" -Suite Breakers -Restart
.\test-mod.ps1 -Trial "climate$tag" -Suite Climate
.\test-mod.ps1 -Trial "climate$tag" -Suite Climate -Restart
.\test-mod.ps1 -Trial "models$tag" -Suite Models -Graphics
.\test-mod.ps1 -Trial "screens$tag" -Suite Screens -Graphics
.\test-mod.ps1 -Trial "show$tag" -Suite Plant
.\test-mod.ps1 -Trial "show$tag" -Restart
.\verify-mod.ps1 -Integration "base$tag" -Dynamic "load$tag" -Survey "site$tag" -Reset "reset$tag" -Shared "shared$tag" -Pool "pool$tag" -Models "models$tag" -Screens "screens$tag" -Show "show$tag" -Breakers "breakers$tag" -Climate "climate$tag"
```

The verifier refreshes selected text under research. Review the diff before pushing. Its defaults refer to ignored local runs. Other machines need fresh trials. Keep run, dist, personal saves, credentials, raw logs, game binaries and extracted game assets out of Git. Verify the destination remains private before publishing any authorized update.

## Evidence and limits

The original [relay trial](relay-results.csv) used a real player, unloaded chunks and a restart. Later alpha labs call native power methods directly with no players. [Electricity tests](research/electricity.md) cover generator limits, long spans, fuel cutoff, battery charging and trigger pairs. The price preview was tested with simulated player identities. [Dynamic results](research/dynamic.txt) and [restart results](research/integration.txt) are selected evidence. Synthetic traversal sizes are lower bounds. Two 100 m links created by the lab do not establish that a player can place or see them at all view distances.

## Pooled plants and models

The owner asked for combined sources, original models and new lights, and wants stock equipment left exactly as it is. Only blocks accepted by `HandymanMod.PlantBlock` can join a plant.

- `src/PlantPool.cs` runs switchboards. `Prepare` must run before the meter prefix in `SourceTick`, because it decides whether demand is measured again. `src/PoolMath.cs` holds the unit tested arithmetic.
- `src/GridModels.cs` loads GLB files from Handyman/Models. Read [the model notes](art/README.md) before adding one. Item and block `Extends` does not copy `effect_group`. A cell without it silently has no quality and half the output.
- The Models suite with `-Graphics` renders in the real engine without a client. Use it before asking the owner to look.
- Machines span several blocks. Commissioning rejects one whose neighbouring blocks touch a reset chunk.
- A lab server uses 2 GB or more. Run one at a time unless there is clearly room for two. `-Port` allows a second.

## Notices

`src/Notices.cs` stores up to ten messages per account in companies.xml. `HandymanMod.Update` polls registered banks and spawned players every two seconds. Agreement endings notify everyone except the player who caused them. Low fuel warns once per tank, and only a refill rearms it, so a fluctuating load does not repeat it. The fields are optional, so older books still load. Real chat delivery after a rejoin has not been seen in a client.

## Screens and moving instruments

`src/Panel.cs` builds pages and handles buttons on the server, `src/Network.cs` carries them, and `src/Console.cs` is the client window. Permission checks stay in Panel. `art/screens.py` writes the window XML. `src/GridMotion.cs` moves needles, lamps and engines.

## Lessons from the first real client

- The game never saves who placed a power source. `GetOwner` is empty after a chunk reloads. Use `PlantOperations.OwnerOf`, which falls back to the owner recorded in companies.xml. Server suites missed this because they set the owner themselves. The Plant restart covers it.
- Lights that look right in the Models photos can be several times too bright in the world.
- Cacti and boulders live in DecoManager. Clearing blocks leaves them standing.
- `play.ps1 -Photo` is the quickest way to see a change in the actual game. Ask before running it while the owner is at the PC, and never while their own game is open.

## Breakers

The owner asked for breaker panels and chose manual reset after a trip. src/BreakerBook.cs holds the saved records and the trip timing. src/Breakers.cs enforces them. PlantPool.Send feeds switchboard lines through `Breakers.Feed`, and a prefix on `PowerItem.HandlePowerReceived` does the same for the HP-9 wall panel. The BranchDraw prefix must run before that one or meters misread the panel. Trips are checked before each source update is measured, because a trip has to force a fresh traversal. A record belongs to one feeder and one line and is dropped when the wire goes.

If accounting is suspended, breakers keep their last known state. Breakers never act on unpaid bills. Automatic disconnection is still the owner's decision.

## Transfer switch

The owner asked for homes that run on their own power and use the grid only when that runs out, in the order real homes use: sun, batteries down to a reserve, grid, then generators. `OffGrid` on a switch puts generators before the grid. src/TransferBook.cs holds the saved records and `TransferMath`, which decides without game code. src/Transfer.cs moves the house by really re-parenting the switch, so meters, breakers and pools need no special cases. src/TransferPage.cs fills the screen, lamps and lever.

- The game never tells an old source that a child left. `Hook` marks the old parent changed first, or the old meter keeps billing.
- The resting input exists only in our book. Clients see its wire through the plant cable list. Breaker records are keyed by panel and line, so both feeders keep theirs, and `Breakers.Prune` skips resting lines.
- A metered path is GRID and anything else is HOME. A second wire of the same kind takes the free side.
- A wall block has no power item until a wire first touches it. Use `Transfer.Gone` before forgetting an owner and `Transfer.Ready` before wiring. Labs that call `InitializePowerData` themselves hide this, so `play.ps1 -Photo -Only switch` hangs the boxes by hand in a real client.
- The stock wire tool can fire twice for one press. One press cuts one wire, and a repeated connection just confirms.
- The show plant computes block support after building and asks the game's physics whether anything would fall. Before that its cabin came down when something was hung on it.
- `Until` and `Lasts` give the times on the screens. tests/Transfer.cs checks each one against a minute of real use.

## Climate control

`src/ClimateBook.cs` holds the rules without any game code: heat loss, unit output, sharing and saved records. `src/Climate.cs` reads the world: it floods a room from its vent, checks doors and gaps, reads the biome weather and sets each unit's `RequiredPower`. Equipment joins the nearest thermostat of the same owner within 30 m.

- The stock game computes body temperature on each player's client. `NetPackageHmAir` sends the room temperature and `Air.Weather` adjusts `PlayerEntityStats.GetOutsideTemperature`. That patch must stay in the client patch list in `InitMod`.
- The owner asked to rework the temperature system so equipment is worth using. `Air.Weather` also transpiles that method: the stock 30 degrees of shelter (two constants) become `Air.Roof()`, 10 by default. If the game changes the method it logs a warning and leaves stock protection in place.
- `HmShelter` and `HmComfort` are properties of `hmThermostat`, because servers send blocks.xml to clients. The server uses the same number for rooms without power.
- The player feels whichever is closer to 70, shelter alone or the room. Climate control can only help.
- `hmComfort` (buffs.xml) needs 30 s in a room `Climate.Restful` accepts. The player's own client adds it.
- A frozen cabin takes about three minutes to warm with a furnace and five with a heat pump. `PerVent`, `Mass` and the 90 in `Need` set that. Change them together and check starts per ten minutes.
- When supply is short only the hungriest unit gives way. With a furnace burning it rests. Without one it runs gently (`State.Cap`) and tries for more at growing intervals.
- Joined rooms are mixed once, by volume, for every vent in the new space. Players are told when they leave a conditioned room, and `Air.Reset` clears client state between worlds.
- Refuelling trusts the client's gasoline count, because the game keeps backpacks on the client. Only the owner and allies can fill a furnace.
- Units on standby are silent and still. `GridMotion.Poll` decides that from the load.
- Nothing joins a thermostat by itself. `ClimatePart.Link` holds a unit's thermostat or the unit or vent feeding a vent, and `UtilityBook.Match` decides what two picks mean. `DuctRoute` is a price-based path search with no game code. `Climate.Price` prices each block. `DuctView` draws ducts on clients from `NetPackageHmDucts`, sent only when they change.
- `ItemActionHmDuct` is the tool. It asks through `NetPackageHmAsk` with page `duct` and shows the answer as a tooltip.
- Rooms drift toward `ClimateMath.Rest`: walls feel `Natural` (a slow biome average, then the ground at 58 with depth) and gaps feel the true weather.
- `Seasons.cs` holds the calendar without game code. `Outdoors.cs` replaces the result of `BiomeWeather.CalcGlobalTemperature` on the server. The game itself turns rain to snow at 32 and sends the result to clients. Viewer event weather keeps stock numbers.
- `Ground.cs` whitens the forest on clients. It adds one snow layer to `VoxelMeshTerrain.msProcData` before materials are made, and moves its noise range so patches grow with the cover the server sends. Mask columns are snow, forest, burnt forest, wasteland, then desert in the second set. The table is a shared asset, so `Ground.Reset` must restore it when a world closes.
- `Frost.cs` frosts plants. It paints copies of their textures with `Hidden/Internal-Colored`, whose blend modes leave alpha alone. Forest-only models change their shared material. Oaks also grow in the desert, so each oak in the forest gets a twin material that is never destroyed. Grass is one mesh per map section and shares one atlas, so forest sections get a copied material.
- Owner's decisions: snow in the forest and snow biomes only, never in desert, wasteland or burnt forest. Snow must build up in patches, not switch on.
- A door counts as a wall while it is closed. Closed doors look open to `WaterFlowMask`, so `Climate` asks the door itself.
- `Climate.Reset` throws unless exactly five blocks carry `HmClimate`.
- `src/Sounds.cs` follows a machine's `Activated` child. Flames in the furnace need the game's additive particle shader. The Models suite logs which one it found.

## Next

A session with a second player. The project is open source under Apache 2.0. The website lives in docs and its pictures come from `art/site.py`. Item icons come from the Icons suite and art/icons.py. src/Lines.cs keeps lines on HT-8 poles in view on clients. The owner rejected the first draft sounds and approved the current ones, take B for the diesel and furnace. `play.ps1 -Photo -Only '^w_'` runs a live hot and cold test on a real player. Electric cars and bikes with home charging are wanted much later.

## Next decisions

Keep the currency, billing clock, automated disconnection, pooled generation and restoration rights open. Ask the owner before introducing irreversible economy or world changes. The owner approved starting HVAC on the rules described above. The next live test should use a separate playable disposable world with only the packaged mod and stock dependencies. Follow the checklist in DEVELOPMENT.md for a clean client, then two distinct users. Verify actual placement ownership, private messages, a capped agreement, leaving the area, disconnect, cold restart and a real Restore Power quest.
