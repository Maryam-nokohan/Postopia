# Adding your sounds

## Install
1. Back up your project (or commit it).
2. Copy the `Assets` folder from this zip into `PostmenVsThieves/`, and let it replace files.
   If you changed any script after sending me the project, merge those files by hand (see the list below).
3. Open Unity and wait for it to compile.

## Add a file
Menu **PvT > Sound Checklist**, find the slot, click **Add file**, pick your audio. It is copied and renamed for you.
By hand: put it in `Assets/Resources/Audio/SFX/` or `.../Music/`, named exactly as the slot (`jump.wav`, `menu.mp3`).

Click **Add file** again to add a variation (`footstep`, `footstep_2`, `footstep_3`); one is picked at random.
An empty slot is silent and causes no error.

## Start with these
menu, match, ui_click, footstep, jump, package_pickup, delivery_done, slingshot_fire, dizzy, tongue_attach,
tongue_steal, tongue_break, peck_hit, cowboy_ambush, win, lose

## What to pick
- Short effects (under 1 s): clicks, steps, hits. Trim the silence at the start or they feel late.
- Loops (`tongue_reel`, `struggle_loop`, `laptop_typing`, `hacked_loop`, `portal_loop`, `car_engine`, `ambient_*`): must repeat without a gap. WAV or OGG loop cleanly; MP3 often leaves a small gap.
- Sounds that come from a place in the world work best as mono files.
- Music: a calm track for `menu`, a driving one for `match`, a faster or tenser one for `rush`.

## Volume
Pause menu > Settings > MUSIC / SOUND (each click adds 20, then wraps to 0).
The main menu's "MENU SOUND OFF" still silences the menu music and clicks.

## Git
Your `.gitattributes` sends `*.wav` to Git LFS, so have LFS installed before you commit WAV files.
