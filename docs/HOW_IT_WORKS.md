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
- **Dark, not cute.** Maps are lit by torches, lanterns and glowing mushrooms under cavern roofs (the
  Beach is open, at stormy dusk). UI is near-black, charcoal, bone and dried blood; text is big, outlined
  and at least 7:1 contrast (`UiTheme`).
- All code and art are original and generated from code. Sounds are made in code or CC0 recordings
  (credited in `docs/AUDIO_CREDITS.md`).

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
run, Space to jump (the bird glides if you hold it). **Arms are the mouse buttons**: hold the left button
to reach out with the left arm, the right button for the right arm. The arm reaches along the crosshair
until the hand touches something; touching a turtle or a severed part grabs it, pulling away (look or walk
away) rips a limb when you're the bird, letting go throws. The scroll wheel sets the reach; scroll a held
part back to your mouth to eat it. A left click also pokes keys and buttons. There are no grab or rip keys.
B / T / R pick your next role (bird / turtle / random). E is your special move. Being held, you can't
get free. Backspace goes back to the lobby. Seaweed is infinite and every bird is unlocked in PC mode.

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
bursts it into its parts (head, shell, body, arms; no legs) with blood (`Gore`) or dust and a pop, and an AI turtle comes back
as a `GhostTurtle`. The parts are `SeveredPart` props that stay for the round (see below). `Feedback.CatchMoment`
adds the slow-motion beat, flash and crunch.

## Special moves, grabbing, ripping, birds

- **Special move** (`PlayerAbility`, added to the rig by `PlayerRole`): one button, A/X in VR, E in
  PC mode. Turtle: tuck (protected 0.6 s, short roll). Bird: depends on the bird
  (`BirdKinds`: name, price, move, cooldown, rip strength, fast squeeze, silent). `AbilityBadge` (AbilityHud.cs)
  shows it bottom left with a cooldown bar; `NightEyes` draws the owl's markers on the HUD.
  Online, `NetPlayer.abilitySeq` tells everyone; the gull's screech stuns nearby players on their own
  machines (`PlayerRole.Stun`).
- **Grab, carry, throw** (`PlayerGrab`): grab by touch. Hold grip (VR) or that arm's mouse button (PC,
  `DesktopRig.ArmDeployed`) and the first turtle or severed part that hand touches is taken. Each hand holds
  one thing. Touch is measured to the turtle's body (a 0.28 m ball) or to each arm as a segment from
  shoulder to flipper. PC arms stop on whatever they reach (`PlayerGrab.GrabStopAlong`), so a reaching hand
  lands on a turtle instead of passing through. AI targets are hung from your hand and thrown with `ThrownCreature`;
  no one can struggle free. A bird that holds on for `BirdSqueezeSeconds` (2.5 s; the shrike 1.5 s, or at
  once after its impale) catches the turtle. Players: the holder writes `grabTarget`/`grabHand` on their own
  `NetPlayer`; the held player's machine sees it (`IOnlineService.HeldBy`) and moves its own rig to the
  holder's synced hand (`PlayerRole.SetHeld`/`MoveBy`). Letting go bumps `throwSeq` with a capped
  velocity (9 m/s), which also clears the grab. Held players stay held until then or the round ends.
- **Precise dismemberment** (`ArmRip`, `SeveredPart`, `MeshSlicer`): a bird holding an arm or flipper
  that pulls its hand more than the bird's `ripPull` away rips it off, cut exactly where it grabbed
  (`SeveredPart.CutFraction`: 0 at the shoulder, 1 at the flipper). `MeshSlicer` bakes the arm and flipper
  meshes into world space (so the stretched arm cuts where it looks), splits every triangle on the cut
  plane and caps both cut faces with flesh and a bone-white core. The shoulder keeps a capped stump
  (`MakeStump`, a child of the shoulder, removed by `RestoreArms`); the rest becomes a severed part.
  Offline the limb stays in the bird's hand. The victim loses that hand's movement (`ArmLocomotion.SetHandLost`);
  both gone = caught. Online, the bird sends `ripSeq` to the victim, who applies it and publishes `armsLost`.
