# Postmen vs Thieves (prototype)
## Setup
1. Unzip, then in Unity Hub: Add project from disk. Use Unity 2022.3 LTS.
2. Wait for packages to install, then run menu **PvT > Build Game Scene** (once).
3. Press Play, click Host, click the Game view, press Enter to start.
Second player: File > Build Settings > Build, run the build, Join with 127.0.0.1
(or the host's LAN IP; allow UDP 7777 through the firewall).
If input errors appear: Project Settings > Player > Active Input Handling = Input Manager (Old).

## Controls
M full map, Left Shift sprint, WASD move, mouse look, Space jump / hold on yellow ladders, Left Ctrl slide,
E steal (thieves), Q/F/R gadgets, Esc free the mouse.
Teams alternate by join order: host = Postman, second = Thief.

## Replacing art
Add your models as children and hide the cube's MeshRenderer; keep colliders.
Keep these names: markers (PostOffice, Garage, Delivery_N, *Spawn, PortalSpot_N,
UndergroundExit, ExitReturn), "Ladder...", and Player's "Body" (needs a Renderer) and "Box".
Adjust match length on Assets/Prefabs/Game, movement on Assets/Prefabs/Player.

## Not included
Internet matchmaking/relay, sound, animation, branded interactive ads, cheat protection.

## Updating from version 1
Run PvT > Build Game Scene again and choose Overwrite (this replaces the old scene and prefabs).

## Colours
Orange jump pad, cyan boost, brown mud, red shock plate or hunter (drops package), light blue updraft,
teal vanishing platform, purple teleporter, yellow ladder, white moving car, green delivery,
blue Post Office, maroon Garage, pink ad slot, magenta disc random portal.
City layout lives in Assets/Editor/City.cs.
