# How Extinction works

An overview of the game's systems and where their code lives. Everything visual (models,
textures, materials, scenes) is **generated from code** by the editor tools, so to change how
something looks you change its builder script and rebuild (menu **Extinction**).

## Design rules

- **No legs on any character, ever.** Every character (the turtle, the bird, AI turtles, ghosts,
  the display turtles in the lobby, the pieces a caught turtle pops into) is a head, a body/torso and
  arms only, like Gorilla Tag. The turtle's body sits on the ground; the bird's long body ends in a hem
  of hanging feathers. Don't add legs, feet or talons to anything new.
- **No snout on the turtle.** Its face stays flat.
- **Gritty, one look.** Muted, darker earth tones, grime, a slight rim light, fog. Every material goes
  through `StyleKit.Toon` (one texel density, one shadow tint, toned-down rim and gloss) and the toon
  shader's `Grit` step (desaturate, darken, pixel grime), so new things match automatically.
- **Blood is stylized and optional.** Chunky dark-red pixel bits and splats that fade (`Gore`), never
  realistic. The BLOOD key turns it off (dust puffs instead); anything new that bleeds must go through
  `Gore.Burst`/`Gore.Splat` so the switch works.
- All code and art are original and generated from code.

## Folders

| Folder | What's in it |
| --- | --- |
| `Assets/Extinction/Scripts/Movement` | Arm locomotion (how you move in VR) |
| `Assets/Extinction/Scripts/Player` | PC test mode (`DesktopRig`) |
| `Assets/Extinction/Scripts/Avatar` | `TurtleAvatar`: drives a body (turtle or bird) from the head and hands |
| `Assets/Extinction/Scripts/Lobby` | The lobby computer, keyboard keys, mode holes, poking |
| `Assets/Extinction/Scripts/Game` | Game modes, roles, AI, catching, eggs, ghosts, HUD, sounds |
| `Assets/Extinction/Scripts/Economy` | Seaweed (the currency) |
| `Assets/Extinction/Scripts/Visuals` | Small visual helpers (lighting setup, bobbing, blinking) |
| `Assets/Extinction/Editor` | The builders that generate everything, screenshots, play test |
| `Assets/Extinction/Art` | Generated textures, materials, meshes and prefabs (don't edit by hand) |
| `Assets/Extinction/Scenes` | `Lobby`, `Purge`, `EggSteal`, `EscapeTheIsland` (generated) |
| `Assets/Extinction/Resources/GameArt.asset` | Prefabs/materials the game code loads at runtime |
| `Assets/Extinction/Shaders` | The toon shader and the pixel sky |
| `docs/` | This file and the changelog |

## Movement (VR)

`ArmLocomotion` (Movement): there's no joystick. Your hands are physics probes; when a flipper
touches a surface and you push, your body moves the other way, and flinging off a surface jumps.
You can climb anything with a collider. The bird gets longer reach and a bigger jump
(`PlayerRole` sets these when your role changes).

## PC test mode = BOT MODE

`DesktopRig` (Player) switches on by itself when no headset is running (or with
**Extinction > Play In PC Mode**, or the `-desktop` flag in a build). **PC mode is BOT MODE**: always
offline, and every round fills up with bots, 7 by default (`GameModeManager.botModeBots`): as a turtle
you get 6 AI turtles and the AI bird, as the bird 7 AI turtles. `GameModeManager.BotMode` says when
it's on; "BOT MODE" shows on the HUD (`BotModeTag`) and on the lobby computer, and online is refused
(`OnlinePlay.PcBlocked`, "BOT MODE: online is VR only"). Multiplayer is for VR. The `-onlinetest` flag
lets a PC build go online anyway, for testing with two copies.
Controls: mouse look, WASD, Shift to
run, Space to jump (the bird glides if you hold it), left click to poke / catch / grab. B / T / R
pick your next role (bird / turtle / random). E (or right mouse) is your special move; hold G to grab
and carry someone, let go to throw; F rips a held flipper (bird). Being held, you can't get free.
Backspace goes back to the lobby. Seaweed is infinite and every bird is unlocked in PC mode.

## The avatar (turtle and bird)

`TurtleAvatar` (Avatar) puts the head where the headset is, swings the body under it, puts the
hands on the controllers and stretches the neck and arms between them each frame, so parts never
float apart. Both the turtle and the bird use it. You only see your own hands/arms; the rest of
your body just casts a shadow.

- `TurtleBuilder` (Editor) makes the turtle prefab: no legs, no snout, a weathered wedge of a head,
  small narrow eyes under heavy brows, a hard mouth, olive skin, a dirty khaki belly, and a banded
  shell in 4 muted colours, split into segments with seams, scars, chips and grime (vertex colours),
  whose rim shows round the body from the front.
- `BirdBuilder` (Editor) makes all five birds from one skeleton (same part names and layout), each
  with no legs: its long body ends in hanging tattered feathers. The vulture goes to
  `Art/Bird/BirdAvatar.prefab` (scenes, AI); all five go to `Resources/Birds/Bird_<Kind>.prefab`.
  `BirdLook.Apply` re-skins a bird in a scene as another kind at runtime by copying each part's mesh,
  materials and pose (adding or hiding parts that differ), so the rig never has to be rebuilt.

## The lobby

Built by `LobbyBuilder`. The computer (`ComputerTerminal`) has a keyboard of pokable keys
(`PokeKey`): poke them with a flipper tip (`Fingertip`) in VR, or click in PC mode. Three holes in
the floor (`ModeHole`) start a game mode when you drop in (`GameSession.StartMode` loads that map).

## Game modes

`GameSession` remembers the chosen mode, forced role and last result between scenes.
`GameModeManager` runs a round: decides roles, spawns the AI, role reveal (2.5 s), countdown (3 s),
play, result (5 s, + seaweed via `Seaweed.AwardRound`), then the next vote. Each mode is a small
subclass with its own rules:

- `PurgeMode`: 2:00 timer; turtles win if anyone survives it, the bird wins by catching them all.
- `EggStealMode`: 3 `StealEgg`s in 3 nests; carry them to the home burrow within 2:30. Walking into
  an egg (or touching/clicking it) picks it up; carriers are slower; a caught carrier drops it and it
  goes home after 10 s.
- `EscapeMode`: 3 waves of 30 s. Turtles wait in the nest (safe) until the horn, then run for the sea;
  reaching the water makes you safe for that wave; anyone still on the sand at the end of a wave is out.

`Participant` is anyone in the round (you, AI, and later network players): role, caught, safe,
carrying. `PlayerRole` switches your rig between the turtle and bird bodies and turns you into a
spectator ghost when caught. `Hud` shows the big messages and the status line in front of your eyes.

## The bird and catching

As the bird you catch a turtle by touching it with a wing-hand (VR) or clicking it within reach
(PC); `CatchTarget` sits on each turtle. `GameModeManager.Catch` marks it caught, `Dismember.Pop`
bursts it into its pieces (head, shell, body, arms; no legs) with blood (`Gore`) or dust and a pop, and an AI turtle comes back
as a `GhostTurtle`. `Feedback.CatchMoment` adds the slow-motion beat, flash and crunch. Sounds are made in code by `Sfx` (no audio files).

## Special moves, grabbing, ripping, birds

- **Special move** (`PlayerAbility`, added to the rig by `PlayerRole`): one button, A/X in VR, E or
  right mouse in PC mode. Turtle: tuck (protected 0.6 s, short roll). Bird: depends on the bird
  (`BirdKinds`: name, price, move, cooldown, rip strength, fast squeeze, silent). `AbilityBadge` (AbilityHud.cs)
  shows it bottom left with a cooldown bar; `NightEyes` draws the owl's markers on the HUD.
  Online, `NetPlayer.abilitySeq` tells everyone; the gull's screech stuns nearby players on their own
  machines (`PlayerRole.Stun`).
- **Grab, carry, throw** (`PlayerGrab`): grip in VR (per hand), hold G in PC mode. Grab points are a
  target's body and both flippers. AI targets are hung from your hand and thrown with `ThrownCreature`;
  no one can struggle free. A bird that holds on for `BirdSqueezeSeconds` (2.5 s; the shrike 1.5 s, or at
  once after its impale) catches the turtle. Players: the holder writes `grabTarget`/`grabHand` on their own
  `NetPlayer`; the held player's machine sees it (`IOnlineService.HeldBy`) and moves its own rig to the
  holder's synced hand (`PlayerRole.SetHeld`/`MoveBy`). Letting go bumps `throwSeq` with a capped
  velocity (9 m/s), which also clears the grab. Held players stay held until then or the round ends.
- **Ripping flippers** (`ArmRip`): a bird holding a flipper that pulls its hand more than the bird's
  `ripPull` away rips it off (F in PC mode). `ArmRip.Apply` throws the flipper (`Dismember.FlyOff`),
  hides it, bleeds and, for the local player, takes that hand's movement away
  (`ArmLocomotion.SetHandLost`). Both gone = caught. Online, the bird sends `ripSeq` to the victim, who
  applies it and publishes `armsLost` so everyone hides the right flippers. A new round restores them.
- **Birds** are unlocked with seaweed (`BirdKinds.Buy`, saved in PlayerPrefs) on the lobby computer
  (BIRD cycles, ENTER buys a locked one). `PlayerRole.SetRole` re-skins your bird with `BirdLook`;
  `NetPlayer` syncs `birdKind` so others see the right bird.

## Seaweed

`Seaweed` (Economy) holds your balance (starts at 0, saved). `Award(amount, reason)` raises `Awarded`
for the HUD popups; `AwardRound` pays +2 for playing, +6 survived, +8 won; modes pay for eggs (+4), the
ocean (+3) and catches (+3), and the first round of the day adds +10. Shop items cost 35 to 75, birds 150
to 240. In PC mode it's infinite and nothing is banked.

## AI

`TurtleAI` and `BirdAI` (CreatureAI.cs) walk on a navmesh baked into each map by `MapBuilder`.
Turtles flee the bird when it's within 7 m and otherwise go where the mode says (an egg, home, the
sea) or wander; the bird chases the nearest catchable turtle, screeches when close and rests 3.5 s
after a catch. `CreatureMotion` adds simple bobbing and arm swinging. Speeds are on the mode object
in each scene (`aiTurtleSpeed`, `aiBirdSpeed`).

