# Changelog

Every change to the game, newest first, in plain language.

## 2026-12-10: rebuilt from scratch (branch rebuild/from-scratch)

Bred asked for the whole game to be deleted and started again, more like the drawings. The old game is kept
at tag `backup/old-game-2026-12-10` (and branch `backup/pre-one-island`). Everything below is new code and
new models, written and compile-checked outside Unity; it hasn't been opened in Unity or played yet.

- **Everything is made in code at runtime:** models, the lobby, the island, textures, sounds. One empty scene.
  No rebuild step: change the code, press Play. A new shader (`Gritty`) gives one dark, banded, grimy look.
- **Turtle** from the turnaround: big round head, no snout, side dot eyes, heavy brow, hard mouth, a shell of
  separate plates, arms out with clawed flippers, no legs. Five shell colours.
- **Bird** from the sketch: tall and hunched, a big heavy head, a long hooked beak with serrated teeth, pale
  deep-set eyes, long thin arms with three-talon hands, a ragged feather hem instead of legs.
- **Lobby** as drawn: a cosy bowl nest at night; launch hole high on the left wall that throws you out in an
  arc; the computer on a desk with a huge antenna and signal rings; the mannequin; three drop shafts with
  signs that you fall down (wind, fade) into the match; giant eggs piled in the right corner; the Shell Shop.
- **One dense island** for every mode: dark jungle under a climbable canopy on the left, the camp and nests in
  the middle, a winding escape path down a gully to the stormy beach and the lighthouse on the right.
  Palm cliffs, cover every 10 m, crabs, gulls and hatchlings.
- **Matches:** Purge (survive 3:00), Egg Steal (3 nests to the burrow), Escape (3 bulldog waves to the sea).
  Random bird, 7 bots offline (PC BOT MODE: B / T / R choose your role).
- **Hands do everything:** grab by touch (grip, or a mouse-button arm on PC), throw by swinging, the bird
  rips an arm off exactly where it grabbed by pulling away, squeezes for a catch; eat severed parts by holding
  them to your mouth. Parts stay for the round. Pixel blood (BLOOD key turns it off).
- **Online (Normcore):** HOST / JOIN 4-digit rooms, up to 15 players, proximity voice, shared matches,
  grabs, rips, parts and chomps.
- **Shell Shop** with an About panel and a card grid; hats (top hat, cap, bucket hat, bone crown, skull
  helm), neck and back items. Earned seaweed.
- Cave reverb and echo, hand slaps, idle breathing, hit-stop on rips and chomps.

## 2026-12-09 (dismemberment, mouse arms, dark look, dark maps, sound, polish)

Made on Nates-PC. Written and compile-checked outside Unity; not yet rebuilt or played in Unity (the
maps, lobby and network prefabs need Build Everything).

- **Precise dismemberment.** A limb is cut exactly where it was grabbed, anywhere from near the shoulder
  to into the flipper. Both cut ends get a clean flat face: dark flesh with a bone-white core. The shoulder
  keeps a stump. Catches still burst a turtle into head, shell, body and arms.
- **Severed parts stay for the round** (up to 16; the oldest shrinks away), as physics props anyone can
  grab, carry and throw. Online they're shared: everyone sees the same parts in the same places, and
  whoever holds one moves it for everyone. After a rip, the bird keeps the limb in its hand (offline).
- **Eating.** Hold a part to your mouth for a moment and it's gone: your head chomps three times, with a
  wet crunch, a puff and a few drops of blood. Other players see and hear it.
- **PC arms on the mouse.** Hold the left mouse button to reach with the left arm, the right button for
  the right arm. The arm reaches along the crosshair and stops on whatever it touches. Touching a turtle
  or a part grabs it, pulling away rips a limb (as the bird), letting go throws. The scroll wheel sets the
  reach; scroll a held part back to your mouth to eat it. No more G (grab) or F (rip) keys, and the
  special move is E only.
- **VR works the same way:** hold grip and the first turtle or part your hand touches is grabbed. Each
  hand holds its own thing.
- **Dark, readable UI.** New palette: near-black, charcoal, bone and dried blood, with ember, moss and
  blood-red for highlights. No more beach colours. Every panel is dark and every text is light, with a
  thick black outline and at least 7:1 contrast. Small HUD text is bigger, so it reads in VR at 1.5 m.
