# How Extinction works

Extinction is a VR game (Quest, Unity 6 URP) where turtles try to survive a bird on a dark island.
It was rebuilt from scratch on 2026-12-10 (branch `rebuild/from-scratch`); the old game is kept at
tag `backup/old-game-2026-12-10`.

## Design rules

- **No legs on any character, ever.** Turtles, the bird, bots, even the crabs and hatchlings: heads,
  bodies, arms. The turtle's body and shell sit on the ground; the bird ends in a ragged feather hem.
- **No snout on the turtle.** A big round head, a flat face, dot eyes on the sides.
- **Dark, gritty, not cute.** Night and storm, lit by torches, lanterns and glowing mushrooms. Muted earth
  colours, grime in every texture, murky shadows (`Gritty.shader`). Blood is stylized pixel cubes and
  can be switched off.
- **Readable UI.** Near-black panels, bone text with thick black outlines (well over 7:1 contrast), and
  letters at least about 1.1 degrees tall (they read in VR at 1.5 m).
- **Everything is made in code and original.** Every model, place, texture and sound is generated at
  runtime from fixed seeds, so it's identical every time and on every machine. There are no saved
  meshes, no pre-built maps and nothing to "rebuild": change the code and it shows on the next Play.

## Folders

- `Assets/Extinction/Scripts`
  - `Core`: `Flow` (boots the game, lobby, drops into matches), `GameInfo`, `GameMode`, `Settings`.
  - `World`: `MeshBuilder` (the mesh kit), `Look` (palette, pixel textures, materials), `Atmosphere`,
    `LobbyWorld`, `IslandWorld`, `Props`, `Plants`, `Landmarks`, `Life`, `Rain`, `SignalRings`, `SignText`.
  - `Characters`: `CreatureAvatar` (poses a creature from head + hands), `TurtleModel`, `BirdModel`.
  - `Movement`: `ArmHand`, `ArmLocomotion`. `Player`: `PlayerRig`, `PcControls`.
  - `Lobby`: `Terminal`, `PokeKey`, `Mannequin`, `DropShaft`, `Cosmetics`, `ShopBoard`.
  - `Game`: `Match`, `Creature`, `Bots`, `LocalGrab`, `Slicer`, `Severed`, `Gore`, `StealEgg`, `Seaweed`.
  - `UI`: `Hud`, `ScreenFade`. `Audio`: `Sfx`, `Places`. `Net`: the Normcore side (compiled with `NORMCORE`).
- `Assets/Extinction/Shaders/Gritty.shader`: the one surface shader (in Always Included Shaders).
- `Assets/Extinction/Editor`: `CommandBridge`, `ProjectSetup`, `Shots`, `NetPrefabs`.
- `Assets/Extinction/Scenes/Main.unity`: the only scene. It's empty; `Flow` builds everything.

## The look

`MeshBuilder` adds shapes (boxes, lathes, balls, tubes, spikes, height fields) into one mesh per prop,
flat-shaded, with the colour in the vertices and UVs projected in metres (16 texture pixels per metre),
so pixels are the same size everywhere and nothing stretches. `Look` draws 32 px greyscale pixel
textures per surface (earth, rock, bark, leaf, skin, shell, feather, bone, metal, cloth, water) with grime,
and makes the materials. `Gritty.shader` lights in three hard bands from the moon and every point light
(classic Forward and Forward+), adds fog, shadows, a faint rim and "grit" (greyer as it gets darker).
On Quest each object gets only its 4 nearest lights, so big surfaces (ground, canopy) are built in 12 m tiles.

## Moving

- **VR:** `ArmLocomotion`. Each `ArmHand` chases its controller but stops on anything solid (a sphere cast)
  and plants there. The body is pushed by however far the controller slides past a planted hand, and keeps
  that speed when you let go (flings). Walls are a little slippery after a short grip. Climb anything:
  trees, ribs, rocks, the canopy.
- **PC = BOT MODE** (no headset): WASD walks, mouse looks, Space jumps. **The mouse buttons are the arms:**
  hold the left button and the left arm reaches along the crosshair until it touches something; the right
  button does the right arm; the scroll wheel sets the reach (all the way in = at your mouth). B / T / R
  pick your next role (bird / turtle / random). Seaweed is infinite and the whole shop is free.
- `PlayerRig` builds the player in code and scales the tracking space to the creature (turtle 0.55,
  bird 1.25), so a real person's height and reach map onto it.

## The lobby (as drawn)

A compact bowl-shaped nest at night (`LobbyWorld`). You spawn in the launch hole high on the left wall and
get thrown out in an arc to the floor. Bottom left: the computer on a desk (`Terminal`: NAME, COLOUR,
BLOOD, MUTE, a number pad, HOST / JOIN / LEAVE for rooms) with a huge antenna sending out signal rings.
Next to it the mannequin wearing your look. Centre-right: three drop shafts with signs (PURGE, EGG STEAL,
ESCAPE); step in and you fall, the wind howls, the view fades, and you land in that match. Right corner:
a pile of giant eggs. On the back wall: the Shell Shop. Keys are pressed by touching them (`PokeKey`).

