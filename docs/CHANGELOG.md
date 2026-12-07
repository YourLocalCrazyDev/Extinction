# Changelog

Every change to the game, newest first, in plain language.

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
