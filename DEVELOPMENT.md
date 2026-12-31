# Development and test notes

Use the project root as the working directory. The mod targets the PC game on Windows. The standard test paths assume Steam on D. Adapt the game path if needed. These scripts require Windows PowerShell tooling and the stock Harmony assemblies that ship with the game. PowerShell 7 is used for testing.

## Fast checks

```powershell
.\unit-tests.ps1
.\build-app.ps1 -Test
.\build-mod.ps1
.\package.ps1
```

The standalone suite uses a scratch directory under run. It tests virtual balances, lifecycle, service agreements, authorization, statement privacy, meter file recovery, plant registration, spatial boundaries and dispatch planning. The comparison tests use an exhaustive solver on small random dispatch problems. The production planner searches subsets of at most nine new circuits. It maximizes the count served in each priority class, and breaks ties by minimizing changes and squared remaining capacity.

`build-app.ps1` builds the Handyman-NEXT Manager from `app`. `Core.cs` does all file work, `App.cs` and `Window.xaml` are the window. `-Test` runs the file work against made-up game folders and presses the window's buttons off screen. It leaves photos of the window in `run/mgr`. The `Manager` server suite starts the game on a copy the app installed and configured.

## Isolated server tests

Build once with `build-mod.ps1`. Suites can then run side by side with `-NoBuild` and a different `-Port` each, about 2.5 GB of memory apiece. Use fresh trial names. The labs run without Steam or Epic, and from a linked copy of the game in run/game when other mods are installed, so an installed Handyman is never tested by mistake. Each trial writes a private, unlisted, EAC-disabled server configuration under run with a random password. The installed executable still connects to its normal game services and writes diagnostic logs under AppData. No client should connect to automated tests. Each process exits on completion. The timeout stops only the disposable test process.

```powershell
.\test-mod.ps1 -Trial integration01
.\test-mod.ps1 -Trial integration01 -Restart
.\test-mod.ps1 -Trial dynamic01 -Suite Dynamic
.\test-mod.ps1 -Trial sites01 -Suite Survey
.\test-mod.ps1 -Trial reset01 -Suite Reset
.\test-mod.ps1 -Trial reset01 -Restart
.\test-mod.ps1 -Trial shared01 -Suite Shared
.\test-mod.ps1 -Trial shared01 -Restart
.\test-mod.ps1 -Trial shared01 -Restart
.\test-mod.ps1 -Trial pool01 -Suite Pool
.\test-mod.ps1 -Trial pool01 -Restart
.\test-mod.ps1 -Trial breakers01 -Suite Breakers
.\test-mod.ps1 -Trial breakers01 -Suite Breakers -Restart
.\test-mod.ps1 -Trial climate01 -Suite Climate
.\test-mod.ps1 -Trial climate01 -Suite Climate -Restart
.\test-mod.ps1 -Trial ducts01 -Suite Ducts -Graphics
.\test-mod.ps1 -Trial models01 -Suite Models -Graphics
.\test-mod.ps1 -Trial screens01 -Suite Screens -Graphics
.\test-mod.ps1 -Trial show01 -Suite Plant
.\test-mod.ps1 -Trial show01 -Restart
.\verify-mod.ps1 -Integration integration01 -Dynamic dynamic01 -Survey sites01 -Reset reset01 -Shared shared01 -Pool pool01 -Models models01 -Screens screens01 -Show show01 -Breakers breakers01 -Climate climate01
```

Screens presses every button and renders every page. Ducts looks for holes in every joint. Icons photographs every item for its inventory icon. Plant builds the show power station that `play.ps1` opens.

## Walk through the show plant

```powershell
.\play.ps1
```

This builds a power station owned by you, then opens it in your own game client without EAC. It uses its own folder, run/play, so your normal game, mods and saves stay as they are. `-Rebuild` starts over with the current mod and keeps the previous plant beside it. `-Prepare` builds without opening the game. `-Photo` flies a camera through the plant in a window, saves pictures to run/photo/data/Mods/HandymanTour and quits. The helper in tour is never packaged.

Restart uses the original trial files. Never copy a lab DLL into a playable world. Reset intentionally rebuilds a Navezgane quest site in the temporary world. Laboratory tests call the game power update method explicitly while nobody is connected. The earlier multiplayer relay trial with a real player used the game scheduler. Results and known limitations live in research. A packaging build does not launch a server.

## Next manual check

- Join a disposable alpha server from a clean PC client. Check every recipe, name and icon. String a line between two transmission poles, put the tool away and check that it stays in view. Test stock and transmission tools at 8, 50 and 100 m with different view distances. Verify meshes, server state and the cut wire after breaking a relay.
- Use two actual accounts to run the seller and customer steps in the README. Check that the installer can offer, only the customer can accept, an observer sees no private messages and a reconnect retains the account.
- Let an agreement reach its limit while one party is offline. Check that the notice appears once, privately, after they rejoin and spawn. Let a registered bank run low and then dry.
- Run a real Restore Power quest. Verify inspection before and after the activation and observe another player starting a quest at the same site. The automated test sets final activation metadata on an actual block.
- Back up a trial world and its Handyman subfolder together. Test joining, disconnecting, fuel depletion and restarting with the company owner offline.

## Project layout

- Handyman contains the manifest, XML patches, English localization and a locally compiled DLL.
- src contains the shipping C# code. tests contains isolated fixtures and the standalone suite.
- Probe.cs, RelayProbe.cs, LimitsProbe.cs and their scripts are earlier research tools, separate from the shipping package.
- run contains generated test worlds, server credentials, player data and diagnostic logs. Keep it private and excluded from Git.

## Continuing in another session

Start with the [agent handoff](AGENT_HANDOFF.md). It distinguishes live-player evidence from scripted power updates and includes a complete set of fresh trial commands.
