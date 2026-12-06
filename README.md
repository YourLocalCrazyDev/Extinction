# Extinction

A VR game for Meta Quest, made in Unity.

## Requirements

- **Unity 6000.3.30f1** (Unity 6.3 LTS), installed through Unity Hub with:
  - Android Build Support (with OpenJDK and Android SDK & NDK Tools)
  - Windows Build Support (IL2CPP)
- Git and [Git LFS](https://git-lfs.com)

## Getting the project

```
git lfs install
git clone https://github.com/YourLocalCrazyDev/Extinction.git
```

Then open the `Extinction` folder in Unity Hub (Add > Add project from disk).

## Working on two PCs

Before you start: `git pull`. When you stop: commit and `git push`.
Close Unity before pulling if someone changed scenes or prefabs.

## Playing

Open `Assets/Extinction/Scenes/Lobby.unity`.

### In VR (Quest Link / Air Link)

Connect the headset, then press Play (or **Extinction > Play In VR**).
There is no joystick: put a flipper on a surface and push to move, push off to jump.
Poke the computer's keyboard keys with the tip of a flipper.

### PC test mode (no headset)

PC mode switches on by itself when no headset is running. To force it:

- In the editor: **Extinction > Play In PC Mode** (Ctrl+Shift+P).
- In a Windows build: start the game with `-desktop` (use `-vr` to never use PC mode).

| Key | Does |
| --- | --- |
| Mouse | Look around |
| W A S D | Walk |
| Shift | Run |
| Space | Jump |
| Left click | Poke what's under the crosshair (keyboard keys) |
| Esc | Free the mouse (click to grab it again) |

### The lobby computer

Type a room code (up to 8 characters) on the keyboard, then JOIN or CREATE
(CREATE with no code makes one up). NAME lets you type your name (ENTER saves it).
COLOUR changes your shell. DEL deletes, LEAVE leaves the room.
Multiplayer isn't in yet, so JOIN / CREATE just show the code on the screen.

## Rebuilding the art

Everything in the lobby is generated from code. **Extinction > Build Everything** rebuilds
the textures, materials, the turtle, the lobby scene and the screenshots
(into `Screenshots/`, which git ignores).
