POSTOPIA   /   STORK COURIER   /   Unity 6
==========================================

1. Copy Assets/Stork into your Unity project's Assets folder. Keep the Models
   folder at Assets/Stork/Models. Allow scripts to compile.
2. Run Tools > Postopia > Build Stork Legacy Prefabs. This reimports only
   these FBXs and makes Stork_Character.prefab and Stork_Arms.prefab in
   Assets/Stork. Repeated runs update them and relink the Player.
3. Drag the body prefab into a test scene beside the frog at scale 1.
   Check facing direction, feet and materials. If the body is white or pink,
   use your project's Lit shader with Stork_Albedo.png on the body material.
   Preserve the separate accessory materials.
4. Add a serialized GameObject reference on the existing player visual
   component. Assign Stork_Character.prefab in the Inspector. This folder
   isn't under Resources. Use the same team selection for match intro,
   bots and network players. Refresh on team assignment and respawn.
   For postmen only, instantiate the stork under the existing visual pivot
   and skip frog mouth setup. Keep player physics, 2 m collider, movement,
   stun and scoring on the existing player object. Rotate only the visual
   pivot if needed. Hide the local player's world body from their FPS camera.
5. Use the prefab's Animation component. State names are case sensitive.
   CrossFade on state CHANGES. Play Jump and Peck once, then resume the
   correct locomotion state. Trigger Peck from the existing game event.
   Keep reach, hit timing and displacement in gameplay code.

                      Standing         Moving
Empty                 Idle             Run
Box                   Carry_Idle       Carry_Sprint
Can or crisp bag      OneHand_Idle     OneHand_Sprint

Attach box art at ParcelSocket and small items at SmallItemSocket.
Calibrate per-prefab grip offsets with your actual meshes. Hide the other
prop on each swap. Apply procedural finger grip after animation in LateUpdate.
Finger chains are Left/Right HandIndex1..3, HandMiddle1..3, HandRing1..3
with mixamorig: prefix, e.g. mixamorig:RightHandIndex1. Some importers
strip namespaces, so allow an exact suffix after the colon.

Optional viewmodel
Use Stork_Arms only under the owning postman's FPS camera. It has separate
clips and its own framing. Keep frog arms available for gadgets until you
have ported their animations. The body peck drives neck and head with a
closed beak. The FPS version moves the arms only.

Validation
Body 27,686 triangles, 1.8 m rest height. 2048 px albedo. Legacy clips
Idle 3 s, Run 40/60 s, Jump 1 s, Peck 39/60 s. Test host and client with
both teams, a late join, box to can to crisps, drop, peck and respawn.
This package supplies visuals only. It does not patch FrogVisual.cs.