- **Severed parts** (`SeveredPart`): physics props that stay for the round (at most 16 per machine; the
  oldest shrinks away). Anyone can pick one up, throw it, or hold it to their mouth for 0.3 s to eat it
  (`Chomp`: the eater's head snaps shut three times, a wet crunch, a puff and a few drops). Cleared when a
  round starts or ends. Online they are network objects (`NetPart`, prefab `Resources/ExtNetPart`): the
  model only holds whose part it is, which part, and where it was cut; every machine builds the same
  mesh from its own copy of that turtle, so no mesh data is sent. The holder owns its transform. Only one
  machine spawns them (the ripper's, or the catcher's for a pop). `NetPlayer.chompSeq` shows other
  players' chomps.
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
after a catch. `CreatureMotion` adds simple bobbing and arm swinging; every avatar but your own breathes while idle
(`TurtleAvatar.Breathe`). Speeds are on the mode object
in each scene (`aiTurtleSpeed`, `aiBirdSpeed`).

## Maps

`MapBuilder` (Editor) generates the three maps: ground shape from a height function, props
(rocks, hollow logs, ruins, trees, nests, burrow, driftwood...), invisible walls round the edge,
the ocean, spawn points, the mode object, the player rig and the navmesh. Textures are projected
in world space by the toon shader, so nothing gets stretched. Meshes are kept simple and
combined where possible for Quest.

**The dark pass** (`MapBuilder.Dark.cs`, run last on each map so it can see what's already there):
- Jungle and Dunes are giant caverns under a lumpy roof (`CavernRoof`: at least 14 / 11 m above the ground
  so trees fit, domed in the middle, meeting the ground at the edges). Tunnels was already underground.
  The Beach (Escape the Island) stays open under a storm at dusk: a storm sky, a low red sun, rain that
  follows your head, lightning and thunder (`StormFx`).
- Light comes from torches on stakes (`Torch`, flickering via `Flicker`), lanterns hanging from the roof
  on ropes (`Lantern`) and glowing mushroom clusters. The sun is a faint cold fill underground. Fog is
  close and dark. Ground and roofs are built in ~12 m tiles (`TiledGrid`), because on Quest each object
  gets only its 4 nearest lights.
- Landmarks: a giant fossil ribcage (Jungle, Tunnels), a colossal fossil shell propped on rocks (Dunes:
  climb on, hide under), a leaning lighthouse with a spiral of steps and a torch on top (Beach).
- Verticality and hiding: climbable rock walls with holds and a torch-lit ledge on top, thick roots
  hanging from the roof above the ledges to climb or swing on (the roof is solid too), rock hoods to
  crouch under, tall fungus thickets, stalactites.
- Props only go where there's room (`Free`: a sphere check against what's built), off the ravine and
  out of the sea.
- The lobby is the nest at night (`DarkLobby`): moonlight, a night sky, a ring of torches.

## UI look

- **Font.** Shell Pixel, our own pixel font: `Tools/fonts/make_shell_pixel.py` draws every glyph as a
  little grid and writes `Resources/Fonts/ShellPixel.ttf` (run it again after changing a glyph). All caps;
  lowercase maps to the capitals. `UiTheme.Font` turns it into a TextMeshPro font at runtime, with the
  default font as fallback for anything it lacks.
- **Theme** (`Scripts/UI/UiTheme.cs`): dark, not cute. Panels are near-black (Pitch), Charcoal, Soot, a
  lighter charcoal for selected things, dried blood (danger) and dark moss (good). Text is Bone (main),
  dim bone, Blood (warnings), Ember (highlights), Moss (good news) and Phosphor (the lobby computer).
  Every text colour is at least 7:1 contrast against the panels it sits on (the ratios are in the code
  comments), and all text has a thick pitch-black outline. Four text styles (Title, Body, Screen, Label),
  one shared material each; pixel-framed panels (Card, Dark, Good, Danger, Lit, Glow); pixel icons.
  **VR at 1.5 m:** `UiTheme.MinTextHeight` (about 1.1 degrees) and `ReadableSize(distance)` give the
  smallest font size that reads at a distance; HUD text at 1.6 m is at least 0.27.
  When a scene loads, any text nobody styled gets the font (dark text turns bone).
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
- **Prefabs.** Built by Extinction > Build Network Prefabs (also part of Build Everything): ExtNetPlayer,
  ExtNetRoom and ExtNetPart.

## Sound

- **Effects** (`Sfx`): each sound is a CC0 recording when one is in `Resources/Audio` (`thud`, `crunch`,
  `chomp`, `pop`, `screech`, `horn`, `thunder`, `bark_turtle`, `bark_bird`...; several takes as `name_1`,
  `name_2`, picked at random), otherwise a version made in code, so nothing is ever silent. World sounds
  get a slight random pitch, logarithmic falloff (full volume within 1.5 m, gone by 35 m) and the scene's
  reverb. Credits for recordings: `docs/AUDIO_CREDITS.md`.
- **Places** (`AudioAmbience`, set up whenever a scene loads): the lobby and the Jungle, Dunes and Tunnels
  caverns get a cave reverb zone over the whole level and a short echo on the listener; the open Beach is
  dry. An ambient loop plays if `Audio/amb_cave` or `Audio/amb_storm` exists.
- **Voices** (`Feedback.Bark`): turtles yelp when grabbed, thrown or ripped; the bird cackles when it
  catches. At most one bark every 0.8 s per creature.

## Game feel

`Feedback`: haptics, the catch moment (slow motion and flash), `HitStop` (a few hundredths of a second
nearly frozen on rips and chomps), `Shake` (PC only; in VR moving the camera makes people sick, so it's a
rumble instead), barks, and a little dust where a hand slaps a surface.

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