## Maps

`MapBuilder` (Editor) generates the three maps: ground shape from a height function, props
(rocks, hollow logs, ruins, trees, nests, burrow, driftwood...), invisible walls round the edge,
the ocean, spawn points, the mode object, the player rig and the navmesh. Textures are projected
in world space by the toon shader, so nothing gets stretched. Meshes are kept simple and
combined where possible for Quest.

## UI look

- **Font.** Shell Pixel, our own pixel font: `Tools/fonts/make_shell_pixel.py` draws every glyph as a
  little grid and writes `Resources/Fonts/ShellPixel.ttf` (run it again after changing a glyph). All caps;
  lowercase maps to the capitals. `UiTheme.Font` turns it into a TextMeshPro font at runtime, with the
  default font as fallback for anything it lacks.
- **Theme** (`Scripts/UI/UiTheme.cs`): the palette; four text styles (Title, Body, Screen, Ink), one
  shared material each; pixel-framed panels (sliced sprites drawn in code: Sand, Sea, Seaweed, Coral,
  Shell, Glow); pixel icons (seaweed, egg, clock, crown, mic, mic off, turtle, bird, star).
  When a scene loads, any text nobody styled gets the font (light text as Title, dark text as Ink).
- **Juice** (`Scripts/UI/UiJuice.cs`): `Press()` squash-bounce, `Pop()` springy grow, `SetPulse()`
  heartbeat, `SetHovered()` glow. `UiHover` lights up whatever the PC crosshair points at, or what a VR
  fingertip is within 5 cm of: one raycast and two small overlap checks per frame. Juice only runs while
  something is animating.