- **Darker maps.** The Jungle and the Dunes are now giant caverns under rock roofs with stalactites, and
  the Tunnels are darker. Light comes only from flickering torches, lanterns hanging on ropes and glowing
  mushrooms, with thick dark fog. The Beach (Escape the Island) stays open, at stormy dusk: a bruised sky,
  a low red sun, rain, lightning and thunder. The lobby is the nest at night, ringed by torches.
- **Landmarks:** a giant fossil ribcage (Jungle, Tunnels), a colossal fossil shell propped on rocks
  (Dunes), and a leaning lighthouse with steps spiralling to a torch-lit top (Beach).
- **More to climb and hide in:** climbable rock walls with holds and a ledge on top, thick roots hanging
  from the roof to climb and swing on, rock hoods to crouch under, and tall fungus thickets.
- **Sound.** Recordings are used when they're in the project (CC0 packs on the way, credited in
  docs/AUDIO_CREDITS.md), with code-made sounds otherwise. Every world sound gets a slight random pitch
  and a natural falloff. Caves (and the lobby) have reverb and echo. New sounds: chomp, thunder, and
  turtle and bird voices.
- **Polish.** Hit-stop on rips and chomps, screen shake on PC (a rumble in VR instead), turtles yelp
  when grabbed, thrown or ripped, the bird cackles when it catches, dust where hands slap surfaces, and
  every creature but you breathes while idle.

## 2026-12-07 (more fun, blood, grabbing, birds, gritty look)

Made on Alfies_Dell.

- **BOT MODE on PC.** Playing without a headset is always offline against a full match of bots (7: as a
  turtle, 6 AI turtles and the AI bird; as the bird, 7 AI turtles). "BOT MODE" shows on the HUD and the
  lobby computer. Online multiplayer is VR only. PC perks stay: infinite seaweed, everything unlocked.
- **Updates without closing Unity.** A small editor command bridge lets rebuilds, screenshots and test
  builds run inside the editor that's already open (see HOW_IT_WORKS, Building and checking).

- **Earn seaweed by playing.** You start with 0 and earn it: +2 for playing a round, +6 for surviving,
  +8 for winning, +4 per egg you bring home, +3 for reaching the ocean, +3 per turtle you catch as the
  bird, and a +10 daily bonus on your first round of the day. A seaweed counter sits top right in the
  HUD and "+N SEAWEED" popups rise when you earn. Shop prices are now 35 to 75 (a few rounds each).
  Infinite (and nothing banked) in PC mode.
- **Game feel.** Snappier arm movement (stronger, more predictable flings with a soft speed cap, a brief
  wall grip), haptics and touch sounds, slow-motion "catch moment" with a flash and a crunch, a
  "GOT ONE!" banner, shorter rounds (Purge 2:00, Egg Steal 2:30, Escape waves 30 s), quicker intro,
  countdown and results, and the next vote starts straight after a round.
- **Special moves.** A or X (VR), E or right mouse (PC). Turtles **tuck** into their shell and roll
  (can't be caught for 0.6 s, 4 s cooldown). Each bird has its own move (see Birds). A badge bottom left
  shows the move, its icon and a bar that fills over the cooldown.
- **Objective arrow.** A pixel compass arrow low in your view points at what to do next (the nearest
  turtle, an egg, the burrow, the thief, the ocean) with how far it is.
- **Blood.** Catches and ripped flippers burst into chunky dark-red pixel blood that drips, splats on
  the ground and fades after a few seconds. BLOOD key on the lobby computer turns it off (remembered);
  with blood off you get the old dust puffs. Default on.
- **Grab, carry and throw players.** Grip (VR) or hold G (PC) near someone's body, shell or flipper to
  pick them up; let go with a swing to throw them (speed capped). The bird can grab turtles, turtles can
  grab each other. There's no struggling free: you stay held until they let go or throw you, the bird
  rips or squeezes you, or the round ends. A bird that keeps hold of a turtle for 2.5 s catches it. Online,
  each player still only moves themselves: the holder says who they hold, and the held player hangs
  from the holder's hand on their own machine.
- **Rip off flippers.** As the bird, grab a turtle's flipper and yank your hand away hard (or press F in
  PC mode) to rip it off, with blood (or a puff). That turtle can't move with that hand for the rest of
  the round; losing both counts as caught. Synced online.