## The island

One dense map for every mode (`IslandWorld`, about 110 x 70 m, X runs left to right):
- **Left: the jungle.** A solid, climbable leaf canopy, big trees with buttress roots, vines, cave pockets,
  glowing mushrooms, lanterns, the fossil ribcage. Dark and echoing.
- **Centre: the camp and nesting grounds.** The home burrow, mud-dome huts, nests of eggs, logs, a ring of
  torches, the giant fossil shell.
- **Right: the escape.** A winding path down a gully between climbable rock ridges, lit by torches, to the
  beach, the sea and the burning lighthouse on the point. Rain, lightning and thunder over the open part.
- Palm-topped cliffs all round; a last pass puts cover in any empty 10 m square. Crabs, gulls, hatchlings.
- `Height(x, z)` is the one shape function; the navmesh for bots is built when a match starts.

## Matches

`Match` runs a round: build the island behind the fade, pick the bird (random; PC can choose), fill with bots
offline (7, `Bots`), role reveal, countdown, play, result, back to the lobby.
- **Purge:** turtles start in the jungle; survive 3:00. The bird wins if it catches everyone.
- **Egg Steal:** turtles start at the camp; bring the eggs from the 3 nests (jungle, north grounds, beside the
  path) to the home burrow in 2:30. Carrying slows you; caught carriers drop the egg (`StealEgg`).
- **Escape the Island:** 3 bulldog waves; each wave, every turtle left starts at the camp and has 35 s to reach
  the sea down the path. Late = out. Turtles win if anyone survives.

## Hands: grab, throw, rip, eat (`LocalGrab`)

Hold grip (VR) or keep an arm out (PC) and the first turtle or severed part your hand touches is grabbed.
Let go while swinging to throw. Held turtles can't struggle free. As the bird: touch an arm and pull your hand
away 38 cm and it rips off **exactly where you grabbed it**; hold a body 2.5 s to squeeze a catch. Hold a part
to your mouth for 0.3 s to eat it (the head chomps three times). There are no grab or rip keys.

## Dismemberment

`Slicer` copies the arm and hand meshes into world space, splits every triangle on the cut plane and caps both
ends with flesh and a bone core. `Severed.CutArm` leaves a stump on the shoulder; what came off becomes a
`Severed` part. A catch bursts a turtle into head, body and arms (`Severed.Burst`). Parts are physics props for
the rest of the round (at most 16), to grab, throw and eat. `Gore` sprays pixel blood and splats (dust puffs
with blood off).

## Multiplayer (`Net`, Normcore)

Your app key goes in `Assets/Extinction/Resources/NormcoreAppKey.txt` (git-ignored). Online needs a headset
(or `-onlinetest`). HOST makes a room with a random 4-digit code, JOIN types one in; up to 15 players.
`NetPlayer` syncs head and hands (voice on the head, 3D), name, shell, outfit, role and state; others appear
as creatures the match plays with. A drop shaft in a room asks the host (lowest client id), who picks a random
bird and starts the round for everyone. Nobody moves anyone else's body: grabs, throws, catches, rips and
chomps are counters the target's machine acts on once. Severed parts are `NetPart` objects; each machine builds
the mesh from its own copy of the victim. Online matches are people only (no bots).

## Seaweed and the shop

`Seaweed` is earned (+2 a round, +6 surviving, +8 winning, +4 an egg home, +3 reaching the sea, +3 a catch).
`Cosmetics`: hats (top hat, cap, bucket hat, bone crown, skull helm), neck and back items; one per slot.
`ShopBoard`: an About panel with your turtle wearing the selected item, a grid of cards, BUY and WEAR.

## Sound

`Sfx` plays a recording from `Resources/Audio/<name>` if there is one (random takes `<name>_1`...), otherwise a
sound made in code. World sounds get a slight random pitch and natural falloff. `Places`: stone reverb and echo
in the lobby, cave reverb under the jungle canopy.

## Building and checking

- Open the project and press Play: `Flow` starts the game in the Main scene (made by `ProjectSetup`).
  Tick **Extinction > Play In PC Mode** to play without a headset.
- **Extinction > Take Screenshots** builds the models, the lobby and the island in a throwaway scene and saves
  pictures to `Screenshots/` (git-ignored; review copies go on the `screenshots` branch).
- **With the editor open** (nobody has to close Unity): `CommandBridge` reads
  `Library/ExtinctionCommands/cmd.txt` every 2 s (`refresh`, `menu Extinction/Take Screenshots`,
  `method Some.Type.Method`) and writes `result.txt`. It waits during Play mode and compiles.