- **Where it's used.** Computer screen and keys (`ComputerTerminal`, `PokeKey`), map vote (`MapVote`),
  HUD (`Hud`: `Show(big, sub, colour, seconds, icon)`, `Status`, `Urgent`), the map clock
  (`GameModeManager`), Shell Shop (`ShopItem`, `ShopBoard`) and online name tags (`NetPlayer`).
  All of it is applied at runtime, so it shows without rebuilding the scenes.

## Multiplayer (Normcore)

- **Package and switch.** Normcore (`com.normalvr.normcore`) comes from Normal's package registry
  (listed in `Packages/manifest.json`). `Editor/NormcoreDefine.cs` turns the `NORMCORE` scripting define
  on when the package is there, so all Normcore code (`Scripts/Online/Net*.cs`) only compiles then.
  Game code only talks to `OnlinePlay` (always compiled), so the game still builds and plays offline.
- **App key.** Read at runtime from `Resources/NormcoreAppKey.txt` (one line). The file is in `.gitignore`;
  never commit it or paste it into docs. No key: the computer says "online not set up", offline play works.
- **Rooms.** Lobby computer: CREATE (makes a code if none typed) / JOIN connect to room `ext-CODE`;
  LEAVE disconnects. Quick play: a mode hole while not in a room joins a public quick-match room for
  that mode (`ext-quick-MODE`, 15 max); after 12 s without a connection it plays offline with AI.