- **Unlockable birds.** Five birds, all legless and grim, each with its own model and move. Pick with
  the BIRD key on the lobby computer; a locked bird shows its price and ENTER buys it with seaweed. All
  are unlocked in PC mode.
  - Vulture (free): dive, a fast lunge with a screech that makes nearby AI turtles panic.
  - Frigatebird (150): glide dash, a long, low, fast glide.
  - Owl (180): silent (no touch sounds, no screech); night eyes shows every turtle through walls for 3 s.
  - Gull (200): stun screech, turtles within 6 m can't move for 1 s.
  - Shrike (240): impale, a quick stab; your next grab in 3 s is an instant catch. The shrike also
    squeezes a held turtle out in 1.5 s instead of 2.5 s and rips flippers more easily.
- **Gritty, cohesive look.** One palette and shading for everything: muted, darker earth tones, grime
  and weathering on every surface, a slight rim light, heavier fog, a hazy sky and a moodier colour grade.
  Every texture uses the same pixel size. Turtles are less cute: smaller heads, narrow eyes under heavy
  brows, a hard mouth instead of a smile, olive skin, scuffed and scarred shells split into segments.
  Still no legs and no snout. The lobby lost its palm trees, and the cracked egg's zigzag line is now a
  thin, tapering, branching crack.

## 2026-12-07

- **New look for all the UI.** Our own chunky pixel font, Shell Pixel (drawn pixel by pixel in
  `Tools/fonts/make_shell_pixel.py`, no outside font), in a beach palette: sand, cream, deep sea, seaweed
  green, coral and sunny yellow. Text sits on pixel-framed panels with rounded corners and a bevel.
  - Lobby computer: glowing sea-green terminal text in a dark sea frame, faint scanlines, a turtle in
    the corner, coloured fields.
  - Keyboard: pixel labels; keys squash and bounce when pressed and glow when you point at them.
  - Map vote: sand cards with the map name, a tally badge that pops when votes land, a glow on the card
    you point at; your vote turns the card shell-white, the winner turns green; the countdown turns
    coral and pulses in the last 3 seconds.
  - HUD: messages on framed banners with pixel icons (turtle, bird, clock, egg, crown, seaweed); the
    countdown numbers pop; the status bar turns coral and pulses in the last 10 seconds, like the big
    map clock.
  - Shell Shop: price tags are sand cards with a seaweed coin (green when worn, coral when you can't
    afford it); items glow when pointed at and bounce when poked.
  - Online name tags on small sea panels, with a mic icon while someone talks (crossed out if muted).
- **MUTE key** moved to the front row between M and ENTER (it overlapped K and L). Needs a lobby rebuild.
- **Rebuilt in Unity** (Build Everything on Nates-PC): the lobby, the Jungle, Dunes, Beach and Tunnels
  maps, the legless bird, bigger heads, cosmetics and the network prefabs. The old one-scene-per-mode
  scenes are gone. Normcore 3.7.0 is installed and the multiplayer code is switched on.

- **Play starts in the Lobby.** Pressing Play in Unity used to play whatever scene was open (so you could
  start inside a map instead of the lobby). Now Play always starts in the Lobby, at the spawn under the
  entry tunnel, and the Lobby is scene 0 in Build Settings (the empty template SampleScene is gone).
  Until the new map scenes are built, a mode hole loads that mode's own older scene instead of failing.
- **Multiplayer with Normcore (first pass, written, not yet tried in Unity).** Private rooms from the lobby
  computer (CREATE makes a 4-letter code, JOIN types one, LEAVE goes offline), quick play when you drop
  into a mode hole while not in a room (a public room for that mode, up to 15 people; if it can't get
  online you play with AI as before). Everyone sees everyone's turtle (head and flippers follow the
  player), name tag, shell colour and outfit. Proximity voice chat with a speaking dot; MUTE key on the
  computer, M in PC mode. In a room, a mode hole starts a map vote for everybody; the room's host counts
  the votes, picks one player at random to be the bird, and everyone loads the map and starts together.
  Catches, caught players and carried eggs are shared. Your Normcore app key lives in
  `Assets/Extinction/Resources/NormcoreAppKey.txt`, which git ignores (never commit it). Without the key,
  the computer shows "online not set up" and the game plays offline.
- **Maps separate from modes, map voting, winding paths, Tunnels map, Shell Shop, bigger heads**
  (written, not yet rebuilt in Unity): four maps (Jungle, Dunes, Beach, Tunnels) with barriers that make
  you wind round; a 12-second map vote after a mode hole; cosmetics and the Shell Shop; turtle and bird
  heads about 1.4x bigger.

