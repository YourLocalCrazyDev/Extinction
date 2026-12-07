# Changelog

Every change to the game, newest first, in plain language.

## 2026-12-07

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
