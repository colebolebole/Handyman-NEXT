# Handyman-NEXT

Based on [Handyman](https://github.com/bladestech/HandymanMod) by bladestech, who made the original mod, its models, sounds and screens. Handyman-NEXT adds company admins, a clean equipment finish, a digital thermostat and duct fixes.

Build the power company, then survive the winter. Handyman-NEXT is a free mod for **7 Days to Die** on Windows PC (V3.5.0 b16).

[![A power plant lit up at night in the desert](docs/media/share.jpg)](https://bladestech.github.io/HandymanMod/)

**[See the original website](https://bladestech.github.io/HandymanMod/)** for photos, machine sounds and a plant you can try.

- **Power plants:** join generators, solar arrays and batteries behind one switchboard. Sunlight goes first, engines last.
- **A grid to sell from:** transmission poles, meters, breakers that trip, and customers who pay you in Dukes.
- **Heating and cooling:** furnaces, heat pumps, air conditioners, thermostats and ducts. Rooms leak through gaps and open doors.
- **Seasons:** every biome has its own summer and winter, with snow that settles in patches in the forest.
- **Original models, sounds and screens.** Stock equipment keeps working as it always has.

> **Early alpha.** Use a new world or keep a backup. It passes automated server tests and works in single player, but nobody has joined with a second player yet. Selling power moves real Dukes, so try it with people you trust first.

## Handyman-NEXT Manager

Extract the whole zip anywhere and open **Handyman-NEXT Manager.exe**. It needs nothing installed beyond Windows itself. Keep it beside its Handyman folder. That folder, the DLL and the save folder keep the short name, so worlds made with the original mod still load.

- It finds the game and the dedicated server through Steam. Use **Choose…** for a copy somewhere else.
- **Install** puts the mod in the game. **Update** replaces it and keeps your settings.
- Each mod has a switch. A switched off mod moves to a folder named `Mods switched off` and comes back unchanged. The Harmony mod that ships with the game stays on.
- **Add a mod…** installs any other mod from its zip, or drop a zip or folder on the window. Mods can run any code on your PC, so only add ones you trust.
- The settings are roof protection, the comfort bonus, seasons and season length. They apply the next time the game or server starts. In multiplayer the server's settings count for everyone.
- **Play** saves your settings and starts the game without anti-cheat, which mods with code need.

Close the game before installing or switching mods. The app is unsigned, so Windows may warn about it the first time.

## Install on a test server by hand

1. Stop the server. Keep an independent backup of the world before experimenting with new block IDs.
2. Extract the Handyman folder into the dedicated server Mods directory, next to the stock 0_TFP_Harmony folder. Check for Mods/Handyman/ModInfo.xml and Mods/Handyman/Handyman.dll. Leave the experiment folders outside Mods.
3. For the tested setup use a private, password-protected server with EACEnabled set to false. Check for `[Handyman] Meters ready` in the server log.
4. Join with the matching PC build. Every client needs the same Handyman folder in its own Mods directory and must start without EAC, because the mod loads its models with code. A client joining this alpha still needs verification.

Remove the mod only with the server stopped. Restore the pre-mod save if you need to return a world to vanilla. Do not delete the utility files to clear a bill.

## Build a circuit

Craft the equipment at a workbench. Recipes unlock with the game's own electrician skill, which rises as you read its magazines:

| Skill | Unlocks |
| --- | --- |
| 10 | Bulkhead light, vent, thermostat, Duct Tool |
| 20 | Furnace, breaker panel, high bay and yard lights |
| 30 | Switchboard, industrial generator, service meter, transfer switch, transmission pole and wire tool |
| 40 | Solar array, air conditioner, heat pump |
| 55 | Battery bank and Grid Cells |

The Electrician page of the skills window lists these under the stock tiers. Use its page arrows to see them all. In a world with crafting skills turned off, everything is unlocked from the start.

Some recipes consume the matching stock item plus parts. Every placed machine has an original model, and every item has an icon made from its model. Stock generators, solar banks and batteries keep their stock behavior and cannot join a plant.

| Device | Use |
|---|---|
| Industrial Generator Bank | Add up to six engines and fuel. Each engine supplies 500 W. Peak output is 3,000 W with all slots filled. |
| Plant Switchboard | One per plant. Combines every source wired to it within 40 m and feeds up to nine lines. |
| Grid Solar Array | Up to 600 W in full daylight with six top quality solar cells. Covers 3 x 3 blocks. |
| Grid Battery Bank | Up to 1,200 W from six top quality Grid Cells. Returns 80% of the energy it takes in. |
| Transfer Switch HP-2 | Mounts on a wall. Runs a house on its own power and moves it to the grid when that runs low. Uses 1 W. |
| Breaker Panel HP-9 | Mounts on a wall. Splits one line into nine, each with its own breaker. Works on any circuit, stock generators included. Uses 1 W. |
| Transmission Pole HT-8 | Lattice mast that carries a line eight blocks up. Pair it with the Transmission Wire Tool for spans up to 100 m. Its lines stay in view and sag. Stock wires still show only with a wire tool in hand. Uses 1 W. |
| Thermostat TH-1 | Wall control for a whole home. Its screen shows the room, the target and whether it is heating or cooling. Runs the units linked to it with the Duct Tool, up to 30 m away. Needs no power wire. |
| Supply Vent HV-2 | Keeps the room it hangs in comfortable. One per room, more for big halls. Gets its air through a duct. |
| Duct Tool | Links climate units, thermostats and vents in any order. Repairs broken ducts. |
| Air Conditioner HC-5 | Cooling only. Goes outdoors on a power wire. Up to 800 W, about 1,000 W in a heat wave. |
| Heat Pump HH-7 | Heats and cools. Goes outdoors on a power wire. Up to 700 W, about 900 W in extreme weather. Weaker in hard frost. |
| Gasoline Furnace HF-4 | The strongest heat. Burns gasoline and needs up to 60 W for its fan. |
| Bulkhead, High Bay and Yard Lights | 6 W, 14 W and 30 W. Wall, ceiling and four block pole. |
| Transmission Wire Tool | Start at the generator and connect to a relay or service meter. Try a short span before a 100 m run. Both endpoints must be available to the player during placement. |
| Electricity Service Meter | Mounts on a wall. Have the future supplier place it. Connect supply to the meter and then wire the customer's loads downstream. Meter overhead is 1 W. |

### Combine sources in one plant

1. Place a switchboard and build generators, solar arrays or battery banks within 40 m of it.
2. Hold the game's wire tool. Click a machine, then the switchboard. Either order works, and you can click any part of a large machine.
3. To save wire, chain machines: click one that is already connected, then the next.
4. Wire your lines from the switchboard to lights, panels, poles and meters.

The first wire names the plant and your company for you. You can rename the company on its page. The switchboard screen shows load, what each kind of source supplies and battery charge. Its **ADD** button wires up machines standing nearby.

The wire tool's other button removes a machine's wire. Machines chained behind it are cut off too, and the same happens when a machine is destroyed. **REMOVE** on the switchboard screen takes one machine out and keeps the ones behind it connected.

The plant uses solar power first, then batteries, then generators. Generators left on cost no fuel until the others fall short, so they work as backup. Spare solar power charges the batteries. Generators do not charge them. Wiring a line directly to a source takes that source out of the pool until the wire is removed.

### Run a company together

Open COMPANY on any Handyman-NEXT screen, or type `/hm`, and press **ADMINS**.

- Pick someone who is online and press **ADD ADMIN**. **REMOVE** takes them off again, online or not. A company can have 20 admins.
- Admins can work the switchboards and breakers, add and remove machines, price and sell lines, and end agreements. They also get the company's messages about trips, low fuel and customers.
- The Dukes, the company name and the list of admins stay with the owner. Sales are always paid to the owner. An admin sees what the company sold, but not what the owner buys.
- You can own one company and help run any number of others. **WORK HERE** picks the one you are working for. New plants, breaker panels and meters you place belong to it. **LEAVE** gives up the job.
- An admin can wire their own machine into the company's plant. It leaves the plant again when they do. Fuel and slots follow the game's own ownership and locks.
- Chat commands: `/hm admins`, `/hm admin add <player number>`, `/hm admin remove <list number>`, `/hm work <company>` and `/hm leave <company>`.

Homes are separate: thermostats, vents and transfer switches still answer to their owner and the owner's allies.

### Breakers

Every line leaving a switchboard or a breaker panel has its own breaker. Open the panel, or press BREAKERS on the switchboard screen.

- Turn a line on or off, name it, and pick a limit from 50 W to 5,000 W. New lines have no limit and never trip.
- A line that stays above its limit for about three seconds of power updates trips. Everything behind it goes dark and the other lines stay on. Short surges are ignored.
- A tripped line stays off until someone presses RESET. It trips again if the load is still too high.
- The owner gets a private message naming the line and its load. If the line fed a paying customer, the customer is told too. Nothing is billed while a breaker is off.
- A switchboard answers to its owner and the company's admins. The owner's allies can also work a wall panel.
- If the supply itself is too small, the last lines go dark without tripping, and the screen says there is not enough power left.

Breakers react to overloads only. The service meter handles customers who run out of Dukes.

### Your own power first, the grid as backup

A Transfer Switch HP-2 lets a house make its own power and buy only when it runs low.

1. Hang the switch on a wall and wire your house, or its breaker panel, to it.
2. With the stock wire tool, run one wire to the switch from your own switchboard and one from the service meter that sells you power. It works out which is HOME and which is GRID. A single stock generator, solar bank or battery bank also works as HOME.
3. Press E on it to see both supplies, what the grid cost today, and how long everything lasts.

On AUTO it uses the sun, then batteries down to a reserve, then the grid. Generators run only when the grid is down. The reserve starts at 20% and is kept for that moment. The house returns to its own power when the batteries are 30 points above the reserve, or as soon as the sun can carry it. Press CHANGE to run generators before buying from the grid.

- HOME and GRID hold the switch on one side until you press AUTO. A held switch does not move, even if that side goes dark.
- When the grid fails, runs out of paid Dukes or has its breaker opened, batteries take over within a second. A generator needs about five seconds.
- You are billed only while the house is on the grid.
- The whole house moves at once. For partial backup, put only the important lines behind the switch.
- The lamps show which side has power to give. The lever shows which side is in use.
- The cut tool removes the grid wire first, then the home wire.

### Time left

Screens show how long things last at the present load: batteries until empty or until they move you to the grid, batteries until full, generator and furnace fuel, and prepaid Dukes. The times are real hours and minutes, not game time, and they change with your load and the sun.

### Central climate control

1. Hang a thermostat, and a vent in each room you want comfortable. Rooms need walls, a roof and closed doors, up to 1,500 m³.
2. Place an air conditioner or heat pump outdoors, or a furnace anywhere, and wire it to power.
3. Hold the Duct Tool and click the units, thermostat and vents that belong together, in any order. Vents can be chained, and vents linked before there is a unit get their ducts when it joins. The other mouse button removes every link on a machine. Links reach 30 m.
4. Press E on any of them. The screen shows every unit and room, what each one needs, and the watts in use. Set 50 to 90°F and a mode: auto, heat, cool or off.
5. Fill a furnace from its screen while carrying gasoline and standing next to it.

Ducts leave a furnace or heat pump through its lid and an air conditioner through its back. They find their own way along ceilings and through walls, and everyone can see them. Every metre loses a little air, and duct under open sky loses about six times as much. Picking a thermostat and then a vent runs the duct from the nearest unit on that thermostat. Units on one thermostat share all its ducts. Ducts do not block movement.

Explosions tear ducts, and a duct falls when the block it hangs from or runs through is smashed. Vents behind the break get no air. The screen says which room is affected. Click the vent with the Duct Tool to repair it.

Power use follows the weather, the size of the rooms and how leaky they are. An open door can more than double it. Without power a home slowly drifts back to the temperature outside. Above 25°F the heat pump runs first and a furnace helps when it falls behind. Below that the furnace runs first. On a small supply the units run gently: one ordinary 300 W generator bank can keep a cabin comfortable, it just takes longer. The owner's allies can use the controls too.

When a room has a gap, the thermostat screen says where the air escapes, for example "4 m south".

### Seasons

The world starts on the first day of summer. Autumn, winter and spring follow, seven game days each. Every biome has its own yearly range, nights are colder than days, clouds even out the day, and storms bring their own change.

| Biome | Middle of summer | Middle of winter | When it is cold and wet |
|---|---|---|---|
| Forest | about 72°F | about 27°F | Rain turns to snow at 32°F and settles on the ground |
| Snow | about 32°F | about 6°F | Always snow |
| Desert | about 92°F | about 54°F | Never snow |
| Burnt forest | about 80°F | about 38°F | Never snow |
| Wasteland | about 82°F | about 38°F | Never snow |

These are daily averages. A desert afternoon in summer passes 105°F. Snow on the forest floor builds up over a few hours of snowfall and melts in mild weather. Grass, shrubs and trees there frost over with it. Admins can type `hmseason` in the console to see the season, or `hmseason winter` to change it.

### Indoor temperature

In the stock game a roof and walls take 30°F off the weather, so heating and cooling are never needed. With this mod they take off 10°F. Buildings also change slowly: a cold night or a heat wave is felt less inside, and it takes about a game day to get used to new weather. The deeper a room is below the ground around it, the closer it stays to 58°F, summer and winter. This applies to every building in the world, on every player.

| Weather outside | Stock, indoors | This mod, indoors | What it means without other protection |
|---|---|---|---|
| Forest, 65 to 80°F | 70°F | 70°F | Comfortable |
| Snow, 25°F | 55°F | 35°F | Cold |
| Hard frost, 12°F | 42°F | 22°F | Freezing |
| Desert, 105°F | 75°F | 95°F | Hot |

The stock game starts hurting below 50°F and above 85°F. Its cold and heat penalties are unchanged, and so is the protection from campfires, coffee, clothing and armor. A campfire still adds 20°F against the cold, enough down to about 20°F. Hard frost also needs warm clothing, a hot drink or real heating.

Thirty seconds in a room between 64 and 76°F, kept there by a powered unit, makes you **Comfortable**: stamina returns 10% faster and costs 20% less food and water. It lasts ten minutes after you leave. Mild weather alone does not earn it.

You get a message on screen the day before each season starts and again when it arrives.

The Handyman-NEXT Manager app changes the settings below for you. By hand, set `HmSeasons` to false on `hmThermostat` for the stock temperatures, and `HmSeasonDays` from 1 to 100 for the length of a season. The other settings sit there too, in `Handyman/Config/blocks.xml`. `HmShutOff` set to false lets power flow to customers without Dukes, and `HmHazards` set to false stops storms and blasts from breaking lines and ducts. Set `HmShelter` from 0 to 30, where 30 is the stock rule, and `HmComfort` to true or false. Restart the server after a change. Players receive the settings when they join, but they need the mod installed.

### Long lines and storms

Storms can bring down a line between transmission poles. Spans under 20 m always hold. A 100 m span has about a one in five chance in each storm, and each supply loses one line at most. You get a message saying which one. Reconnect it with the Transmission Wire Tool.

### Without a switchboard

For a multi-bank station, register each bank under one plant name. Each bank supplies its own circuit. For instance, a workshop and a residential feeder can run from different banks at the same plant. The operator report sums the readings. Spare capacity cannot flow between lines.

The server measures downstream draw in W-updates. One 7 W light over 100 electrical updates produces 700 W-updates. This is a simulation counter. It does not represent real-world watt-hours. Vanilla can debit partial power on overloaded branches even when a device stays off. The meter tracks the raw draw and discounts partial allocations to unpowered ordinary loads from the bill. Keep one meter per customer branch. Only the first meter on a path records usage. Downstream meters are ignored. For best results connect the meter directly to a generator or through ordinary relays.

## Restore service at an existing company

This pilot records a witnessed restart and an exterior circuit. It keeps the original quest machinery available for future quests. It grants no free energy, land ownership or exclusive concession.

The REPORT button on the company page does steps 2 and 4 for you. The commands below do the same with more detail.

1. At the Electric Company use `/hm survey` to see the full rectangle of chunks touched by the site.
2. During a Restore Power quest restart the existing generator. Stand within five metres of the running machine and enter `/hm inspect`. The prototype checks the machine state. It does not award quest credit or verify who turned it on.
3. Build your industrial bank outside the reported chunk rectangle, within 100 m of the site boundary. Place the service meter and its load outside too. Avoid overlapping other quest areas. Register the bank with `/hm bind West`, or wire it to a switchboard.
4. Wire the bank directly to your meter and then to a powered device. Supply fuel, fit an engine and turn it on. Use `/hm commission` beside the bank.
5. Check `/hm site 1` from anywhere. A disconnected load or stopped bank takes the service offline. Unbinding releases the association.

The initial survey found a quest generator at Electric Company in Navezgane. The substation contains decorative transformers and supports survey only. Commissioning checks the bank, one directly connected meter and its first powered downstream device. It cannot protect the rest of the circuit from quests.

## Sell power

1. Put a service meter on the line you want to sell, then wire the customer's loads behind it. Whoever places the meter is the supplier.
2. Press E on it, set a price and press **PUT UP FOR SALE**. The line turns off until someone signs up.
3. A customer opens the same meter, adds some Dukes and presses **SIGN UP**. They can set a spending limit first. Nobody has to be online at the same time. To sell to one player only, pick their name instead of Anyone.

Customers pay in advance. Dukes leave the pack when they are added and are spent as power is used. Suppliers take their earnings out on the company page. A new price starts at about 225 Dukes for an hour of real time at 500 W.

When a balance runs out, the line behind the meter switches off. It comes back within seconds of paying. Both sides get a message, and the customer gets one earlier, at about half an hour left. When an agreement ends, the line stays off until someone signs up or the supplier turns it on at the meter.

Worlds from version 0.1.0 started everyone with 1,000 test credits. Those are not turned into Dukes, and balances start again at zero. The old account file is kept as `companies.xml.credits`. Agreements carry over, so customers need to add Dukes to keep their power on.

The game trusts each player's own PC about what is in their pack, for this mod as for the rest of the game. Play with people you trust.

Billing covers everything wired behind the meter, so give each customer their own meter and protect the wiring. Everything below can be done on the screens. The commands are for people who prefer chat. Use `!hm` if the chat box reserves slash commands.

| Command | Purpose |
|---|---|
| `/hm account` | Read your current player number and balance. Give the number to the supplier. |
| `/hm statement` | Read total sales, purchases, balance and active customer and supplier counts. |
| `/hm company NorthGrid` | Rename your company to a unique name of 2 to 24 characters. |
| `/hm bind East` | Register the nearest Handyman-NEXT machine you own under the plant East. Repeat beside each bank. |
| `/hm plants` | List your first ten plant names. |
| `/hm plant East` | Check generation, fuel and availability, including remote banks. |
| `/hm bank East 1` | Read position, fuel, remaining updates at the current load, wires and spare capacity. |
| `/hm plan East 1200! 600 80?` | Preview three new feeder loads in watts. Priority goes to critical loads marked !, then ordinary loads, then optional loads marked ?. |
| `/hm unbind` | Take the nearest machine out of its plant. Machines chained behind it stay connected. |
| `/hm meter` | Read current draw, delivered watts, and lifetime totals for the nearest meter. |
| `/hm trace` | Trace upstream links and check for a disconnected line, empty tank or missing generation capacity. |
| `/hm survey` | Identify a known utility POI and its reset bounds. This leaves quest machinery untouched. |
| `/hm offer 171 5` | Offer player 171 a rate of five Dukes per million W-updates. Both players must be online for an offer. |
| `/hm list` | List recent agreements. Use `/hm list 2` for the next page. |
| `/hm show 1` | Inspect agreement 1, its rate, usage and total paid. |
| `/hm usage 1` | Preview the current load and projected cost for 1,000 updates on a pending or accepted agreement. |
| `/hm accept 1` | Customer accepts agreement 1. Only subsequent consumption counts. Use `/hm accept 1 25` to cap total spending on it at 25 Dukes. |
| `/hm cancel 1` | Either party ends agreement 1. |

The planning command makes no wiring changes. It fits up to nine proposed circuits across up to six registered banks. It reserves current measured draw and existing wire slots, ignores offline banks and keeps each proposed feeder on a single bank. Include all relay and meter overhead in your proposed wattage. Variable loads can change after the preview. Bank numbers follow registration order and can change on removal.

Only the seller and customer can preview an agreement. A 7 W lamp at seven Dukes per million W-updates would cost 0.049 Dukes over 1,000 updates. The preview uses the last measured load and excludes partial draws that left devices off. It does not reserve a price or limit consumption. A cancelled contract no longer gives access to remote readings.

When an accepted contract draws power, the server moves exact millionths of a Duke from the buyer to the seller. A balance never goes below zero. A spending limit ends the agreement when it is reached. A meter removed by normal block destruction closes the contract. The cumulative location counter survives replacement. A new customer starts a new agreement with zero billed usage.

### Notices

The server sends a private chat message when something needs attention. There is no command to run. Notices are saved with the account and arrive after the next spawn if the player was offline. Each account keeps its latest ten.

- The supplier hears when a customer accepts an offer.
- Both parties hear when an agreement stops because of a spending limit, an empty balance or a removed meter. If either party cancels, the other is told. A customer is warned before their balance runs out, and both hear when the line switches off.
- The owner of a registered bank is warned once when about 2,000 updates of fuel remain at the current load, and again if it runs dry. At the game's nominal 0.16 second interval that is a little over five minutes. A refill rearms the warning. A sudden jump in load can shorten or skip it.

The vanilla grid runs while a player is present anywhere on the server. Expect electricity usage to continue if the customer leaves and somebody else is still playing. The server stores balances and agreements under the world save in Handyman/companies.xml and location counters in Handyman/meters.bin. Files include player identifiers and belong on the server. They use independent replacements with backups. Save both together with the world. The server periodically checkpoints changes and flushes on shutdown. A crash can lose recent readings.

### Screens

Press the use key on a switchboard, breaker panel, transfer switch, service meter or any climate machine to open its screen. The switchboard shows load, sun, battery and fuel, and lists the machines in the plant. The meter sells a line, signs customers up and takes payment. The company page holds your Dukes, your agreements and a job board that leads through the first plant. `/hm` alone opens it. The chat commands listed above keep working.

## Test status

Server-side tests simulate placement and invoke the game's electrical methods. A real client has loaded the show plant and displayed the models, lights and screens in a single-player world. That client has also cut and joined machines with the wire tool and moved Dukes in and out of the pack. It has also hung a transfer switch, a meter and a breaker panel by hand, wired the switch and thrown it. Private replies and trading between two connected players are still untested. Direct operation of existing machinery remains in development.

## Original models

![Grid equipment rendered by the game engine](art/ingame/grid-equipment.jpg)

The [HM-07 service meter](art/README.md) set the style for the rest of the set. All sixteen models ship in the package.

## Build from source

On Windows with PowerShell 7 and .NET Framework 4.x, run the following from the repository root. Supply your own game installation. Game assemblies are never redistributed.

```powershell
.\package.ps1 -Game "D:\SteamLibrary\steamapps\common\7 Days To Die"
```

The build produces `dist/Handyman-NEXT-0.1.0.zip` and verifies it by extracting and comparing each packaged mod file. The archive holds the mod's Handyman folder and the Handyman-NEXT Manager app. See [development and tests](DEVELOPMENT.md), [electricity research](research/electricity.md), [restoration trials](research/restoration.md) and [roadmap](ROADMAP.md).

## License

[Apache License 2.0](LICENSE), covering the code, models, icons, screens and documents here. The game and its assets are not included and keep their own terms. This is an unofficial mod, not affiliated with or endorsed by The Fun Pimps.