- **No legs on any character (design rule).** The bird lost its legs and talons: its body is longer
  and ends in a hem of long tattered feathers that hangs about 0.3 m above the ground, so it drifts
  like a ragged cloak. Its head is still at the same height, so VR feels the same. The pop-apart no
  longer has leg pieces. The rule is written in HOW_IT_WORKS.md.

- **Unity version.** The project now opens with Unity 6000.3.3f1, the version installed on Nates-PC
  (it was made with 6000.3.30f1). It opened and compiled with no errors. Unity picked slightly
  older versions of two helper packages (Burst, Collections) that come with 6000.3.3f1.
  Backup of the project from before this change: branch `backup/pre-6000.3.3f1`, tag `pre-6000.3.3f1`.
- **Turtle.** No legs any more: the body and shell sit on the ground, and the arms (paddles) stay.
  The shell is a bit wider and taller than the body, so its rim shows round the sides when you look
  at the turtle from the front. Still a clean round head, no snout, plain black dot eyes on the
  sides, a small closed smile, a cream belly, one green skin colour and 4 shell colours with
  horizontal plate bands.
- **The bird (new).** A tall (about 2.4 m), thin, hunched creature covered in ragged near-black
  feathers with a faint oily blue sheen. Too-long neck, small head, long hooked pale beak, four
  small pale glowing eyes, long gangly wing-arms ending in bony clawed fingers with a fringe of torn
  feathers, and skinny backward-bending legs with talons. Same toon/pixel look as the turtle.
- **Game modes finished and playable.** Dropping into a hole in the lobby starts that mode.
  You play solo: as a turtle against an AI bird (with 2 AI turtle friends), or as the bird against 4
  AI turtles. Your role is random; in PC mode press B (bird), T (turtle) or R (random) to choose.
  Each round: role reveal, 5-second countdown, play, result (+ seaweed), back to the lobby.
  - **PURGE**: survive 3:00 in a jungle island clearing, or (as the bird) catch every turtle.
  - **EGG STEAL**: three nests on a beach, one egg each. Carry all three to the home burrow
    within 4:00. Carrying slows you down; a caught carrier drops the egg, which goes back to its
    nest after a while.
  - **ESCAPE THE ISLAND**: wait in the nest hole for the horn, then run down the long beach to
    the ocean past the bird. The water is safe. Three waves; anyone still on the sand when a
    wave ends is out.
- **Catching.** When the bird catches a turtle it pops apart into its pieces with a puff of
  pixel dust and a squeaky pop (no gore), and the turtle comes back as a see-through ghost
  that floats around. If it's you, you can fly around and watch (PC: WASD, Space up, Ctrl down).
- **Three maps (new).** All generated from code, organic and stylized, with climbable rocks:
  - PURGE: a jungle clearing with big trees, palms, ferns, rocks, hollow logs you can crawl
    through, tall grass to hide in and old stone ruins (pillars, walls, an arch, an altar).
  - EGG STEAL: rolling dunes down to the sea, three twig nests with glowing eggs, a home burrow
    with a sign, driftwood, dune grass, palms, rocks.
  - ESCAPE THE ISLAND: a nest hole with hatched egg shells at the top of a long beach, driftwood,
    rocks, seaweed and tide pools to dodge round, dunes and palms on both sides, the ocean at the end.
- **AI.** AI turtles run from the bird and go for eggs / the sea. The AI bird hunts the nearest
  turtle, screeches when it gets close, and rests a moment after each catch. Tuned so it doesn't
  catch everyone in a few seconds.
- **Seaweed** (the currency): +50 for a win, +10 for playing. Infinite in PC mode.
- **Tools.** `Extinction > Build Bird`, `Build Game Maps`, `Take Screenshots (bird + maps)`,
  `Play Test All Modes` (plays every mode automatically and logs what happens), and
  `Build Everything` now does all of it.

## 2026-12-06

- Project created (Unity, Quest VR), arm locomotion (no joystick: push off surfaces with your
  flippers), stylized toon look with pixel textures and a pixel sky.
- Turtle avatar with 4 shell colours; you only see your own flippers.
- The lobby: the inside of a giant sand nest with an entry tunnel, the computer with a huge
  antenna, a pokable keyboard (room code, name, shell colour), three mode holes and giant eggs.
- PC test mode (mouse + keyboard) for testing without a headset.
- Turtle redesigns (rounder head, dot eyes, cream belly).
