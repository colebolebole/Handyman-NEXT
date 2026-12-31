# Grid equipment models

![Eight of the ten models rendered by the game engine](ingame/grid-equipment.jpg)

| Model | Block | Size in blocks |
| --- | --- | --- |
| HG-30 | Industrial Generator Bank | 3 x 2 x 1 |
| HS-6 | Grid Solar Array | 3 x 1 x 3 |
| HB-6 | Grid Battery Bank | 1 x 2 x 1 |
| HX-9 | Plant Switchboard | 3 x 2 x 1 |
| HP-2 | Transfer Switch | Wall |
| HP-9 | Breaker Panel | Wall |
| HM-07 | Electricity Service Meter | Wall |
| HT-8 | Transmission Pole | 1 x 8 x 1 |
| HL-1, HL-2, HL-3 | Bulkhead, High Bay and Yard Lights | Wall, ceiling, 1 x 4 x 1 |

![The show plant in a real client](ingame/show-plant.jpg)

![Transmission poles, their lines and the item icons in a real client](ingame/transmission.jpg)

![The HP-9 breaker panel and its screen in a real client](ingame/breakers.jpg)

Run `.\art\models.ps1` to build all models in parallel into Handyman/Models. It expands the shared materials in materials.txt and rejects mesh defects. Author in millimetres with Z up, the front facing negative Y and the floor at Z = 0. Wall models sit against Y = 0.

`src/GridModels.cs` loads these files at runtime, so Unity is not needed. A block opts in with `Model="hm:NAME"` and names a stock prefab in `HmBase` for its sounds, wire anchor and light controller. Parts named `On_` appear only while a machine runs. The material named Lamp glows with its light.

`bake.py` unwraps each model and paints wear from its real geometry: paint knocked off exposed edges, rust that spreads from bare metal and runs down, dirt in crevices and dust on ledges. The maps contain no game assets. In the game they use the stock prop shader, so lighting matches stock equipment. Three details matter when changing the loader or maps. The shine map is roughness, metal, occlusion in red, green and blue. Normals keep X in alpha, which a JPEG does not have. A dedicated server runs with a texture mip limit of 3, so the photo suite raises it.

To photograph the set in the game engine, run `.\test-mod.ps1 -Trial photos1 -Suite Models -Graphics` and look in run/photos1/data/Mods/Z_Lab.

# Finish

`bake.py` paints a clean finish: light grey cabinets, charcoal trim and plain steel exhausts, with only light handling marks. Set `HM_WORN=1` before baking for the older rusty green look.

Without Sculta, `recover.py` rebuilds the raw models from shipped ones that still have the old paint, such as those in v0.3.1, so they can be baked again. It matches each piece to its part in the `.sculta` file by place and colour. `view.py` draws baked models without the game.

# Instruments and moving parts

`dials.py` prints every dial face into Handyman/Models/dials.jpg. `instruments.py` places dials, glass, needles, lamps and registers on the models. Parts named `Move_` turn about their own pivot, `Lit_` parts have an on and an off material, and `Glass` uses the game's glass shader. `src/GridMotion.cs` drives them from readings the server sends once a second to players within 36 m. The generator shakes, turns its fan and lifts its rain cap only while it carries load.

The thermostat has a screen instead of a dial. `dials.py` writes its ticks, figures and words to Handyman/Models/thermostat.png, and `src/ThermostatFace.cs` puts them together for each placed thermostat.

# Screens

Inventory icons are photographs of the models. Run `.\test-mod.ps1 -Trial icons1 -Suite Icons -Graphics`, then `python art/icons.py run/icons1/data/Mods/Z_Lab Handyman/UIAtlases/ItemIconAtlas`. `GC1` (Grid Cell), `LT1` (wire tool) and `DT1` (duct tool) are drawn only for their icons and do not ship.

`python art/screens.py Handyman/Config/XUi_InGame Handyman/UIAtlases/UIAtlas` writes the window definitions and their icons. Edit the script, not the XML it writes.

`python art/duct.py Handyman/Models` paints the galvanized panel that ducts use. `src/DuctView.cs` builds their shape in the game.

# Lights

`HmLight` in blocks.xml holds position, range, intensity and colour. Judge brightness in a real client, not in the model photos. Stock lamps measure 1 at range 20 for the ceiling light and 3 at range 5 for the wall light, both with a dim colour. Several of ours overlap, so small changes add up.

# HM-07 service meter

This was the first model and set the style. `art/build.ps1` with `HM07.glb`, `HM07.png` and `camera.json` belong to that first standalone version. The shipped meter is built by `models.ps1` with the others.

The climate machines (`HC5`, `HH7`, `HF4`, `HV2`, `TH1`) are household units, so `bake.py` wears them less than plant machinery: small chips with bare steel around the rust, slightly uneven sheet metal and zinc crystals. Faces nobody sees get a coarser share of the texture. Fan blades, rating plates and flames come from `instruments.py` and `dials.py`.