- **Players.** `NetPlayer` (prefab `Resources/ExtNetPlayer`): Head, LeftHand, RightHand with
  RealtimeTransforms (your copy follows your rig), voice on the head, and a synced model with name,
  shell, outfit, role, caught, vote, carried egg and requests. Other people's copies show a turtle or the
  bird driven by those transforms, with a name tag and a speaking dot. They survive scene loads.
- **Room state.** `NetRoom` (prefab `Resources/ExtNetRoom`): phase (lobby, vote, match, result), mode, map,
  round, bird, roster and room-clock times. Only the host writes it: the player with the lowest client
  id, so another player takes over if the host leaves.
- **Flow.** Mode hole: the host starts a vote (others send a request). Everyone sees the vote boards and
  votes; the host picks the winner (ties random), the bird (random) and a start time 6 s ahead; everyone
  loads the map and the round starts on the room clock. Online matches with 2+ people have no AI.
  A bird's catch on someone else is sent to them; they pop and everyone sees it. Carried eggs are
  shared. When a player's round ends the host shows results, then the room goes back to the lobby
  (quick play rooms start the next vote).
- **Nobody moves anyone else.** Grabs, throws, rips and abilities are fields and counters on
  each player's own `NetPlayer` (properties 15 to 26); the affected player's machine reacts to them. See
  "Special moves, grabbing, ripping, birds".
- **Voice.** Normcore's RealtimeAvatarVoice, made 3D (louder close up, silent past about 22 m).
  Mute: computer MUTE key, or M in PC mode (remembered).
- **Prefabs.** Built by Extinction > Build Network Prefabs (also part of Build Everything).

## Building and checking

- **Extinction > Build Everything**: rebuilds the look, turtle, bird, lobby, the 3 maps and all
  screenshots (into `Screenshots/`, git-ignored; review copies go on the `screenshots` branch).
- **Extinction > Play Test All Modes**: plays every mode as a turtle and as the bird at 4x speed
  in PC mode and logs `[PlayTest]` lines (state, clock, AI moving, catches, eggs).
- From the command line: `Unity.exe -batchmode -projectPath <project> -executeMethod
  Extinction.EditorTools.MapBuilder.BatchBuildAll -quit` (only when the editor is closed).
- **With the editor open** (the normal way: nobody has to close Unity): `CommandBridge` (Editor) checks
  `Library/ExtinctionCommands/cmd.txt` every 2 seconds. Write one command per line (`refresh`,
  `menu Extinction/Build Everything`, `method Some.Type.StaticMethod`, `build-player D:/path/Game.exe`);
  the open editor runs them and appends OK/FAILED, the time taken and any warnings/errors to
  `result.txt` next to it. It waits while you're in Play mode, while scripts compile, or while a scene
  has unsaved changes, and reopens the scene you had open afterwards. `Library` is git-ignored.
