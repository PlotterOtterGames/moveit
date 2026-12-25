# Tundu (formerly "MoveIt"): handoff for the next session

Read this first. It is the state of the project as of **2026-11-11**, written so a new session can continue
without the old conversation.

## The product
**Tundu** ("Tundu!" = "move! shake it!"): a cheap **Android TV box + USB camera** that plugs into any TV and runs our
own **motion games** (Kinect-style, camera only, no depth sensor). Target: **families at home in Albania** (later
Kosovo, North Macedonia, the diaspora), retail **≤ €99**, solo developer, **< €500 before first sales**.
Albanian-language UI is a selling point. **No ads, analytics or IAP SDKs** (kids' camera device, privacy).
Code identifiers still say MoveIt (C# namespaces `MoveIt.*`, Java package `al.moveit.motion`, Unity menu *MoveIt*,
folder `unity/MoveItGames`): internal only, renaming them is optional churn. Product name, app id
(`al.tundu.games`), icon and APK name (`Tundu.apk`) come from `brand.json`.

Plans: `docs/plan.md` (original business and tech plan) and `docs/production-plan.md` (current roadmap P1–P5).
The user writes informal English, wants clear recommendations rather than option lists, and is the developer.

## Current status
- **Phase 0 (PC prototype): done.**
- **P1 "recognition on the box": done** except the hardware-specific parts. The camera AI runs **inside the APK**.
  Tested end to end in the **MuMu Player** emulator with the laptop webcam: GPU, full model, 30 fps, ~10 ms per
  frame, body tracked, Fruta (since replaced by Vishu!) playable by moving.
- **Motion polish (2026-10-08): done**, after the user said it felt "not responsive enough". Measured offline first
  (a simulator mirroring the C# filters and gesture rules on realistic sidesteps, knee-dip jumps and swipes), then:
  body-relative One Euro filters (`OneEuroFilter` takes a scale = torso length; smooth track trails fast moves ~3×
  less), **jumps that start with a knee dip are jumps** (before: 0–8 of 20 realistic jumps detected, the dip was read
  as a crouch and blocked the jump; now 20/20, 45–65 ms after take-off), lane look-ahead (sidestep switches ~60–100 ms
  sooner, never on leans/sway), every packet processed (none dropped when the game runs slower than the camera),
  Runner lane change eases out. Android: camera auto-exposure floor ~30 fps (no 15 fps in dim rooms), reused frame
  Bitmap (no 1.2 MB allocation per frame), `preferMinimalPostProcessing` (TV game mode via HDMI ALLM).
  New test player `fake_sender.py --script jumps` + PlayMode test `RealJumpsWithKneeDip_AreJumpsNotCrouches`.
- **P2 Brand: name and brand kit done, waiting for the user's review.** Name **Tundu** (checked 2026-10-07: TMview
  clear in classes 9/28/41, only two food marks; tundu.al/.com.al/.games/.app had no nameservers; tundu.com taken but
  unused; no Play app). Runner-up was "Kërce". Logo = our own rounded-stroke lettering, the last "u" is a kid cheering
  mid-jump (arms = stems, coral dot = head). Palette Sun #FFC93C / Coral #FF5A4E / Sky / Grape / Leaf on Night
  #141938. Fonts **Fredoka** (titles) + **Nunito** (text), both OFL with ë/ç: not in the repo yet (downloading them
  needs the user's OK). Brand board artifact: https://claude.ai/artifact/67UD2gv3nGtbfDcBLSfr5R. New tagline
  "Luaj me gjithë trupin!" and the board's Albanian sample strings need the user's review. User to do: register
  tundu.al, later file the mark in Albania (DPPI), check Kosovo.
- **Music, sounds and Runner polish (2026-10-08).** The user wants **all music to sound like Wii games** and to
  change it themselves (see `music/README.md`). Original tracks composed as code → editable MIDI (`music/midi/`)
  → rendered by our own numpy synth (`tools/music/`) → OGG in `Assets/Resources/Music` (menu, runner, dress, runway,
  bowling, jingle_win, jingle_gameover) + 24 SFX in `Assets/Resources/Sfx`. `GameAudio` plays them by file name
  (drop-in replaceable), hooked into the menu and all three games. (Vrapo!'s look of that day is gone: next bullet; its shaders `Tundu/Toon`,
  `Tundu/Sky`, `Tundu/Fx` live on in other games.) Not yet: Bowling art and visual polish, HUD restyle (that's P3).
- **Vrapo! rebuilt (2026-12-23, user: "analyze the dino game ... many models have inconsistencies, are not properly set up and have defects. the
  performance is not good, it isnt very responsive to the player inputs, especially jumping. the ui elements are not good aswell. make it production ready,
  without making it look like ai slop ... every detail should have a well thouht reasoning behind it (for example ai keeps adding text everywhere)").** The third
  Vrapo! (2026-10-08 the first dino, 2026-11-18 the "console polish": both in git up to bbcd27f). What was wrong, found first: trunks cut off in the
  air, black undersides, leaves off their stems, stones with gaps, a 2 m boulder with a 6 m hitbox, bushes sliced by the camera, the results showing
  Dino's back; ~70 kinds of props in the way of the three things one has to read; ten texts and numbers on the screen; 30 fps with the main
  thread at 15-20 ms; **a jump was called ~55-65 ms after the feet had left the floor, the chain added ~130, and Dino's arc then took 0.4 s to its top: he
  peaked when the player had landed**, and a jump called in the air was thrown away. **Now**:
  (1) **The body** (`RunnerReader`, engine-free; `RunnerInput` feeds it every pose): the torso's middle straight from the camera, no filter in
  between: a jump is the push-off itself (rising after a dip, two pictures in a row still speeding up, or rising alone), called -7 .. +11 ms round the
  feet's leaving with a dip, +47 without (the old rule +45 .. +65), false ones 0 % on simulated ducks, steps, running on the spot, arms up, 0.3 % on quick
  bobs; a duck on its way down; a lane by the step, with a wider way back. Check a change with **`tools/motion/runner_bench/bench.sh
  [recordings]`** (seconds; the old rule beside it; box-2026-11-01/session-20261101-122436 has three real jumps). Dino shows the body between the
  moves as well (leans with a half step, dips with the knees).
  (2) **The rules** (`RunnerRules`, `RunnerTrack`, `RunnerPilot`: engine-free): the jump is up at once (0.2 m in the first picture, over a tree in three; 0.62 s,
  1.5 m), one asked for in the air is kept 0.26 s, a duck in the air comes down fast; over the fallen tree a jump may come 390-465 ms early or late; **on a
  touch the world stands still 0.15 s and a move the camera only shows then still saves him** (`TouchHold`). **Eggs are what saves one**: with eggs a bump
  costs them all (they hop away) and he stumbles on, without any the run is over. The score is the metres (`runner.metres`; the old points `runner.best`
  aren't converted); the best run stands in the valley as a gate of pennants. Gone: points, golden eggs, landmarks, milestones, the race bar. The
  course's first three rows are the three moves, eggs before; every course can be run (`RunnerTrackTests` lets the pilot run 120 of them).
  (3) **The look: the old lush one on clean models** (the same evening; the first rebuild was plain flat toys, the user: "you got rid completely of the
  artstyle. now it looks so cheap. cant you find a mix, with the old artstyle but the models done correctly and still being performant"; that one is in
  `D:\Backups\vrapo-plain-2026-12-23`). **Keep this style**: painted gradients from teal to lime, a dense jungle, a textured path with a ragged grass edge,
  sandstone walls, the volcano with its lava, bright green Dino with the red scarf, spotted eggs, the orange lettering. The models (`art/vrapo`, README
  there; **`vrapo.blend` is the user's to change by hand**, text *Export to Tundu*; `run.sh --export | --preview`; `--make --again` writes it anew): low cages
  with a subdivision, everything closed and standing in the ground. A part's paint is a rule (`vk.RAMPS`, `over`, soft noise) kept in the corner attribute
  `Paint` (alpha = how much the wind moves it), times its material's colour. Dino (`dino.py`, `rig.py`: 15 k triangles, 9.6 k exported, 13 clips, two scarf tails; Vishu!
  and Gara! show him too: keep his bones', clips' names); eight things in the way, each one meaning (`pieces.py`; brown wood = jump: `Log`, `Trunk`; a bar at
  head height = duck: `Dolmen`, the blue `LongNeck`; round and tall = go round: `Boulder`, the violet `Horned`), measured into `RunnerSizes.cs`; 26 plants and
  stones (`plants.py`; `twin` = the plainer one for far away). The valley = six stretches of 24 m (`valley.py`: `HEROES` placed by hand with a clearing
  each for the long-neck, `VERGE`, `EDGE`, `BACK` fill the rest). `bake.py` works out the light of a whole stretch (openness,
  six soft sun rays, a warm rim) into the corners; the game multiplies it with the hour's colours (`RunnerWorld.Hour`: morning, day, golden, sunset, night,
  dawn, a new one every 400 m).
  (4) **Drawing** (`RunnerWorld`, `Shaders/Vrapo*`): no lamp, no shadow map, no post. A stretch is two meshes: its things (`VrapoPlace`, all at the vertices, no
  texture) and its floor (`VrapoGround`, one read of `vrapo_ground.png` from tools/vrapo/ground.py: grass blades, pebbles, the path's edge); haze by distance,
  the wind in the vertices; a soft shade under each thing in the way (`VrapoShade`); eggs instanced; Dino reads one picture of a ball (`VrapoToy`), his
  shadow is his own mesh laid flat (`VrapoShadow`); a few petals drift.
  (5) **The screen** (`RunnerHud`, tools/vrapo/hud.py's sheet, `logo.py` the lettering, one draw): the only word is the name. A small white person shows what to
  do (stand, hands up, the move over the first of each kind until one has done it), eggs left and metres right while running, the metres and the flag
  after. No skeleton in the corner: Dino is the mirror. `RunnerStrings` is gone: no Albanian to review.
  **The lush look's speed (2026-12-23 evening**; docs/hardware.md "Vrapo!'s lush look"): on the box **58-59 fps** of 60 by itself (main 9.4-10.2 / render 6.2-6.7 ms, the GPU works 252 of
  its 600 MHz; the afternoon's 340), the plain build 58.1 the same evening; seven minutes on end 58-59 (one half minute 53.6), 67.5 -> 70.5 °C, the clocks never trimmed (the limit is 78); with the scripted player over Wi-Fi 55-56 while screenshots were taken. **What
  slows this box is its memory**: Unity's threads take 11 cycles an instruction, waiting; the GPU, NPU and camera read from the same memory (a fixed 780 MHz, box-os.md item 21), so
  every corner drawn slows every thread. So: beside the path half of a plant's triangles (`export.py` `pieces`; `FINE`: flowers and ferns more), from 26 m on half of the plain
  twins, from 50 m a third and only what's big, from 98 m only what looks over the bend of the world (`Stretch<n>` A, B, BFar, Far, Last, Over; `valley.py` NEAR, LAST, OVER =
  `RunnerWorld` NearUntil, LastFrom, OverFrom: change both), `bake.seen` leaves out what no picture can show; half a near stretch 9.5-12.5 k corners. Measure with
  `unity/captures/vrapo/long.sh 19 "name|PerfLab settings" ...` (runs on the box itself, every thread's share; put `"nothings|hide=things"` beside it: for minutes after an install Google's
  services cost up to 6 fps), `onprof.sh` (cycles and cache misses). `VrapoPack` packs the corners (`unity.sh reimport` after changing it). Checked after all this: PlayMode
  `RunnerGameTests` 3, `KartGameTests` 4 (its sky test needed clouds in view by luck: now a cloudier sky), Vishu!'s 7, EditMode Runner + Common 27, the quick 12; the scripted player on
  the box, no errors. The box runs `builds/android/Tundu-vrapo-lush5.apk` (with that evening's Vishu!; the plain one is `Tundu-vrapo.apk`).
  **The numbers from here on are the plain build's.** **On the box** (docs/hardware.md "Vrapo! rebuilt, on the box"; 60 fps, 0.7 of the screen, the camera's fast mode, `Power.Quick`, lite): **59 fps** by itself (the old
  one 30, 35-43 uncapped), main 9-10 / render 5.5-6 / GPU 8.5-9 ms, 57-58 with fake_sender's player over Wi-Fi; **from the body to the HDMI 90 ms** (130 on 12-21, 154 before),
  so with the earlier reading Dino leaves the ground ~100 ms sooner than he did; eight minutes on end 59.2-59.8 fps, 64 -> 67.5 °C and flat at the end, the clocks never trimmed. It holds its own pace (`RunnerGame.KeepPace`: 60 with somebody there, 30 after 3 s,
  10 after 30). That build: `builds/android/Tundu-vrapo.apk` (before it `Tundu-dueli-plain.apk`; the `Tundu.apk` of 12-22 is `Tundu-2026-12-23-before-vrapo.apk`).
  PerfLab: `autoplay=1` (runs itself, nothing stops it), `hour=<metres>` (holds a light), `hud=0`, `nosave=1` (a scripted player's record isn't kept). **Tests**: quick runner
  `R=unity/MoveItGames/Assets/Games/Runner; tools/logic-tests/quick/run.sh -- $R/Scripts/Runner{Rules,Sizes,Track,Pilot,Reader}.cs
  $R/Tests/Editor/Runner{Track,Reader}Tests.cs` (12, seconds), PlayMode `RunnerGameTests` 3 (port 5032; ~2 min; pictures `unity/captures/vrapo/*.png`: the
  scripted player starts a run, jumps, slides, changes lanes; the game runs 900 m by itself without a touch; bump, down, record). Unity from the command line:
  `unity/captures/vrapo/unity.sh scene|edit|play <filter>|apk`; the box: `box.sh`, `live.sh` there and in `unity/captures/runner-20261223`.
  **The old files** (Valley.fbx, runner_ui, ground_detail, Valley*/Fx* materials, Tundu/Valley, Tundu/ValleyFx, art/runner's valley/dino, tools/runner) are used by
  nothing any more and not in the APK; deleting them waits for the user. **Stay**: the old props Gara!'s dino valley uses, `Tundu/Hero`, `Hero.mat`,
  `art/runner/kit.py` (art/boxing uses it). **Not yet**: the user's and a child's play test (above all the jump, and whether losing the eggs reads as "saved").
- **What is the same round every game (2026-12-25**, the user asked for "an evaluation" of "what polish can you do for the system", then "fix all"): pausing, the way home, a missing camera, the first start, the clock, the photos.
  (1) **One pause card** (`GamePause` + `GameNavigation` in Games/Common, drawn by `Shell/Scripts/SystemScreen`): Back or the remote's **Home button** in a round stops the whole world (`Time.timeScale` 0, `AudioListener.pause`) and shows the game's name and Vazhdo / Nga fillimi / Dil; going on counts 3-2-1. On a
  title, where nothing is lost, Back goes home at once; Boks! and Dueli! go to their own menu first. **Every game's `Update` begins with `if (GameNavigation.HandleCommonKeys(inPlay, toTitle, counts)) return;`** (true = stand still): `inPlay` = a round is running, `toTitle` = the game's own way back to its title (else its scene
  is loaded anew), `counts: false` = nothing runs away (Pikturo!). A new game only has to say these. Before, Back threw one out of a match without a word and Home did nothing.
  (2) **The curtain** hides every way home (`GameNavigation.Go`). (3) **The camera may be plugged in whenever** (`CameraPresence.java`, engine-free, `tools/motion-java-tests/run.sh`: 87 checks): the service looks once a second, CameraX is shut down and started anew for a camera that came later (it lists cameras only as it starts). Gone in a game for
  1.2 s = one card with a drawing, "Lidhe kamerën në USB", and on by itself when it is back; a family has only "Dil" there, the admin also "Pa kamerë". PerfLab `camgone=1` pretends it is pulled out (the real CameraX is closed), `0` puts it back.
  (4) **The first start** (`FirstStart`, once a box, after the boot film): language, Wi-Fi (can wait), the camera's place with its live picture until somebody is seen from head to knees. Settings -> Kamera opens that last step on a family's box, the pose AI's test screen for the admin. (5) **The clock**: the box is set to Europe/Tirane once
  (`BoxClock.java`: as the device's owner, else `su`; `provision.ps1` too). (6) **Photos** (`PhotosPanel`, Settings -> Fotot): Pikturo!'s and Vishu!'s, to look at and delete (asks once more; Pikturo!'s small copy on its wall goes too).
  (7) **`BuildKind`** says admin or family for all assemblies: a family's box takes body data only from itself (`MotionSystem.OwnBoxOnly`; the admin's from the Wi-Fi, for fake_sender), has no PerfLab, no language key and no hand-delay test on the up arrow.
  **Tests**: PlayMode `SystemScreenTests` (every game: stands still, goes on, goes home; pictures `unity/captures/system/*.png`), from the command line `unity/captures/system/unity.sh`, every touched game's own suite `suites.sh`, in MuMu `mumu.sh <apk>`. (2026-12-25: 28 of 28 with
  `HomeScreenTests`; PlayMode of every game with a suite 109, EditMode 487 (the nine games of the row, Zana!, motion, Common), none failed; `MoveIt.Motion.Tests` needs a Unity of its own: a game's rig lives on into the next suite.) **The APK: `builds/android/Tundu-system-1.apk`** (the main folder of 23:25 with every game); in MuMu the first start, the pause, the count, Home, the camera out and in (the real
  CameraX closed and opened within seconds), no errors.
  (8) **Never two engines** (`OneEngine.java`, found in MuMu): the app started as an ordinary app (`am start -n`, a shortcut) lives in a task of its own, and Home then opened a second copy as the home screen: two Unitys in one process crash for ever, the box stands on the start picture. Now the second copy ends the process before its engine starts and
  Android starts the home screen anew. **Start it from scripts as the home screen**: `am start -a android.intent.action.MAIN -c android.intent.category.HOME -n al.tundu.games/com.unity3d.player.UnityPlayerActivity` (`run-on-mumu.ps1` and tools/dev do; `unity/captures/system/home.sh` tries both ways).
  **Not yet**: a camera really pulled out and put back on the TV box, the zone and the Home button there, the user's look, a keystore; Tenis!'s old look and Bowling's still show their grey screens under the card. New Albanian for the user's review: "Vazhdo", "Nga fillimi", "Dil", "Pa kamerë", "Vendose kamerën te televizori",
  "Dil para kamerës", "Të shoh shumë mirë!", "Kamera nuk punon: hiqe dhe lidhe përsëri", "Nuk punon: lidhe përsëri", "Wi-Fi i lidhur", "Lojërat punojnë edhe pa internet", "Zgjidh rrjetin", "Më vonë", "Gati", "Fotot", "Asnjë", "Ende asnjë foto", "Fshije", "Fshiji të gjitha", "Po, fshije", "Po, fshiji të gjitha", "Shtyp OK për të filluar", "ose shtyp OK", "Kamera nuk është gati".
- **The home screen and the boot, made anew (2026-12-25**, user: "i want a main boot and main ui screen of the system ... cards ... unique ... i like the ps5 wii switch menus, just more stylized"; of three finished pictures they sent back the row: **"i want somthing
  like this, but better designed. prod ready with not a single issue"**). **The user's split of the 16 games** (`GameAccess.DefaultTier`, the signed catalog can say otherwise): free, the main ones: Vrapo!, Vishu!, Pikturo!, Iks!, Boks!, Tenis!; **Game Pass**: Dueli!, Volejboll!, Lunapark!; **all others on an
  admin-only shelf** (Zana!, Yjet!, Gara!, Sporte!, Bowling, Superboks!, Shpata!). Replaced: the row of 16 text tiles (git, up to bbcd27f).
  (1) **The row** (`Assets/Shell`: `MainMenu` the flow and what is on the screen, `HomeStage` the worlds and the cards, `HomeGames`): nine cards in a ring stand in the chosen game's own world; the next world opens out of its card. The chosen game's character moves and steps out of its card (a loop of pictures,
  loaded only for the chosen card and its neighbours), the others stand still; Game Pass's cards have purple rims. The name, one pill (OK "Luaj" / "Ngri duart" / where to stand / Game Pass) with **a small white person that moves as the player does** (the mirror here: no skeleton) and after five seconds shows how to begin.
  A step or ← → turns the row, up reaches the gear and the key. Signs are dark or white by the world behind them (`HomeGame.DarkLeft/DarkRight`, `HomeStage.DarkAt`; pack.py's `QUIET` calms Vrapo!'s and Boks!'s corners: keep 4.4 : 1 or better). Camera and Wi-Fi show only when something is wrong.
  (2) **Settings, the code screen, the shelf** (`SettingsCard`, `GamePassPanel`, `ShelfPanel`): white cards over the blurred world. The shelf also has the camera test, Android's settings and the switch "Kyç Game Pass si te familjet" (locks Game Pass's games for the admin too). **Who is admin** (`HomeAdmin`): the editor and every ordinary
  build; `BoxBuild` writes `Resources/Home/build.txt` = "family" in the signed release build, where only a file `admin.on` beside the app's saves opens the shelf.
  (3) **The boot**: Android's `bootanimation.zip` (`tools/branding/make_branding.py`: the coral ball jumps in the dark, at the end it lies still; installing it on a box: `provision.ps1 -BootAnimation`, with the user's yes) -> the app's window shows the same still ball while Unity loads, 4 s and more (`TunduTheme` in the motion plugin's res, drawn by make_branding.py too: never an empty screen) -> `HomeIntro` (4.5 s, once per start, any key skips it): it jumps out at the top,
  comes down again and bounces the letters up, the u catches it and it is its head, the world opens, the logo flies to its corner, the cards come up.
  (4) **Making it**: `art/home/all.sh "world|card|loop [options]" [games]` (Blender, three at a time; `art/home/out`, gitignored) -> `pack.py` (24 s: `Shell/Art/home_*.png`, `Shell/Resources/Home/loop_*.png`, `HomePictures.cs`); a slow loop goes to its end and back (`PINGS` in home.py = `HomeGame.Back`). `tools/home`: `font.py` (Tundu Rounded: Inter with round corners, OFL),
  `names.py`, `hud.py` (the sheet, `HomeSheet.cs`), `shelf.py` (the shelf's pictures out of the tests' screenshots). Sounds `tools/music/home_sfx.py`. The scene and its materials: *MoveIt -> Build Home Scene* (`HomeSceneBuilder`), imports `HomeArtImport`. The logo's figure has smoother arms (`tools/branding/logo.py`; all logo files made again).
  **When a game's look changes, its card, loop and world here have to follow** (Lunapark!'s show the roller coaster; Tenis!'s game itself still has the old chibis).
  **Tests**: PlayMode `HomeScreenTests` (every state; 1920 x 1080 pictures into `unity/captures/home`: look at them after any change), from the command line `unity/captures/home/unity.sh scene|play [filter]|edit|apk` (`queue.sh "play;edit"` waits for another Unity to end), in MuMu `mumu.sh <apk>` (films the boot, walks every screen).
  (2026-12-25: 7 of 7, EditMode with the motion SDK's and Common's 58.) **The APK: `builds/android/Tundu-home-4.apk`** (264 MB, 19:12, the main folder with the new Lunapark! as it was then; the home screen's pictures are ~40 MB of it); in MuMu every screen by the remote, 58-60 fps, no errors.
  **What the boot film in MuMu showed and no still picture did**: Unity lays a view of its own over the app's window while it loads (the ball has to be its static splash too: `BoxBuild.SetStartPicture`), and the logo blinked white as the film handed it over. Film it again after any change to the boot.
  **Not yet**: the TV box (nothing installed or measured: frame rate, heat, how long the engine loads; the boot animation needs its own install), the user's look and a child's, the sounds by ear (only measured), new Albanian for the user's review: "Luaj", "Ngri duart", "Qëndro drejt", "Cilësimet", "Zëri", "I lidhur", "Pa lidhje",
  "Lidhe kamerën në USB", "Lejo kamerën", "Nuk u gjet", "Punon", "i fundit", "Po shkarkohet", "Instalo", "Përditësimi nuk u krye", "Shkruaj kodin nga karta Tundu", "Prova e kamerës", "Kyç Game Pass si te familjet", "Tundu po përditësohet", "Mos e fik kutinë. Rifillon vetë."
- **Iks! (game 16, 2026-12-25**, user: "i want a new game: something like wooshi, to dodge the Xs. add our own twist and adapt for our system", then **"this game should only be 2 player"**: the endless run alone with
  its three lives and its record, built first, is gone; don't bring it back). Wooshi (an iPhone app: you see yourself on the TV, big Xs land on the picture, a photo is taken, whoever touches an X is out) gave the idea only: no name,
  art or text of it. *Iks* is the letter X; the name is a proposal.
  (1) **The game**: a photo booth for two. They see themselves in its mirror, each with their half; **Pikturo!'s living paintbrush** paints wet red Xs over the picture with its hair, three lamps light one after another, flash.
  **Touching an X in the photo leaves a splat on that part of the body, and it stays there** for the match. **Ten photos, the cleaner one wins** (about 75 s); a clean photo is a point; **green Os to touch** (from the 3rd photo) make it a
  golden one: two points and a splat washed off; **red bars** from the 6th (duck under, step beside, jump over; jumps only while the camera sees the ankles). The same after ten: up to three more photos, for the crown on the curtain. The
  photos come out of the slot and hang there, all together at the end. **One alone can't begin** (their side shows both hands up, the other goes on calling somebody); one leaves = it waits. No words but the name.
  (2) **Fair with a slow camera**: the photo is the very camera picture shown at the flash, judged on the poses round *that picture's* capture time (`PoseTrack`): two simulated people before a drawn camera with the box's delays and the pose
  AI by turns: 0.004 torso lengths from the body in the picture (at worst 0.016), so the delay costs nobody anything. A joint the camera isn't sure of touches nothing; somebody not in the photo = taken again.
  (3) **The pages** (`PageMaker`, engine-free, made on a thread of its own): for each player it starts from a way to stand this very body can do (17 ways, mirrored), paints round it, then counts how many of all ways in a row of places still
  work: half at the start, 4 % at the hardest; the first X lands where one stands, the next page asks for another move, nothing where the camera sees nobody (legs behind a table). Too close for the picture: asked back for up to 6 s
  a match (`Page.Cramped`), then one X with a checked way out. **A parent against a child** (`IksRun.Fit`): each half is as hard as its player manages, the harder half is painted later (less time for it), two points or more
  apart only the one behind gets Os, and on every page. **Balance** (40 simulated matches each): good : good 20 : 18 (2 even), child : child 22 : 16 (2 even), good : child 39 : 1 but 12.1 : 10.5 points; standing still never.
  (4) **The look**: the booth is one picture rendered by Cycles (`art/iks`, README there), the paint one texture of shaded strokes and splats (`tools/iks/ink.py`) the game colours, `Tundu/Iks*` shaders, the screen's sheet `tools/iks/hud.py`. Song
  "Fotokabina" (`tools/music/iks_songs.py`), 14 sounds (`iks_sfx.py`).
  **Tests** (2026-12-25): `unity/captures/iks/rules.sh` (19, ~12 s), EditMode, PlayMode `HomeScreenTests`, `IksGameTests` 6 (ports 5046-5048; `unity/captures/iks/unity.sh scene|play [filter]|edit|apk`; pictures `unity/captures/iks/*.png`),
  among them **`RealPeople_InTheBooth`**: a recording of real people (`IKS_CLIP`, `IKS_POSES`; `unity/captures/iks/two_real.py` makes two out of a recording of one; those pictures stay on this computer). PerfLab: `scene=Iks`,
  `autoplay=1`. Without a camera the keys are player 1, player 2 plays by itself. Remake the scene with *MoveIt -> Build Iks Scene*.
  **On the box**: not yet: nothing installed, waits for the user's yes (`builds/android/Tundu-iks-2.apk`, the main folder of 2026-12-25 with every game as it is there; `Tundu-iks-1.apk` still has the solo game). In MuMu it plays whole matches by itself without an error and looks as in the editor (`unity/captures/iks/mumu.sh <apk>`, the webcam stays blocked). To
  measure on the box: two people before the camera (the picture is 1024 x 768 and cleaned every frame, the pose AI on the full model by turns, ~15 poses a second each), the heat; it runs at 30 fps, 0.75 of the screen (`BoxGraphics` "Iks").
  The home screen's 16 tiles are now so narrow that "Superboks!" and "Lunapark!" are cut off.
  **Not yet**: a play test by two real people, best a parent and a child (is the first X understood without words, have two room enough beside each other, is the help for the weaker one felt as unfair), the name, the Albanian of the home tile
  ("Për dy lojtarë: peneli ju mbush me X, shmanguni para se të shkrepë fotoja") and the song's name; saving or showing the photos later (they are gone when the game is left, on purpose: a children's camera).
- **Pikturo!, the living paintbrush and quicker hands (2026-12-24**, user: "see the work done for the dress up game and the dino. i need to fully polish the drawing game ... great hand
  tracking, all features working correctly and better graphics, matching the aesthetics of the 2 games. design a character (or a cute looking brush ...) ... that i can use in marketing"). **Read this
  first; the Pikturo! bullets below are the history up to it** (the gestures, the pages, the shaping of strokes are still as they say).
  (1) **The character: a paintbrush with a face** (blue lacquered handle = its body, a gold ferrule = its headband, cream bristles = its hair, whose tip takes whatever colour one paints with; the name
  "Penelopi" is a proposal, nothing on the screen says it). **`art/paint/pal.blend` is the user's to change by hand** (`art/paint/README.md`; `pal.py` made it once). In the game (`PaintPal`,
  `Tundu/PaintPal`: 11.9 k triangles, bones posed in code, no clips): nobody there = it writes "Pikturo!" on the paper with its hair, then waves, again every 18 s in other colours for a minute and a
  half; somebody comes = it leaps to its corner under the tools and until the first stroke lifts an arm (that is the whole how-to: no text); then it watches the hand; a finished page = it jumps for joy
  beside the picture while the tools make room.
  **Marketing**: `brand/pikturo` (`pikturo-hero.png` and six poses without a background, a poster 1920 x 1080 and a square, each with and without the name, the logo, `tundu-family.png` with Dino and the
  doll); anew: `art/paint/run.sh --pictures --samples 130`, then `tools/paint/poster.py`.
  (2) **The hand**: measured on the user's own arms recorded on the box with **`tools/motion/paint_bench/bench.sh`** (the game's own C#, 13 s). Brush strokes: the brush shown is **80-90 ms** behind the
  hand (120-130 before: no wait of a camera picture, a rope of 3 px instead of 6; the look-ahead of Boks!'s gloves was tried and left out: 10 ms sooner for twice as many sudden steps), and **a stroke is made
  of the camera's own 30 samples a second** (`Hand.Fresh`), no more of the brush shown: rests that weren't any 0.7-3.2 -> 0 a minute (`StrokeRecorder.LongestStep`). Raw samples alone made a circle a curve
  with nine corners, so **`StrokeShaper.Even`** first lays a line through the samples before and after every moment (40 ms each way; the stroke is finished, so it costs no time; the pose model's jumps count
  less or not at all; a hand standing still before or after is one point): with the worst noise lines are found 60 -> 95-100 % of the time, 110 px circles 46 -> 76, triangles 50 -> 86, zigzags 23 -> 70.
  The free way is untouched: the brush the user chose on 2026-10-19. Over a button the pointer eases to its middle (`Hand.Pull`).
  (3) **The look** (Vishu!'s and Vrapo!'s: soft light worked out by Cycles, plain cream strips, one blue, no words but the buttons' names): a painting corner rendered once (`studio.py` ->
  `paint_room.png`, the sheet of paper lies in its light), the tools and pots as rendered things whose paint takes the chosen colour (`things.py`), cursors that are the tool in the hand
  (`PaintGameHud`, one draw), the last two photos hang in the frames on the wall (`Photos/wall`, a photo flies there), one-line notices at the bottom. Gone: the wood and enamel studio of November, the
  how-to card, the skeleton mirror (only here), the photo count. Camera mode's picture is cleaned and exposed for the player's face (`PaintCameraLook`: Vishu!'s `MirrorLook`, then
  `Hidden/Tundu/PaintCamera`), once a camera frame; its framing no longer
  freezes halfway when a hand paints at once, and the strips stay on the screen when somebody stands close.
  **Tests**: quick runner `P=unity/MoveItGames/Assets/Games/Paint; tools/logic-tests/quick/run.sh -- $P/Scripts/{PaintPen,PageRegions,StrokeShaper,StrokeRecorder}.cs
  $P/Tests/Editor/{PaintPenTests,PageRegionsTests,StrokeShaperTests}.cs` (45, seconds), EditMode with the motion SDK's and Common's 114, PlayMode `PaintGameTests` 11 (port 5012: every tool in both ways,
  undo, the pages, camera mode, a photo onto the wall, the title, the remote and the left hand; pictures `unity/captures/paint_*.png`, 1920 x 1080 as the TV) and **`ARealPerson_Draws`**, a recording of a real
  person played into the game (`PAINT_CLIP`, `PAINT_POSES`, `PAINT_FROM`; `paint_real_*.png`; those pictures stay on this computer): look at it after any change to the hand or to camera mode. Unity from the command
  line: `unity/captures/paint-20261224/unity.sh scene|play [filter]|edit|apk` (`queue.sh "play;edit"` waits for another Unity to end). Built in the worktree `D:\Projects\moveit-pikturo` (branch
  `pikturo-polish`, nothing committed), copied back; the box's fixes below are only in the main folder.
  **On the box** (2026-12-24, installed with the user's yes: `builds/android/Tundu-pikturo-3.apk`, with that day's Vishu! and Yjet! in it; the ones before are `Tundu-yjet-1.apk` and `Tundu-vishu-3.apk`; docs/hardware.md "Pikturo! and the new
  Vishu! on the box"): a scripted painter 58.3-60.0 fps of 60, camera mode 58, a frame's start to the screen 34-39 ms, the title 30; five minutes of painting on end 66 -> 71 °C, no errors. **Found there and
  fixed**: the first strokes each loaded a sound and made an undo picture (up to 100 ms; now beforehand: `PaintCanvas.Prepare`, `Sounds`); a brush just put down drew a knot (`Dab`: a round dab); **a circle turning round
  stuttered** (five or six frames of 60-100 ms each time, now one of 50 ms in two and a half minutes: `StrokeShaper.Blend` went along both lines from their start for every point; `frames.sh <seconds>` lists every late frame beside what the game was doing); **the last of
  the hand's way in stayed on the stroke**: when it comes in and stops for a moment before it draws, a line got a hook and shapes were hardly ever found (simulated 0-15 %, now 65-100 % for bigger ones;
  the scripted line 93 -> 98 %: `StrokeShaper.Settle`, `StrokeRecorder.JustArrived`; a first version of that also cut up to 120 px off one stroke in 60, a "C" for a circle: the kinds found looked fine, so **check where
  strokes begin as well**, `PAINT_ENDS=1`). `tools/motion/paint_bench/script_csv.py` plays the scripted painter hundreds of times in seconds. On the box then: none of the last 47 strokes odd.
  Scripts: `unity/captures/pikturo-box-20261224` (`again.sh` tests and build, `install.sh`, `final.sh` two and a half minutes of painting read window by window, `frames.sh`; `look.sh`, `more.sh`, `heat.sh`, `show.sh` = Vishu!'s runway and judges).
  **Not yet**: the look at TV distance, the user's and a child's play test (does the quicker brush feel right, are strokes that end by themselves gone, is a raised arm enough of a
  how-to), the character's name, the Albanian that changed (`PaintStrings`: RaiseBrush "Pikturo me dorën e djathtë" / "... e majtë", WayChanged "Penel me dy duar: njëra vizaton, tjetra rri lart"), more pages.
- **Pikturo! (4th game, 2026-10-08, user's request): paint on the TV with the hands.** Both hands are brushes; the
  pen rule (`PaintPen`): raise a hand and hold it still (cursor inside a 55 px circle for 0.35 s; a ring closes) =
  brush down, drop the arm (straight down, full length in the picture, not reaching forward) or leave the picture =
  brush up. (The first rule, "slower than 0.5 screens/s", painted while a slow hand was still arriving: the user saw
  "drawing starts immediately"; fixed 2026-10-08 with evidence from `tools/motion/cursor_sim.py`.) Paint stays "wet" 0.5 s
  and the fast arm-drop at the end of a stroke is wiped, so strokes get no tail. Toolbars pressed by holding a hand
  on a button (0.6 s; clear/camera/photo 1 s): 8 tools left (marker, rainbow, spray, neon, glitter, stamps
  star/heart/flower/dino-footprint/bubble, eraser, bucket), 11 colours right, top: undo (8 steps), size S/M/L,
  symmetry, colouring pages (6, `tools/paint/pages.py`), clear, camera mode, photo (PNG in persistentDataPath/Photos,
  newest 60 kept, box only). **Camera mode** (the user's "transparent canvas"): the camera picture behind the
  painting, framed on the player from the knees to above the head so the hands line up with their image and the
  toolbars are within reach; the framing follows the player while nobody paints (the painting moves with it).
  Inspirations: Kinect Sparkler (light painting in the air; reviewers missed colours and undo), Mario Paint / Kid Pix
  (stamps, fun tools), colouring books (bucket + line art). Remote: ← → colour, ↑ ↓ tool, OK photo. Music `paint.ogg`
  ("Paint Box") + 8 `paint_*` sounds. Not yet: APK build and a look on MuMu/the box, a photo gallery screen, a
  parent setting for photos, higher-resolution camera picture on the box (640×480 is upscaled).
- **2026-10-09: Pikturo is one-handed + switch** (user's idea): the right hand paints (button "Dora" / key H swaps,
  remembered), raising the other hand to the chest (wrist > 0.6 torso above the hips, off below 0.35) = brush down.
  Brush cursor = `HandInterpolator` (~1 frame behind, switch state carried per sample): overshoot at stops 8 px
  instead of 55–68 (see "Hand cursors" and "Hand tracking round 3" below for the later fixes). `IdleFidgeting_TriggersNothing` fails
  intermittently (one false bowling throw, 3 of the last 5 full runs; fake_sender's noise is unseeded): investigate.
- **Hand cursors (2026-10-08 "stuttery and janky", 2026-10-09 still "jarring, skips from point to point" in Fruta
  and Pikturo, while the skeleton mirror looks smooth; the user compares with Nex Playground's fruit game).** The
  mirror draws the heavily smoothed track, small; the cursors use low-lag data magnified ~10× by the hand zone.
  Fixed on 2026-10-09, numbers from `tools/motion/cursor_sim.py` (`report_2026_10_09`):
  (1) `HandPresence`: a wrist sample with visibility < 0.5 used to drop the hand (Fruta's blade vanished and snapped
  back ~220–270 px; Pikturo's stroke ended and restarted: new undo step, gap, and a dip of the free hand could leave
  the switch off). Now found at 0.5, kept down to 0.3 (like the mirror), unsure samples skipped, lost after 0.3 s.
  (2) `HandInterpolator` is the one cursor engine (`HandSmoother` deleted): samples on the camera clock (timing them
  by the receiving game frame made a steady hand's per-frame steps range 0.2–1.7× instead of 0.93–1.08×),
  interpolated `Margin` camera frames behind, gliding on past the newest sample up to `MaxExtrapolation`.
  (3) `BodyHands` feeds it **raw** samples (`Body.Raw`) with one filter (margin 0.5, glide 80 ms, One Euro 1 / 4 / 2):
  smoothing twice (low-lag track + cursor filter) made fast moves uneven. Fruta slashing: stutter 25 → 15 px/frame,
  worst step 103 → 42 px, same lag (~75 ms from capture); rest jitter 2 → 4 px/frame. `Hand.Velocity` and
  `SamplePosition` stay on the low-lag track (slash speed, Pikturo's brush). Pikturo's brush (margin 1, no glide,
  4 / 1 / 1) only gained (1). (4) `Body.HandTip`: the fingertip extension fades in with elbow visibility (it switched
  at 0.3 and moved the cursor ~100 px). (5) Fruta's blade width/brightness eased (switched at the slash speed 30×/s).
  The dip rate is a guess: **the user should record a session** (`main.py --record`, swipes + painting + rest) to
  replay through the sim; then judge on the real camera. Latency (Nex feels fast) is mostly camera fps and inference,
  not filters: 60 fps cameras and the box's GPU/NPU are the levers.
- **Hand tracking round 3 (2026-10-19, user: "much better in the dress up game than the drawing game; resolution and
  skeleton look better in main.py --preview than in game; reduce the stutter, search how production does it").**
  Findings (`cursor_sim.py report_2026_10_19`, which now draws each cursor where its game draws it, models the
  laptop's real timing from `sessions/punches.jsonl` and MediaPipe's own filter): (a) Pikturo's paper mode maps the
  hand zone to the whole screen, 600 x 415 px per torso vs Vishu!'s mirror 327: the same camera noise is 1.8x / 1.3x
  bigger, so the same cursor filter jitters 2x (2.2 vs 1.2 px/frame at rest); (b) Pikturo's brush smoothed the
  low-lag track again, ~130 ms lag vs Vishu!'s ~90; (c) `main.py --preview` processed only every 2nd frame of the
  laptop's 60 fps camera: `cv2.imshow` + `waitKey(1)` take ~10 ms on Windows (median 11.5 ms measured), the loop
  ~33 ms (recorded gaps 32 / 48 ms); (d) MediaPipe Tasks smooths landmarks itself in VIDEO mode with one pose (One
  Euro, min cutoff 0.05, beta 80, pose_landmarks_detector_graph.cc), with its dt from the timestamps we pass: those
  were the inference start times; (e) the in-game picture is a 640 px JPEG (`CameraFeed.RequestWidth`, one UDP
  datagram, quality stepped down to fit), then cropped to the player (~a third of the picture height for Vishu!) and
  upscaled ~5x; the preview window shows 1280x720 with the skeleton drawn on the very frame it came from (no
  filter, no lag). Changes: the preview draws on its own thread (`PreviewWindow`; the loop can now follow a 60 fps
  camera: sim lag -16..-27 ms for every cursor), MediaPipe gets the capture time on a monotonic clock (PC
  `FrameGrabber`, Android the sensor timestamp; no measurable effect in the sim, but correct), the stats line and
  preview show poses/s next to camera fps. Pikturo's brush: raw samples, `HandInterpolator.FitWindow` 0.25 s (a
  least-squares parabola through the last quarter second, drawn 1 camera frame back, never extrapolated), One Euro
  2 / 4 / 2, then `CursorRope` 6 px (a drawing programs' string stabilizer) on the brush and on the free hand's
  cursor: sim lag 130 -> 110 ms at 30 poses/s. **The user prefers this one** (see round 4).
  `BodyHands.Hand.SamplePosition` is now the raw sample (velocity stays on the low-lag track). The PC service also
  sends the pose model's hand points (`hk`, protocol v1.1, games ignore them). **Not yet**: the APK on MuMu (the Java
  compiles), the in-game picture's resolution (proposed: stream the crop the game shows at the camera's own
  resolution; on the box the camera runs at 640x480).
- **Hand tracking round 4 (2026-10-20): the user's painting recording** (`motion-service-py/sessions/paint.jsonl`,
  gitignored like all recordings: 2.7 min sitting at the laptop, hips out of the picture, evening). Replayed with
  `cursor_sim.py --recording <file>`, which now scores each cursor against the path the samples make when smoothed
  both ways in time (`reference_path`, `score_on_recording`: stutter = excess acceleration px/frame^2, jolts,
  wobble = distance px, lag). Findings: (a) **the webcam ran at 20 fps the whole session** (60 in daylight on
  10-15): its auto exposure lengthens the frames in a dim room; fixed exposures (OpenCV DirectShow 0.25 + -4..-7)
  gave a black picture at the same 20 fps; more light is the fix on the laptop (the box's CameraX code forces >= 30).
  The poses kept up with every frame (the preview thread works). (b) The hand point's noise is 0.5-0.9 % of a torso
  length still, 2.4-3 % moving slowly, 8-15 % fast, and 3-5x more in frames with wrist visibility < 0.9 (the sim
  now models both: `SPEED_NOISE = DIM_ROOM`, `VIS_MODEL`); the old constant noise hid the brush's real problem.
  (c) On the recording the 2026-10-19 brush was quicker but jerkier than the one before (stutter 3.45 vs 2.51, jolts
  52 vs 28): a curve refitted at every sample moves the drawn point whenever a sample arrives. Visibility weights
  and cross-fading the fits didn't help; the rope only added lag and wobble. (d) The palm point (wrist + index +
  pinky, `--palm`) is no steadier than the wrist pushed along the forearm: kept the wrist. (e) A search on the
  recording (`--tune`, `report_2026_10_20`) found per-sample smoothing (`SampleFiltered` in the sim: each raw sample
  One-Euro-smoothed 1.5 / 30 as it arrives, straight lines between, per-frame 4 / 0.5 / 1) best by the score: stutter
  2.44 vs 2.51 (the brush before 10-19), 23 % closer to the path, lag 115 vs 125 ms. It went into both Pikturo hands,
  **the user tried it and said "it felt better before"**, so it was **reverted the same day** to the 10-19 version
  (fit + rope, ~103 ms lag on the recording). Lesson: the score under-weighs lag; for this user responsiveness
  matters more than a little extra smoothness; the user's feel decides. Then researched how people handle MediaPipe
  jitter (options listed to the user, nothing chosen yet). **Not yet**: a recording at TV distance in good light (60
  fps). `main.py --record <path>` is relative to the current folder (the first try landed in
  `motion-service-py/motion-service-py/sessions`).
- **Pikturo! reworked for children (2026-11-10/11, user: "do a rework of Pikturo, to make it as easy as possible to
  draw, with the current mechanics; search if there are similar games on consoles with similar hand tracking; it is
  difficult to draw for a child how it is set up currently even though there are many options; more fun and easy").**
  Researched first: **nobody found a natural pen-down for a body camera.** Nex Playground has no drawing game at all
  (its creative titles: Mirrorama, AR filters you move in; Doodle Heads, a shooter with the child's photo as the hero);
  Kinect Sparkler lit its sparks by an open hand against a fist from the depth camera (they flickered; no colours, erase
  = everything; "fizzles out"); Kinect Paint toggled with a push toward the sensor (depth again); Beat Sketcher (PS
  Move) was precise because of a tracked wand with a button, and painted over the camera picture; a Kinect art program
  for children in rehab (KVAP) was enjoyed but "unintuitive and slow"; air-writing research: explicit start/stop
  gestures break the flow, and guessing "does the user want to draw" only worked after the fact. What children loved
  needed no precision and no instructions: EyeToy's Wishi Washi (wipe the screen with your arms), Double Fine's Happy
  Action Theater (no menus, no rules, made for a two-year-old). **Measured on real arms first**
  (`tools/motion/paint_sim.py`: a recording replayed through a mirror of the brush pipeline and drawn as a picture):
  the brush itself draws recognisable loops from the user's hand circles on the box (the wrist-over-chest glitch is a
  dent of 50-80 px; a jump gate before the brush changed nothing, as with every gate before); what was wrong was
  around it: a hand alone painted nothing (the other had to be raised), the hands' zone was stretched 1.44x wider than
  tall over the whole screen (a circle in the air = an ellipse), the toolbars were a full stretch away. **Now**:
  (1) **Two ways to paint** (`PaintWay`, `PaintPen`). **Easy**, the default: *raise a hand and it paints, lower it and
  it stops*, either hand, both at once if you like. The brush goes down once the hand has **arrived** on the paper (it
  stayed within 0.075 torso lengths for 0.14 s, or heads 65 degrees away from the way it came in, or 0.8 s passed), so
  the way up from the hip, and the way over to the colours, draw nothing; when the hand leaves, the still-wet paint of
  that last movement is wiped (fast, or moving down before the arm came to rest: `PaintPen.LeavingSince`; a line drawn
  downward survives if the hand stops at its end); off the paper's edge and back within 0.6 s the same stroke goes on.
  On the box's recordings of 2026-11-01: raises and drops leave no lines, the hand circles come out whole. **Two
  hands** (the mechanic until now, kept as it was): one hand paints while the other is raised to the chest (off below
  0.2 of the way from hips to shoulders now: 0.35 was the elbow's height, where the camera pulls a wrist held in front
  of the chest). **OK held for a second on the remote changes the way** (a chip bottom left shows it; a grown-up's
  choice: no hand button, no short press a child makes by accident), T on the keyboard; remembered (`paint.way`).
  (2) **The paper is within reach** (`PaintGame.Layout`, everything in torso lengths from the shoulders): a hand's
  place on the paper is its place around the body, **480 HUD px per torso length both ways** (`paperScale`; the old
  zone was 600 x 415), the shoulders at HUD y 578 (`paperShoulderY`): a 1056 x 792 sheet (4:3) from 0.87 above the
  shoulders to 0.78 below (hands resting at the belly or on the hips are under it and don't paint) and 1.1 to each
  side; the brushes in a 2 x 4 grid left of it, twelve colour pots 2 x 6 right of it, seven buttons above (undo, clear,
  pages, size, symmetry, camera, photo; two hands adds "Dora"). Everything within ~1.2 torso lengths of the nearer
  shoulder (an arm reaches 1.37), the targets ~1.5x bigger on the body than before (pots 0.19, brushes 0.225), held
  0.4 s for colours and brushes (0.6-1 s for the buttons), the time running only while the hand is nearly still, a
  wider exit than entry (Vishu!'s rules). Camera mode hangs the same layout on the player's picture (framed 0.75 below
  the hips to 1.15 above the shoulders; the framing stays when the player steps out). The skeleton mirror shows small
  in the corner (a child sees that the TV sees them). (3) **Colouring pages colour themselves in** (`PageRegions`,
  `RegionLock`, Tundu/Brush's area clip and "behind" pass): a page's areas are found from its lines (worker threads at
  the start: 11-46 a page, of which 9-30 count); the marker and the rainbow **stay inside the area** the brush is in
  (the lock sticks: a scribble may run 0.12 torso lengths past a line, or turn around out there for 0.6 s, and paints
  nothing beyond it; going on into the next area colours that one, from where it crossed the line); an area that is
  70 % coloured **fills its gaps** behind the paint (a pop of stars, a count under the sheet); the bucket fills the
  area a hand rests on for 0.35 s (exact and at once: no read-back from the GPU); every area that counts done (not the
  sky: over 30 % of the page; not specks) = "Bravo!", confetti, the win jingle. Every sheet keeps its painting while the
  others are shown (blank, the six pages, a dark sheet where neon, glitter and white glow). The pages are redrawn 4:3
  with closed areas, a figure hiding the lines behind it (`tools/paint/pages.py --preview` shows the areas the game will
  find). (4) **A how-to card with a little figure doing it** (its arm goes up, paint comes out of the hand; two hands:
  the other hand goes to the chest first) instead of three lines of text; it leaves at the first stroke. Glow brushes,
  stamps, eraser, undo (8 steps, the page's coloured areas with it), symmetry (a dotted line down the sheet), sizes
  S / M / L (18 / 36 / 64 px), photo (the sheet at 1408 x 1056) as before. **Tests**: EditMode 34 (`PaintPenTests` 13
  on simulated hands: a raise paints only once arrived, a slow raise too, a hand that never stops paints from its
  first turn, off the edge and back, a resting arm, the way out; `PageRegionsTests` 9; `PaintCanvasTests` 12 incl. a
  clipped stamp, a fill over and behind, a scribble that stays inside and fills its area up); quick runner:
  `P=unity/MoveItGames/Assets/Games/Paint; tools/logic-tests/quick/run.sh -- $P/Scripts/PaintPen.cs
  $P/Scripts/PageRegions.cs $P/Tests/Editor/PaintPenTests.cs $P/Tests/Editor/PageRegionsTests.cs` (22 tests, seconds).
  PlayMode `PaintGameTests` 5 (port 5012, video 5016/5017): the easy way with `fake_sender --script paint` (the blue
  pot picked, a circle and a line, two strokes, nothing painted on the ways up, across and down; `paint_howto_easy.png`,
  `paint_easy.png`), two hands with `--script paint2` (`paint_howto_two.png`, `paint_two_hands.png`), camera mode
  (`paint_camera.png`), the dino page with `--script paint_page` (rubbing to and fro across the volcano, 24 px over its
  edges: no paint in the sky, the volcano done; `paint_page.png`), and every tool, a photo, the picture finished with
  the bucket, undo, the dark sheet, every sheet keeping its painting (`paint_tools.png`, `paint_photo.png`,
  `paint_bravo.png`, `paint_dark.png`). With the box's glitches at a hundred times their rate (`paint_sim.py --script
  paint --glitches 2`) the easy way still makes exactly its two strokes (the lines get dents). **Not yet**: the user's
  and a child's play test on the box (above all: is "raise a hand and it paints" right, do the stop and turn rules feel
  immediate, does a slow arm's way down leave a tail; the reach of the pots and the top row for a small child; the
  0.6 s lock on pages), the Albanian (`PaintStrings`: EasyHowTo "Ngri dorën dhe pikturo!", EasyStop "Ule dorën: peneli
  ndalon", RaiseAHand, WayName "Lehtë" / "Me dy duar", WayChanged, WayHint "Mbaj OK: ndrysho", PageHowTo "Ngjyros
  brenda vijave: boja nuk del jashtë!", CameraHowTo, Bravo, PictureDone "E ngjyrose të gjithën!"), more pages (any 4:3
  PNG with closed outlines works), magic colours (each area in its own colour by itself, for the youngest), a picture
  that comes alive when finished, a gallery of the saved photos.
- **Pikturo!'s brush strokes and studio (2026-11-20, user: "rework the drawing game. i dont want that exact hand
  precision, but rather on movement of right hand to draw something (search for similar drawing games). because the hand
  traction is not the best, my issue is the drawings are all wobbly. i dont want to remove the option of precise hand
  tracking to draw, but i want the main to be the simplified drawing (think for example when drawing strokes on a convas).
  complete polish, ready to be a production game, and not a game made by an AI").** Researched first: pointer drawing was
  the weak point of Drawn to Life and Okami on the Wii ("floaty", "shaky"; bold fast strokes worked better than careful
  ones); Procreate cleans a shaky stylus with StreamLine/Stabilization and QuickShape (a stroke held at its end becomes a
  perfect line, arc, ellipse, polyline, triangle or quad); Arvo and Novins' Fluid Sketches (UIST 2000) morph strokes into
  ideal shapes; vector "art brushes" (Hsu and Lee's skeletal strokes) give a stroke a painted head, body and tail; kids'
  doodle apps win with glow, rainbow and stamp brushes; Kinect Sparkler "fizzled"; Nex Playground still has no drawing
  game. **Measured first** with `tools/motion/stroke_shaper.py` (the Python reference: a recording or a fake_sender script
  through paint_sim's pipeline, cut into strokes, shaped, drawn beside the raw paint): the box's hand circles, the user's
  laptop painting (its house outline and window came out with straight sides and corners) and Zana!'s spell clip
  (spirals smooth, not snapped). **The way** (`PaintWay.Strokes`, the new default, remembered under `paint.way2`): the
  brush goes down and lifts as the easy way's does (raise a hand: it arrives; lower it: it lifts; the arm's leaving taken
  back), but each movement is a stroke: a rest (0.3 s within 0.05 torso lengths: `StrokeRecorder`) ends it and it
  settles, moving on starts the next from the rest (joined); raised, held still and lowered without drawing = a dab
  (eyes, buttons); a stroke from a rest that ends by the brush lifting, under 0.22 torso lengths, is the arm dropping
  (nothing; on the box the scripted arm's slow start of the drop was 73 px). While drawn, the line's tip is at the hand
  and it heals behind it (each point blends to the smoothed path over 0.3 s). When it settles (`StrokeShaper`): the pose
  model's jumps taken out in time (a point > 0.07 torso lengths from the robust smooth path of the frames round it),
  resampled every 4 px, smoothed (a Gaussian of 0.045 torso lengths along it, robust: Tukey's weights), corners found by
  turning (lines fitted over 0.07 torso lengths each side: > 55 degrees, and still > 70 measured twice as far: wobble and
  jumps come back), each piece between corners smoothed alone, straight pieces straight, and snapped: a circle (radius RMS
  < 11 %), an ellipse (longer than 1.3:1, fit < 14 %), an arc (60-300 degrees, < 7 %), a line (no point > 7 % of the
  chord off it), a polygon (3-6 corners found round the closed loop, sides bowing < 11 %, sides turning < 30 degrees
  merged, its corners where the fitted sides meet), a polyline; it turns from the line drawn into the settled one in 0.2 s
  (0.32 for a shape) with gold sparkles and a chime (`paint_settle`, `paint_snap`), then is painted in (one undo step).
  **Painted like a brush** (`PaintRibbon`, `Tundu/PaintStroke`): a ribbon along the path textured as a vector art brush
  from `paint_strokes.png` (tools/paint/art.py: gouache with bristle streaks, a rounded landing and a dry-brush tail; a
  soft band; felt; crayon): the brush and the rainbow in gouache (the rainbow's hue along its length), the neon a soft
  glow and a felt core, the eraser a felt tip that erases; spray, glitter and stamps show a thin guide while drawn and put
  their stamps along the settled path; closed shapes go on 2.2 widths over their start (no seam); on colouring pages each
  point carries its area (the brush's `RegionLock` walked along the path), the shader clips each piece to it, coverage
  counts when it is painted in. The free way (precise, the easy way of before) and two hands are as they were (OK held
  cycles brush strokes, free, two hands). **The look** (`PaintGameHud`, art from tools/paint/art.py + hud_art.py in the
  house style): a children's art studio: a sky-blue wall in the morning sun with paint splats, the children's paintings
  on strings in the top corners, a table with crayons and a jar of brushes (`studio.png`, a world quad), a wooden drawing
  board (`board.png`, nine pieces, a world mesh) holding textured paper (`paper.png`) with two clips; the tools in a
  wooden caddy (a brush whose bristles carry the colour, a rainbow brush, a spray can, a neon marker, a glitter jar, a
  stamp beside its print, an eraser, a paint bucket; the chosen one lifted and glowing), the colours as glossy dollops on
  an artist's palette (its thumb hole above them), the buttons as enamel badges on a wooden shelf (the size badge shows
  the brush's dot), each hand a little paintbrush with the colour on its tip, beads round a button filling while a hand
  rests on it, the how-to card taped on with a little painter whose wobbly loop settles round, a "Bravo!" ribbon with
  confetti, notes on paper slips, the way on a wooden tag, the skeleton mirror framed like a mirror on the wall. One
  `HudBatch` draw (the old screen was ~150 IMGUI draws); camera mode keeps the furniture over the picture. **Tests**:
  EditMode 48 (`StrokeShaperTests` 14 new, simulated hands with a 12 px slow drift, jitter and the pose model's jumps:
  lines straight, circles round, ovals ellipses, triangles and about half the squares polygons (the other half a curve
  with one corner rounded), zigzags polylines, smiles arcs, spirals, waves and hearts kept but smoother, a still hand a
  dab, jumps don't bend a line; the recorder: rests, a slow corner is no rest, the live line's tip and healing, the drop
  taken back); quick runner `P=unity/MoveItGames/Assets/Games/Paint; tools/logic-tests/quick/run.sh --
  $P/Scripts/StrokeShaper.cs $P/Scripts/StrokeRecorder.cs $P/Tests/Editor/StrokeShaperTests.cs` (seconds). PlayMode
  `PaintGameTests` 6 (new `BrushStrokes_TheDefault_TheCircleSettlesRound_TheLineStraight`: fake_sender's wobbly circle
  settles as a circle whose paint is 0.3-0.5 px RMS off a perfect one, its line 0.5-0.6 px off straight, no dabs from its
  stops; the easy way's test sets the free way; screenshots `paint_howto_strokes.png`, `paint_strokes.png`, and the
  others in the studio). **On the box** (2026-11-20): with the scripted painter drawing over Wi-Fi 57.4-59.7 fps of 60
  (1-3 % of frames late, main 9 ms, render 6 ms, 63-69 °C), idle 30; the strokes settled as on the PC; the HUD's tints came out pale there (fixed for every batched HUD in `HudBatch` on 2026-11-21). The box runs this
  build (the one before: `builds/android/Tundu-2026-11-20-before-paint-strokes.apk`). **Not yet**: the user's and a
  child's play test (above all: is a 0.3 s rest a natural end of a stroke, do children's shapes snap when meant and only
  then, the dab rule, the studio on the TV), a recording of a child drawing to tune the shaper on, the Albanian
  (`PaintStrings`: StrokesHowTo "Ngri dorën dhe vizato!", StrokesRest "Ndalo një çast: vija del e pastër", StrokesLift
  "Ule dorën: peneli ngrihet", WayName "Penel" / "E lirë" / "Me dy duar", WayChanged), the photo gallery.
- **Pikturo!'s hands over the body, brush strokes with two hands (2026-11-21, user: "add an option to draw only with
  the right hand: the left hand up lets it draw, below a point on the torso it doesn't; most important: painting works
  great standing on the left and drawing on the right, not where the hand is on top of my body: fix the model; see if we
  can have another mode with more precise hand tracking").** Details in docs/hardware.md "Pikturo!'s hands over the
  body". **Found**: the box's log of the user's session shows Pikturo! on the **lite** model all along: "auto" never went
  back to full once it had fallen back to lite in any scene (`PoseEngine.setModel` returned early); **fixed** (every scene
  load that asks for "auto" re-opens full). On the recordings (`tools/motion/paint_body.py`, spells and routine clips
  against the heavy teacher, frames classed by the hand in front of the body or beside) the wrist in front of the body is
  no worse than beside it there, and full halves the brush's jumps over the body (routine: 75 -> 35 a minute > 40 px);
  what else differs in the user's real session needs a recording of it. **The game** no longer lets a doubtful moment
  break a stroke: a painting hand is kept 0.6 s without a usable sample (`paintingGrace`; else 0.3), only samples the
  camera AI is sure of (wrist visibility >= 0.6, `sureVisibility`: the engine caps it by its trust) count toward a rest
  (`StrokeRecorder.Add(..., sure)`: the rest's clock stands still, the line goes on from where the hand shows up) or a
  stop, and the brush goes down only while the hand is sure (`PaintPen.UpdateEasy(..., sure)`: the log showed a hand at
  the body's side putting it down and up a dozen times in 15 s). **The new way** `PaintWay.StrokesTwoHands` ("Penel me
  dy duar"): only the brush hand draws, the brush is down while the other hand is raised to the chest (0.6 of the way
  from hips to shoulders, off below 0.2: the two hands' switch), each stroke settles clean like brush strokes (rests still
  split it); `Shaped` / `Switched` say which half of a way applies; OK held (or T) cycles brush strokes -> brush strokes
  with two hands -> free -> free with two hands; the "Dora" button swaps hands for left-handers; the how-to card says
  which hand paints and which is the switch. Also: the paper's clips drawn under the button shelf (their wire covered
  the "Fshi" and "Kamera" labels), the way tag's hint in cream (unreadable on the wood). **A precise way**: the pose
  model on a zoomed crop of the upper body places hands worse (`tools/npu/zoomlab.py`: wrists > a quarter torso off 0.1 ->
  2.6 % at 3.4 torso lengths, 16 % at 2.6: it needs the whole body), and MediaPipe's hand model can't read a hand at 3-4
  m (2026-11-17); a real precise way means sitting ~1.2 m from the camera with the hand model on the NPU (converted:
  `D:/rknn/work/hand/rknn`; `pose_npu_test --bench <model.rknn>...` times any model on the box): not built. **The user's
  own drawing, recorded the same evening** (`sessions/clips/paint-front-20261121`: ~4 m then ~2 m, a jacket;
  `paint-close-20261121`: ~2.5 m, a black T-shirt, forearms crossing it; docs/hardware.md "Pikturo!'s hands over the
  body"): here the hand over the body does jump more (full's brush 36 / 59 jumps > 40 px a minute over the body against
  24 / 43 beside), and **lite, what the play test ran, about doubles it** (55 / 113); full's big misses are rare (0.2-1.4 %
  of frames), nothing lost while drawing, its settled strokes look like the teacher's, lite's have stray streaks over the
  chest. MediaPipe's hand model (`tools/npu/handlab.py`) finds a still hand at ~2-2.5 m (80-90 % under 0.7 torso
  lengths/s) but a drawing hand only 24-54 % of the time (a blur), and is no steadier than full's wrist where found: **no
  precise way at play distance** (only sitting ~1 m from the camera could change that: not recorded). Tests: EditMode +3 (`UnsureMoments_AreNoRest_...`, `Easy_AHandTheCameraIsUnsureOf_...`,
  `Easy_UnsureMoments_DontCountAsAStop`; quick runner 39 with PaintPen, PageRegions, StrokeShaper, StrokeRecorder),
  PlayMode `PaintGameTests` 7 (new `BrushStrokesTwoHands_TheRightHandDraws_TheLeftIsTheSwitch_TheStrokesSettleClean`
  with `--script paint2`: Circle, Line; `paint_howto_strokes_two.png`, `paint_strokes_two_hands.png`). **Not yet**: the
  user's play test of all of it with full (do strokes over the body now feel right), the
  Albanian (WayName "Penel me dy duar", its WayChanged). **The model on the box**: the Unity side skipped a request equal
  to the last one (`AndroidMotionService.SetModel`), so the home screen's "auto" and Pikturo!'s "auto" never re-asked:
  "auto" is now sent on every scene load, and **Pikturo! asks for "full"** (`BoxGraphics` "Paint"): on a hot box (81 °C)
  at its 60 fps full's NPU part is 25-31 ms, right at auto's fallback line (31 ms), and auto fell back to lite now and
  then, while full kept 30 poses a second with no camera frame skipped (`box-cpu-ab.sh -g 0`, the NPU loaded like one
  followed person: full 57.6-58.2 fps, 3-4 % late, main 9.5 ms; lite 58.9-59.1, 1.5-1.9 %). The hand landmark models on the
  NPU (`pose_npu_test --bench`, the app paused): hand lite 10.0 ms, hand full 16.1 ms, against the pose model's lite 11.9
  and full 18.6 (the run alone): a close-up way with pose lite and hand full would fit at 30 fps. The box runs this build
  (2026-11-21 ~13:33; the one before: `builds/android/Tundu-2026-11-21-before-paint-hands.apk`).
- **Shpata! (game 5; overhauled 2026-11-24/25, the user: "do a complete polish of the sword game. graphics animation music
  effects models. i want it to be a game ready for production for a console. keep in mind the performance of the box. see
  other games critically acclaimed and match so that it doesnt look like an AI game. there is 1 more thing though, i dont
  like the current gameplay, and i want it to be more like the box game. also needs mulitplayer").** The duel of
  2026-10-09/10 (a see-through `GhostAvatar` against toy knights of primitives, hearts; in git history up to 5bc17ca) is
  gone. Researched first: Wii Sports Resort's Swordplay (Duel: push the other off a platform over the water, rounds, a
  see-through Mii from behind), Switch Sports' Chambara (a guard stops only the swings that cross it, sudden death on a
  crumbling platform), Zelda: Skyward Sword (enemies guard a direction: cut where they aren't), Punch-Out!! (an opponent
  a lesson), Kinect Star Wars (laggy and tiring: what not to do), Nex Playground's Sword Slash Adventure. Superboks!'s
  pattern throughout. **The duel** (`Duel`, `Duel.Brain.cs`, engine-free; `SwordLevel` has every number): a 6 m
  platform over the water, the two 1.8 m apart; a cut that lands pushes its target back along it (a tug-of-war,
  `Duel.Line`), past its edge it falls in and the round is the other's; first to 2 rounds (50 s on Easy, else 45; the clock
  out = sudden death: the platform's ends crumble, `Tundu/Place` `_PLANKS`, until someone falls). The hero's cuts: a
  **slash** across, a **chop** down, a **two-handed chop** (knocks any guard aside, breaks a cover). The opponents' (each
  shown in a wind-up, the tell; aimed at the head through part of it, then committed): a slash (the shield upright in front
  stops it, a duck escapes), a chop (the shield flat over the head, or a step aside), a thrust (the shield in front, a lean
  or a duck), a sweep at the legs (jump), and each champion's power attack through any shield (Smash and Lunge: step aside;
  Spin and the dragon's Fire: duck; the wizard's magic ball: swing at it to send it back, or step aside). What the camera
  saw just before the blade arrives decides (`DefenceWindow` 0.3 / 0.2 / 0.12 s; the impact waits up to 0.25 s for the
  camera's news): the right shield = blocked (pushed back a little; three blocks in a row knock it aside), out of the way
  = dodged (it staggers: a counter pushes 1.6x), two blades arriving together clash. Its shield stops what crosses it: cut
  where it isn't; cuts in a row make it hide behind it, a flurry makes it dizzy. Landed cuts, dodges, blocks and clashes
  fill the power; full, both arms up = the super. On Easy any raised shield stops an ordinary cut (`ShieldExact`).
  **The moves** (`DuelMoves`, raw samples, Tenis!'s glitch-proof `SwingDetector` for the cuts, in torso lengths): the
  sword hand's quick moves (at least 2.6 torso lengths a second): across = a slash (its side from the way it went), down =
  a chop, down with the other hand beside it = two-handed; quick up = the sword raised (no cut), the way back after a cut
  (the other way, slower) and both arms lowered apart are no cuts; the shield hand never cuts; the shield: its wrist over
  the head (0.42 above the shoulders) = flat, in front of the chest = upright; a lean (the shoulders over the hips, or a
  step), a duck, a jump (shoulders and hips up), both arms up. Keys: J / L slash, K chop, I two-handed, ↑ ↓ the shields, ← →
  lean, space jump, D duck, S super; the remote: OK slashes, ↑ ↓ shields, ← → lean. **The climb** (`SwordCampaign`): four
  places, three opponents each, the third its champion, each teaching one thing: **Liqeni** (a lake on a summer morning):
  Bardhi (chop: the shield over the head), Dea (her flat shield: cut across), Gjergji (the Smash); **Gjiri** (a pirate bay
  at sunset): Tamburi (a drummer's fixed beat with sweeps: jump), Sirena (hides behind her shield: two hands), Mjekërkuqi
  (the Spin: duck); **Kalaja** (the castle bridge at night): Hekurani (heavy, his shield goes where he was hit: mix the
  cuts), Ylli (the fencer: dodge his cut, then hit), Mbretëresha (the Lunge); **Retë** (the clouds, the dragon's peak): the
  wizard (magic balls, an odd rhythm), Hija (the hero's shadow: guards against its favourite cut), Kalorësi i Dragoit (the
  Fire and the Smash). Strength Easy 0-0.45, Medium 0.2-0.75, Hard 0.45-1 over the 12 duels (`SwordLevel.StrengthOf`).
  Stars: the win, never in the water, a round untouched; champions give a pennant and a sword (5 swords), stars open the
  outfits (8). Saved as `sword.progress`. **Two players** (the remote chooses: 1 LOJTAR / KUNDËR / BASHKË): against each
  other (a knight each, the screen split, each half over its own knight's shoulder, `SwordLevel.ForVersus`) or together
  (one knight: either's shield guards it, either's cuts count, each pushing 0.7 as far; the opponent attacks a little more
  often); the box's NPU shares its runs (~15 poses a second each). **The look**, all as code: the places
  (`art/sword/places.py` -> `Places.fbx`, Superboks!'s vertex-coloured kit: no textures, the AO in alpha, lit at the
  vertices by `Tundu/Place` and its `_LITE`, `_SKY`, `_WATER` (waves, glints, foam, a splash's rings) and `_PLANKS`): the
  lake (the jetty, the villagers' stand under a striped canopy, the castle on its hill, a white village, swans, rowboats),
  the bay (a floating pier on barrels, the pirate ship and its crew, an island), the castle (a stone bridge, torches, the
  gate, banners, people on the walls, the moon), the clouds (a bridge to the dragon's arch among floating rocks and
  crystals); lamps glow as soft balls (`Tundu/ArenaGlow`: flat discs read as hard octagons face on and streaks side on,
  2026-11-25). The knights are the chibis with new pieces (`KnightHelm`, `PirateHat`, `Bandana`, `WizardHat`, `Armor`,
  `Robe`, `EyePatch`, `Beard`); swords, the wizard's staff and shields in `art/sword/swords.py` -> `SwordKit.fbx` (coloured
  by region with Tundu/Athlete). The hero see-through from behind (Superboks!'s `Tundu/AthleteGhost`), with a cape. **The
  view**: `SwordGame.DuelCamera` (1.3, 2.15, -2.45) m from the hero's feet looking at (-0.1, 1.1, 2.5), 43 degrees: a
  three-quarter view from behind, the hero low on the left, the opponent's whole body and wind-up beside it (straight
  behind, the hero's big head covered the opponent's chest and sword arm, where its tells are: placed by numbers on
  2026-11-25); designed shots for the rest: the map's face-off over the hero's right shoulder (the opponent whole in the gap between
  the panels on 16:9), the intro (high along the platform at the place's backdrop,
  then the opponent close up with the VS card), a fall from the side and its splash, the super from the side, the rest
  wide, the winner from the front. **Effects** (`SwordFx`): sword trails, sparks, comic bursts, splashes (a cloud's poof
  above the clouds), the place's air, dizzy stars, the power's glow, the magic ball, the dragon's fire. **HUD**
  (`SwordGameHud`, one `HudBatch` draw from `tools/sword/art.py`'s `sword_ui.png`): plates with portraits
  (`SwordPortraits`) and a pennant a round won, the platform bar (both fighters' places, the water at its ends, red where
  one teeters), the clock, the power gauge, calls, the map (the duel card with a tip, the rows, eight move figures, the
  climb), the intro's place card and VS card, the results (three stars, the pennant, a sword, an outfit). **Music**:
  "Dueli mbi Ujë" (`sword.ogg`, a galloping, swung swashbuckler, 61 s in sections) and "Rruga e Kalorësit"
  (`sword_map.ogg`, an easy quest stroll), `tools/music/sword_songs.py`; new sounds `sword_horn` (a herald's fanfare as a
  round starts), `sword_whoa` (teetering), `sword_crumble`, `sword_splash`. **Balance** (`DuelTests.Balance_ByDifficulty`,
  `DuelSim`: simulated players with the camera's lag who read the tells; wins of 6 at the first / middle / last duel):
  Easy: perfect, good, careful child, child, masher 6 6 6, struggling 6 6 5; Medium: perfect, good, careful child 6 6 6,
  child 6 6 4, struggling 6 6 0, masher 6 6 2; Hard: perfect, good 6 6 6, careful child 6 6 4, child 6 6 0, struggling 6 1
  0, masher 6 6 0; a turtle (only shields) and standing still never win; a duel 0.3-1.7 minutes; versus: two good players
  8 / 16 each, a good player against a child 16 / 16. **Tests**: EditMode 34 (`DuelTests` incl. 2 explicit reports,
  `DuelMovesTests` on simulated bodies with glitches, `SwordProgressTests`; quick runner `S=unity/MoveItGames/Assets/Games/Sword;
  M=unity/MoveItGames/Assets/MoveSDK/Runtime; tools/logic-tests/quick/run.sh -- $S/Scripts/{SwordCampaign,SwordLevel,Duel,Duel.Brain,SwordProgress,DuelMoves}.cs
  unity/MoveItGames/Assets/Games/Tennis/Scripts/SwingDetector.cs $M/Joint.cs $S/Tests/Editor/*.cs`), PlayMode
  `SwordGameTests` 5 (port 5013): every place's map, intro, duel and tell (`sword_place<n>_*.png`, `sword_intro_vs.png`),
  the scripted duellist through the camera (`fake_sender --script sword`: 14 cuts, both slash sides, chops and two-handed
  chops, both shields, both leans, a jump, a duck, the super; `sword_duel.png`, `sword_tell.png`, `sword_cut.png`,
  `sword_shield_*.png`, `sword_lean.png`, `sword_jump.png`, `sword_super.png`), a won duel (`sword_teeter.png`,
  `sword_push.png`, `sword_fall.png`, `sword_splash.png`, `sword_winner.png`, `sword_results.png`: 3 stars, the next duel
  open), versus and together (`--script sword_duo --alternate`: `sword_versus.png`, `sword_together.png`). PerfLab:
  `autoplay=1` (the hero duels by itself: the right defence after each tell, cuts where the shield isn't, the super;
  nothing saved), `stage=0-3` (that place's champion again and again), `mode=versus|together`. **On the box** (2026-11-25, docs/hardware.md "Shpata!'s overhaul on the box"): uncapped at a
  pinned 300 MHz with the NPU loaded like one followed person, the map 38.6 fps, the lake 45.8, the bay 42.9, the castle
  44.4, the clouds 50.7; the split screen with two people's load 32.0 (its CPU threads the limit: main 24.5 ms, render
  19.2). As it runs (the 30 fps cap, clocks free, 78-80 °C, the GPU at 200-300 MHz): the map, the lake and the castle 30.0
  fps (0-0.3 % of frames late), the clouds 29.7-29.9, the split screen 29.9-30.0 (0.3-0.7 %). Found there and fixed: the
  map's side-on face-off didn't fit 16:9 (now over the hero's shoulder), the castle's torches glowed like fog (smaller
  balls, the glow material at `_Strength` 0.5, `_EdgePower` 2.4), the portraits' MSAA error (Superboks!'s too), a 1.3 s
  stall the first time a place with lamps showed (the glows' shader compiled at its first draw: `SwordWorld.Prewarm`).
  Then a new opponent's chibi took 0.05-0.71 s to build the first time (Mjekërkuqi 664-711 ms, Mbretëresha 490-499 ms):
  a stall on the map while browsing duels and as a won duel's next intro starts; fixed for every game's chibis on
  2026-11-25 (23-29 ms, 1 ms when built before: the chibi bullet's "Making a chibi is cheap"). The box ran this build (2026-11-25 ~01:00; the one before is
  `builds/android/Tundu-2026-11-24-before-sword-overhaul.apk`).
  **Not yet**: the user's and a child's play test (above all: the three-quarter view from behind on the TV, the tells'
  length per difficulty, whether a 2.6 torso-lengths-a-second cut is quick enough to read and slow enough for a child, the
  shields' two places, the two-handed chop, the ring-outs' pace), the Albanian (`SwordStrings`: all of it, the
  opponents' names, titles and tips, the places' names and lines, the moves' captions, the calls ("Në ujë!", "Goditja e
  Madhe!", "Platforma po shembet!", ...), the results, and the home tile's new line "Duelo me kalorësit mbi ujë dhe shtyji
  në ujë: nga liqeni deri te retë").
  **Console polish (2026-11-25 evening, the user: "do a complete polish of the sword game. graphics animation music
  effects models ... ready for production for a console ... keep in mind the performance of the box ... so that it doesnt
  look like an AI game")**. Looked at on the TV first (`unity/captures/box-sword/polish-before`): the see-through hero a
  jellyfish of streaky hair strands, its shield a blank white card; the portraits pale; the HUD dark rounded pills in the
  default font; the clouds' place faceted lilac lumps; the castle one flat navy; the crowds Sporte!'s athletes in
  T-shirts. Now: (1) **our own lettering** (`tools/sword/lettering.py`: chunky rounded capitals for the whole Albanian
  alphabet, the digits and the punctuation as stroke glyphs, drawn as stickers with an outline, a 3D edge and a gloss; a
  white set the HUD tints and a gold set; `--preview` writes `tools/sword/out/lettering.png`), laid out by
  `SwordLettering.cs` from the sheet's glyphs into the HUD's batch (letters pop in one by one, bounce, wave): every big
  word (the calls, the names, the clock, the titles, the start prompt) and the logo "SHPATA!" with a sword through it;
  (2) **a storybook knight's HUD** (`tools/sword/hud_art.py`, `SwordGameHud.cs`; Wii Swordplay shows little but the
  names and the rounds won, Chambara clean badges, Skyward Sword parchment and gold): each fighter's face in a gold crest
  on its colour, its name on a ribbon (a long one smaller), a flag a round won (unfurling); the platform as a little bridge
  of 24 planks on a walnut board over the water with both faces on it (the crumbled ends' planks fall away in sudden
  death, a teetering end glows red); the clock in a gold medallion, the round under it; the super's power a sword whose
  blade fills with gold light (it twinkles when full; player 2's mirrored); the round's call over crossed swords; the map
  on parchment and walnut (the duel card, the rows, the moves on plaques, the climb as an inked scroll with heraldic
  shields for the duels); the results on a sealed parchment; `tools/sword/hud_mock.py` lays the duel HUD over a picture
  with the game's numbers for a look before Unity; the sheet is 2048 x 3024 now (`SwordArtImport`: up to 4096);
  (3) **the faces in their true colours**: both cut round into one texture (`SwordPortraits.Atlas`,
  `Resources/TunduPortraitAtlas.shader`), the batch's second texture (drawn by IMGUI they came out pale on the box);
  (4) **the see-through hero**: its hair one glassy volume (Tundu/AthleteGhost's `_GhostHead`: the hair's normals out from
  the head's middle; the head's place is the chibi's `HeadPosition`), its sword and shield marking the stencil so the
  ghost leaves them solid (Tundu/Athlete's opt-in `_StencilPass`, the ghost's `_StencilComp`; runtime copies of the
  materials), the heater shields' backs wooden (`swords.py` `back_region`: they took the rim's silver and read from
  behind as a blank white card); (5) **the places**: the clouds rebuilt (`places.py`: cumulus heaped from puffs lit as one
  volume, sky islands with strata, trees and streaked waterfalls, temple columns some broken with rune bands, a ruined arch
  of wedge stones with a glowing keystone, the Dragon's peak a slim spire far behind, sky lanterns kept out of the
  camera's way), the castle's torches and lamps baked into the stones' colours and glow at the vertices (`Lights`,
  `box_grid`: the walls on grids so the light has vertices to land on); (6) **the crowds**: the chibis in each place's
  clothes (`art/sword/crowd.py`: the village's tunics, straw hats and headscarves; the pirates' stripes, bandanas,
  tricorns, eye patches and red beards; the castle's knights, hooded townsfolk, a lady and a lord; clapping and cheering,
  Sporte!'s atlas layout, `Resources/sword_crowd_<place>.png`, loaded by `SwordWorld`); (7) **feel**: a hit-stop on every
  impact (0.04-0.16 s: the duel's clock nearly stops, the sparks fly on), a shockwave ring on big blows, the super's focus
  lines and a white flash, a glint at the end of every wind-up (the tell's moment, earlier on Easy), footwork (shuffling
  steps when pushed back or stepping in), a fencer's salute in the intro, and **faces that change, blink and turn**
  (their faces grin on a wind-up, look sad when cut, cheer when they win; every chibi's head and face bones work since
  2026-11-26: see the chibi bullet); (8) **music**: each place its own
  arrangement of the duel's tune (`tools/music/sword_songs.py`): the lake keeps "Dueli mbi Ujë", the cove "Dueli në Gji"
  (a pirates' hornpipe: tin whistle, nylon guitar's boom-chick, steel drum, bongos), the castle "Dueli në Kala" (a noble
  minor march: the flute low over a dulcimer, bells, a strings pad, a snare), the clouds "Dueli mbi Re" (the finale, a
  step higher: whistle and xylophone in octaves, a choir pad, glockenspiel, harp sweeps), all at the lake's loudness
  (-14.7 dB RMS). Also: `ColourOf` keeps the opponent's colour (its look was made every frame: ~3.5 % of the box's main
  thread), PerfLab `hud=off` (the HUD's cost). Tests: EditMode 34 unchanged, PlayMode `SwordGameTests` 5/5 (screenshots
  in the new style). **Seen on the box after it and fixed** (2026-11-26, `unity/captures/box-sword/polish-final`): the
  camera glided from behind the hero to the winner's front past its head (a cut now: `Shot.Winner` in `Cuts`); the
  crowds' quads in a row lay in one plane and z-fought where the chibis' big heads overlap (speckled blocks): Sporte!'s
  `Fans` now steps neighbours 3 cm apart in depth (each seat by its place in the file, the same people on the same
  seats: Sporte!'s, Superboks!'s and Gara!'s crowds too); long names read as one word ("KALORËSII DRAGOIT"): the lettering's
  word space 0.3 → 0.45 em (all three checked on the TV). **On the box** (docs/hardware.md "Shpata!'s console polish on
  the box"): uncapped at a pinned 300 MHz with a person's NPU load the map 38.0 fps (the overhaul 38.6), the lake 42.6
  (45.8; 48.8 without the HUD), the bay 40.7 (42.9), the castle 41.8 (44.4), the clouds 45.6 (50.7), the split screen
  32.3-36.8 in a duel (32.0); as it runs (the 30 fps cap, clocks free, 69-75 °C) the map, the lake and the castle 29.9 (0.6-0.7 %
  of frames late), the clouds 30.0, the split screen 29.2 with two 10 s windows of the duel at 27.2-28.0 (11-20 % late,
  the GPU at 200-300 MHz; the overhaul's 29.9-30.0). The HUD is ~3 ms of a frame at a pinned 300 MHz: the levers are
  `TunduHudBatch`'s per-pixel `pow()` back to sRGB on the gamma-blend path (a sheet imported linear skips it), the
  bridge's 24 planks drawn over the board one by one, the split screen's resolution. The box runs this build
  (`builds/android/Tundu.apk`, 2026-11-26 02:40; the one before the overhaul and polish:
  `builds/android/Tundu-2026-11-24-before-sword-overhaul.apk`). **Not yet**: the split screen back to a steady 30 in a
  duel on a hot box; the user's and a child's look and play test (the lettering, the HUD, the faces, the four songs); the
  Albanian (`SwordStrings`, as listed above).
  **Wii Swordplay's mechanics from the disc (2026-12-08, the user: "take more mechanics from the wii [sword] game, while
  keeping the progressive gameplay of ours")**: Wii Sports Resort's Swordplay read from the user's disc as Tenis! and
  Superboks! were (**`docs/wii-sword.md`**: Resort is one DOL, `US/sys/resort/WiiSports2P.dol`, no RELs; Swordplay is the
  `SwfScene`, its code 0x805F0000-0x80655400; the computer's numbers are a named database, `Cpu/Sp2SwfCpuData.exbin`: 100
  ranked duellists x 55 fields; everything extracted and decompiled stays in `D:\WiiStudy\resort`, the tools in
  `D:\WiiStudy\scripts3`). Taken, the climb, opponents and their lessons, rewards, difficulties, versus and together
  unchanged: **the block's recoil, both ways** (Wii's core loop: an opponent's cut stopped by the hero's shield knocks its
  sword back, staggered `SwordLevel.Recoil` 0.85 .. 0.5 s, a cut into it a counter ×1.6; a strong one sometimes presses a
  blocked combo on, `RetryShare`; the hero's cut into its shield bounces back: 0.45 s in which its cut is a counter ×1.25,
  and it strikes into that at its rank's counter rate; two players: a blocked cut staggers its cutter; event `Recoil`,
  `FighterView.Recoil`: the sword thrown back over the shoulder, sound `sword_bounce`), **hit classes by the swing's speed**
  (Wii's three: light under 4 torso lengths a second, hard from 6.5, its 8 : 13 step; `SwordLevel.ClassOf`, `HitClass`,
  `DuelEvent.Class`; the push grows with the speed from `SlowPush` 0.95 / 0.85 / 0.8 by difficulty to 1.25; the opponent
  flinches 0.25 / 0.35 / 0.6 s (`SwordLevel.HurtOf`) and shrugs off light cuts more; each class its sound (new
  `sword_hit_big`), hit-stop 0.035 / 0.05 / 0.11 s, shake, crowd), **the mind on Wii's curves** (`WiiSwordplay`: strength 0
  .. 1 = Wii's rank 99 .. 25; `DefendSkill` and `CounterRate` (×0.75) from its bands: the strongest strike back much more,
  the middle a little less), **feints** (Wii's top third: from Hard's late duels, half Wii's rate, the wind-up shows the cut
  the other shield stops and turns into the real one at the commit with at least 0.4 s left, `Duel.FeintLeft`; the blade
  glides to its new pose; "Fintë!" and a tip the first time; never on Easy or Medium), **the countdown** (the round's last
  ten seconds tick: `sword_tick`, `sword_tick_hi`) and **the crowd** (a gasp at the edge, `box_ooh`; a roar at the
  ring-out, `box_cheer`). New sounds in `tools/music/sfx.py` `sword_wii`. Balance (`Balance_ByDifficulty`, the simulated
  players now swing at their own speeds: a child 3-6 torso lengths a second, a good player 4-8, a perfect one 4.5-9; wins of
  6 at the first / middle / last duel): Easy everyone 6 6 6; Medium perfect, good, careful child, child 6 6 6, struggling 6
  6 0, masher 6 6 2; Hard perfect, good 6 6 6, careful child 6 6 3, child 6 6 0, struggling 6 1 0, masher 6 6 0; a turtle
  and standing still never win; duels 0.3-1.9 minutes. Tests: EditMode `MoveIt.Games.Sword.Tests` 38/38 in Unity (new
  `WiisRecoil_...`, `WiisHitClasses_...`, `AFeint_...`, `WiisCurves_ByRank_...`; quick runner as above plus
  `$S/Scripts/WiiSwordplay.cs`, 36), PlayMode `SwordGameTests` 5/5. **On the box** (2026-12-08 ~17:35,
  `builds/android/Tundu.apk`; the one before is `builds/android/Tundu-2026-12-08-before-wii-sword.apk`): each place's
  champion fought by autoplay 30.0 fps (0-0.3 % of frames late, main 9.1-11.2 ms, render 5.6-7.1 ms); a live duel with
  `fake_sender --script sword` over Wi-Fi 30.0 fps (0-1.3 % of frames over 34 ms, main 9-11 ms, 67 °C, the GPU at the
  policy's 600 MHz), 28 cuts read, Bardhi beaten 2-0 (the box's saved progress has that duel won); no errors.
  **Not yet**: the user's and a child's play test (does block-then-strike-back read and feel fair with the camera's lag, are
  hard cuts reachable for a child (the classes are in torso lengths a second: a guess), the feints on Hard, the ticks and the
  crowd over the music), the Albanian (`SwordStrings.Feint` "Fintë!", `FeintTip` "Fintë! Shiko shpatën deri në fund.").
  Speed Slice and Showdown were built after (below).
  **Speed Slice (2026-12-08, a side session: "build a Speed Slice mode ... after Wii Sports Resort's"; docs/wii-sword.md
  "Speed Slice, built")**: the map's "Loja" row (the Showdown session's: DUELI / PRERJA / PËRBALLJA, `SwordProgress.Game`,
  `SwordGame.Modes.cs`'s `partial void Slice*` hooks) chooses it. A thing drops onto a wooden stand between the two knights on
  the place's platform, a moment later an arrow shows the way, whoever cuts that way first scores; first to ten (Wii's,
  read from the disc: 0x8062D864), a match point at nine. A cut the wrong way or before the arrow bounces off and stuns its
  cutter (Wii's three-second caution: here 2 / 2.4 / 2.8 s by difficulty, a medallion counting down over its head). Ways:
  ← → ↓ on Easy (within 50 degrees), the two diagonals down too on Medium and Hard (40 / 35); never up (a raise). Judged
  at the moment the camera saw each cut (`SpeedSlice`, engine-free): a point waits for the other player's camera, the
  computer's up to 0.35 s; a cut the wrong way followed within 0.45 s by a quicker one back the arrow's way was a wind-up.
  The computer on Wii's `makiwariResponse` / `makiwariSpeed` by rank (the ladder's strength 0..1 = Wii's rank 99..0,
  `WiiSpeedSlice`) with Wii's rubber band (±0.3 five points apart), scaled to a person through a camera: from the arrow to
  its cut Easy's first rival 2.19 s .. Hard's last 0.74 s, never under 0.3 s to react; it cuts the wrong way itself 12-3 %.
  Against the climb's twelve knights one after another per difficulty (`SliceProgress`, saved apart as "sword.slice": the
  duel's progress untouched), or two players side by side (the split screen). The things as code (`art/sword/slice.py`:
  watermelon, melon, orange, apple, pumpkin, pineapple, cake, loaf, cheese, log, candle, egg, the stand; standalone:
  `blender --background --factory-startup --python art/sword/slice.py -- --ao --preview --export` ->
  `Sword/Resources/Slice.fbx`, readable), cut open at runtime along the winner's cut (`MeshSlicer`: the cut face in the
  thing's inside colours, `SliceView.Inside`), the halves tumbling onto the planks or into the water. HUD
  (`SwordGame.SliceHud.cs`): the arrow drawn as shapes in the batch over the thing, the score on a walnut board, a seed a
  point, the caution, the results on parchment; the map's card, rival row and ladder. Sounds `sword_slice_*` (sfx.py
  `sword_slice`). Code: `SpeedSlice.cs` (+ `SliceLevel`, `WiiSpeedSlice`), `SliceProgress.cs`, `SliceView.cs`,
  `MeshSlicer.cs`, `SwordGame.Slice.cs`, `SwordGame.SliceHud.cs`, `SliceStrings.cs`. Keys: ← → ↓, Z ↙, X ↘ (the remote's ← →
  ↓). PerfLab `game=slice` (+ `autoplay=1`, `diff=0-2`, `rival=0-11`, `mode=versus`). Balance
  (`SpeedSliceTests.Balance_ByDifficulty`, `SliceSim`; wins of 6 against rivals 1 / 6 / 12): Easy perfect, good, careful
  child, child, struggling 6 6 6, masher 0 2 1; Medium perfect, good, careful child 6 6 6, child 6 6 4, struggling 6 3 1,
  masher 1 0 0; Hard perfect, good 6 6 6, careful child 6 6 1, child 6 5 0, struggling 1 0 0, masher 0 0 0; standing still
  never; 0.6-1.4 minutes a match. Tests: EditMode `SpeedSliceTests` 12, `DuelMovesTests.SpeedSlicesWays_AreReadWithinTheirTolerance`
  (every way read within 28 degrees at worst on simulated arms with the box's glitches); quick runner as the duel's plus
  `$S/Scripts/{SpeedSlice,SliceProgress}.cs` and `$S/Tests/Editor/{SliceSim,SpeedSliceTests}.cs` (filter `SpeedSlice`, seconds);
  PlayMode `SpeedSliceGameTests` (port 5036; `fake_sender --script sword_slice`: a cut every 3 s, each way in turn; the test
  shows each arrow just before the script's cut, every third a trap): 10-0 through the camera, all five ways scored, the
  traps bounced off; `TwoPlayers_SideBySide_TheScreenSplit`. **On the box** (2026-12-12, under the app's own heat policy,
  the NPU loaded like the players): Hard's last rival (the Dragon Knight above the clouds) played by autoplay for 5 min 30.0
  fps (0-0.7 % of frames late, main ~10 ms, render ~7 ms, 59-61 °C; autoplay won 10-8, 10-9, 10-7, 10-9); the split screen
  for two 29.4-30.0 fps (0-4.4 % late, main ~18 ms, render ~15 ms: over the heat budget like the duel's split screen);
  `fake_sender --script sword_slice` over Wi-Fi: started from the map by both hands up, every cut read as its way, 30.0 fps,
  no errors. The box runs `builds/android/Tundu.apk` (2026-12-12 13:47, with Showdown; the one before is
  `builds/android/Tundu-2026-12-09-showdown.apk`). **Not yet**: the user's and a child's play test (is the arrow read in
  time at TV distance, the stun's length, the diagonals for a child, the rival's pace by difficulty), a hot box, the
  Albanian (`SliceStrings`: all of it; the game row's "PRERJA" is ShowdownStrings.GameName's).
  **Showdown (2026-12-08/12, a side session: "build a Showdown mode for Shpata! after Wii Sports Resort's"; docs/wii-sword.md
  "Showdown, read and built")**: the third game on the map's "Loja" row (`SwordProgress.Game` 2, appended to "s1"; the row,
  `Phase.Showdown` / `Phase.Slice`, `MapFoe` and the dispatch into each mode were built here: `SwordGame.Modes.cs`). Read
  from the disc first: Kumite's database is 20 stages of 35-70 enemies each (an ordered list of body types and computer
  records), body types with a life of 1 / 2 / 3, the grunts' records attacking once in ~8 s with a 1.7 s tell, the stance
  guards striking back every time a cut bounces (`D:\WiiStudy\scripts3\kumite_dump.py`). Built: the path is the climb's four
  places, a stage each (opened in turn per difficulty: `ShowdownProgress`, saved apart as "sword.showdown"), five waves
  (22 / 24 / 26 / 28 enemies) and the place's champion at the end (6-13 cuts, its power attack). **One enemy at a time in
  front of the hero** a duel's gap away, the others waiting behind on the walkway (four at most), leaping up out of the
  water (a cloud) at its far end, knocked back into it (a camera can't aim a cut at one of a crowd, so Wii's crowd became a
  queue). Kinds (`EnemyKind`): soldiers (one cut, bucklers mostly down), brutes (two cuts, a hard cut counts two, shield up
  ~2/3 of the time), long-legged ones (two cuts, no shield, thrusts, sweeps from the cove on: jump), guards (behind a
  shield, slow to attack, strike straight back into a bounce), the champion. Their cuts are the duel's (`Duel.Meets`, the
  shield's two places, the defence window, the impact waiting for the camera) with long tells (1.45 s .. 0.85 s, power
  1.65 .. 1.15, a glint at the end); a cut in a soldier's wind-up stops it, brutes, guards and the champion often shrug it off
  ("S'u ndal: mbrohu!"); some step up already swinging (15-55 %). Wii's recoil both ways: their cut into the shield opens
  them (a cut counts double), the hero's cut into a shield knocks its sword back and no cut counts for 0.5-0.65 s (Wii's
  stunned loop). Hearts 6 / 5 / 3, combos on every landed cut (calls at 5, 10, 20...; a hit resets), balloons between waves
  (3 / 2 / 1, any cut pops one: a heart back), the super knocks the whole walkway in (three cuts on the champion); stars:
  cleared, at most 2 / 1 / 1 hearts lost, a combo of 10 (Hard 15). The view is the duel's (behind the see-through hero at
  `ShowdownLevel.HeroZ` -1.45), shots for the stage's start, the champion landing, the super, the end; the enemies the
  chibis in each place's clothes (`ShowdownLooks`: the lake's cadets, the cove's pirates, the castle's guards, the Dragon's
  horned shadow knights; the waiting ones in low detail, the looks built one a frame through the first call, pooled); HUD
  (`SwordGame.ShowdownHud.cs`): the crest and hearts (a new `heart` piece in tools/sword/hud_art.py), the waves as little
  shields and the champion's star on a walnut board (its crest and life as planks once it's on), the combo top right, the
  super's sword, the map's card and the path on the scroll, the results; 3D balloons; sounds `sword_leap`, `sword_combo`,
  `sword_heart` (sfx.py `sword_showdown`); `SwordFx.Splash` got `size` / `word` (Showdown's small splashes). Code:
  `Showdown.cs`, `ShowdownLevel.cs`, `ShowdownProgress.cs`, `ShowdownLooks.cs`, `ShowdownStrings.cs`,
  `SwordGame.Showdown.cs`, `SwordGame.ShowdownHud.cs`; `FighterView.FollowState` / `FollowPlayer` (the duel's posing
  without a `Duel`). PerfLab `showdown=0-3` (+ `autoplay=1`: that stage again and again, nothing saved). Balance
  (`ShowdownTests.Balance_ByDifficulty`, the duel's simulated players; stages cleared of 6 at the lake / the clouds, ~1
  minute each): Easy everyone 6 / 6; Medium struggling and masher 6 / 5, the rest 6 / 6; Hard perfect, good, careful child
  6 / 6, child 5 / 4, struggling 4 / 1, masher 4 / 1; standing still never (Showdown is the climb's lighter side, as Wii's
  is). Tests: EditMode `ShowdownTests` 17 (quick runner as the duel's plus `$S/Scripts/{ShowdownLevel,Showdown,ShowdownProgress}.cs`
  and `$S/Tests/Editor/{DuelSim,ShowdownSim,ShowdownTests}.cs`, filter `Showdown`; list the test files: the folder has
  Speed Slice's too), Unity's `MoveIt.Games.Sword.Tests` 68/68; PlayMode `SwordShowdownTests` 2/2 (port 5013): `fake_sender
  --script sword` starts it from the map by its raised hands and knocks the lake's enemies in through the camera (19 cuts,
  13 down, both shields, 9 of their cuts met), the game playing itself clears the lake (56 s, 3 stars; `showdown_*.png`).
  **On the box**: (2026-12-12, measured on the Speed Slice session's build, which carries Showdown unchanged; `unity/captures/showdown-20261208`: `fit.sh`, `product.sh`): the game playing itself, under the product's caps (CPU 1.416 GHz, GPU 600 MHz, the NPU loaded like one followed person) every stage 30.0 fps (0-0.1 % of frames late, main 12.3-12.8 ms, render 7.9-8.3 ms, the GPU 30-34 % busy at ~550 MHz), heading for 77.8-78.6 °C by the heat model against the duel's 77.7 °C at the same place: at the budget, like the duel; under the app's own policy 9.5 minutes of the castle (the warmest) 30.0 fps, the clocks never trimmed (a box cold from a reboot: 55 -> 59 °C); a stage's start dips to 28.7-29.4 fps for a window (the place and the looks built); no errors. The box runs that build (2026-12-12 ~12:47; before: `builds/android/Tundu-2026-12-09-showdown.apk` (Showdown alone), `Tundu-2026-12-08-before-showdown.apk`). Seen on the TV and fixed after (not built yet): the round shields' wooden back colour on their face (`ShowdownLooks`).
  **Not yet**: the user's and a child's play test (one enemy at a time: enough pressure? the tells' length, the queue
  readable at TV distance, the recoil's 0.5-0.65 s without cuts, the balloons), two players (Showdown is solo), the
  Albanian (`ShowdownStrings`: "Loja", "DUELI / PRERJA / PËRBALLJA", "Përballja!", "Etapa", "Vala {n}!", "Vala e fundit!",
  "Kampioni!", "Godit balonat: zemra!", "Zemër!", "{n} RRESHT!", "S'u ndal: mbrohu!", "U kthye!", the tips, "Mbetën: {n}",
  "Në fund: {name}", the results' lines).
- **Superboks! (game 6; replaced Fluturo! on 2026-11-18; overhauled 2026-11-19 evening, user: "i need a complete
  graphics and gameplay overhaul of the boxing game, to make it production ready and fun like the wii box game. keep in
  mind the performance of the box, and dont over AI it, keep it well designed. i also dont like first person
  perspective, i want more from behind see through but the camera a bit at the top").** History: the first version
  (2026-11-18, user: "convert the superhero punching game into a boxing type game, see the wii sports punching ... stage
  by stage stronger enemies, a box ring, a roof, a mountain, outer space; you find out the progression; see how wii
  sports box handles the campaign and difficulties") had six stages, a view over the shoulder and tells answered by
  on-screen hints; the user: "I don't want it like a quick time event, I want the enemy as an actual AI making
  decisions; better perspective and performance", so the second (2026-11-19 afternoon) had an AI that perceived,
  remembered, tired, feinted and circled, and a first-person view (Kinect Sports'), 31.8-39.3 fps uncapped on the box
  (that build: `builds/android/Tundu-2026-11-19-before-boxing-overhaul.apk`). The overhaul keeps the physical punches
  and the climb's idea, and rebuilds the rest: Wii Sports Boxing's view and its readable rules, a smaller AI with a
  personality per opponent, four stages built as code. Fluturo! (the flying punch runner, 2026-10-10..15) is in git
  history up to 095e6fa and `D:\Backups\fluturo-city-2026-11-18`; its song "Sky Patrol" (`fly.ogg`) plays on the map,
  `fly_star` and `fly_return` are used, the other `fly_*` sounds and fake_sender's `fly`, `turns`, `brawl` are unused.
  Research (first version): **Wii Sports Boxing** (three rounds of a minute, knockdowns and the referee's count, get up
  by punching left and right, three knockdowns in a round = TKO, a decision; matched by skill points up to the champion
  Matt; behind the player's see-through Mii, the opponent big in front; a dodge = a slow-motion moment to counter; an
  opponent who's been hit a few times covers up), **Punch-Out!! Wii** (circuits of ever stronger opponents, each a
  personality with a tell),
  **ARMS** Grand Prix (a level chosen before the run), Kinect Sports Boxing (first person: the user didn't like it).
  **The climb** (`Campaign`, engine-free): four stages, three opponents each, the third the stage's champion (its belt,
  its gloves, a power punch): **Palestra** (the neighbourhood's gym at night: Beni "Topi", the sparring partner, slow
  tells; Rina "e Shpejta", quick; Leka "Kampioni", the haymaker), **Çatia** (a tower's roof at sunset: Robo-Tik "Ora",
  the same punches on a fixed beat (`Rhythm`); Magneta "Magneti", a low guard; Robo-Bosi "i Hekurt", the rocket fist),
  **Mali** (a platform on a snowy summit over the clouds: Ujku "i Malit", combos; Shqiponja "e Bjeshkëve", slips and
  counters; Jeti "Gjigandi i Borës", 1.3x as big, the sweep), **Yjet** (the villain's floating arena among the stars:
  Gugu "nga Hëna", tells that never last the same (`TellJitter` 0.38); Hija "e Heroit", the hero's shadow: learns the
  player's favourite punch and guards against it (`Mirror`); Doktor Errësira, the last: fireball and lightning).
  `OpponentProfile`: Tell, TellJitter, Aggression, Toughness, Power, its guards (open / high / low), Combo, Defense,
  Counter, Slip, Moves, Specials, Rhythm, Mirror, Taunt, Scale. Each fight opens when the one before is won; each
  difficulty its own climb (`BoxingLevel.StrengthOf` Easy 0..0.45, Medium 0.2..0.75, Hard 0.45..1 over the 12 fights).
  **The rules** (`Bout`, `Bout.Brain.cs`, engine-free; `BoxingLevel` has every number): the opponent waits behind its
  guard, then winds up (the tell: its body shows what comes; power punches called out by name), strikes and recovers. It
  chooses what to throw by the openings it sees through its reaction time (`Reaction` 0.42 -> 0.15 s: the body and
  uppercuts against raised gloves, a hook from the side the hero leans to, straight at an open guard; `Smart` 0.2 ->
  0.92 sharpens the choice), aims at the head through part of the tell (`Track` 0.3 -> 0.72) and then commits: a head
  that moves after that escapes. Its punches are physical as before (`Bout.Meets`, `Bout.Escape`; what the camera saw
  just before the impact decides, `DefenceWindow` 0.3 / 0.2 / 0.12 s, the impact waits up to 0.25 s for the camera's
  news): a straight punch is escaped aside or under, a hook under it or far from its side, an uppercut aside, a body
  punch by a step; the hero's raised gloves block head punches and body blows (`BlockChip` 0 / 0.1 / 0.15), uppercuts
  and the power punches (Haymaker, Rocket, Sweep, Lightning, Fireball) go through them. The hero's punches land where
  its gloves aren't (a high guard: the body and uppercuts; a low one: the head); punches in a row make it **cover up**
  (3, 4 early in a climb: `Covering` 1.15 s) and an uppercut **breaks the cover** (x1.3); a **dodge** = Wii's moment:
  time slows (0.4x for 0.55 s), it staggers, a **counter** counts x1.8; a flurry (`ComboToDizzy` 4 / 5 / 6) makes it
  **dizzy** (x1.5); it blocks or slips some punches (`DefendSkill` 0.03 -> 0.34 x Defense) and counters (`CounterRate`
  0.1 -> 0.55). Gone with the overhaul ("don't over AI it"): stamina, distance and footwork, feints, leading the aim,
  adapting to the player's dodges (only Hija learns, and only the favourite punch). Health counted in plain punches
  (`MaxHealth` 44 -> 80 x Toughness, champions x1.15). Rounds as Wii: 3 of 60 s, knockdowns and the count, the hero gets
  up by punching, TKO at three in a round, a decision. **The super**: landed punches, dodges and blocks fill the power;
  full, both arms up = the hero rises and dives (`SuperShare` 0.28 / 0.24 / 0.2 of its health), then it's dizzy.
  **The moves** (`BoutMoves`, unchanged): punches and their kinds (up = uppercut, across = hook, down and forward from
  low = the body), the guard (both wrists in front of the face), the head's and the hips' place in metres (a torso
  length = 0.5 m), both arms up = the super. Keys: J / K straight, U uppercut, I hook, B + a punch at the body, ↑ guard,
  ← → lean, ↓ duck, S super; the remote: OK punches, ↑ guard, ← → lean, ↓ duck.
  **The view** (`BoxingGame`): Wii Sports Boxing's: behind the hero and above (`FightCamera` (0.3, 2.62, -2.95) m from
  the canvas's middle, looking at (0, 1.12, 0.6), 44 degrees), the hero see-through (`Tundu/AthleteGhost`: a depth pass
  then its colour once, washed light, a glowing rim, lit at the vertices; 0.88x the size: the opponents are bigger as
  the climb goes on), the opponent big in front; the camera follows the player's lean, kicks in on a punch. Designed
  shots for the rest (`Shot`): the map's face-off between its panels; the intro (the arena from high behind the opponent
  round to the ring's side, the opponent close up from its front-left over the see-through hero's shoulder with the VS
  card and the portraits, then into the fight); a knockdown (0.4 s in the fight's view for the "POW!", then a low side
  shot as it falls in slow motion, then a higher one for the count: the hero standing, the referee counting); the hero
  down (from the side: the opponent over the hero, the referee between); the super from the side; the rest wide; the KO
  from the side, then the winner from its front-right (cheering: the fists pumped beside the head) on the left of the
  screen, the results card on the right. Every side shot is from the hero's left, inside the ropes (they run at ±2.2 m:
  outside, a rope crossed the lens), away from the referee; a cut clears the comic bursts. Placed with
  `tools/boxing/shots.py` (each point's place on the screen).
  **The referee** (`RefereeView`; a chibi in the new `RefShirt`, the low model lit per vertex): watches from the
  screen's right, walks to whoever is down and counts with his arm, at the end stands behind the hero's right shoulder
  (`EndSpot`: never between it and the camera) and points up at the winner.
  **The look**: the arenas as code (`art/boxing/arena.py`, Blender headless, Vrapo!'s kit: every vertex its colour,
  occlusion in alpha, glow in uv0; `build.py -- --arena --ao --preview --export`, ~3 s without previews;
  `ARENA_STAGES=gym,roof` builds some for a look, never export that): `Arena.fbx` with `Ring_<Stage>` (the ring in each
  stage's colours, the hero's corner blue, the opponent's red), `<Stage>_Set`, `<Stage>_Far`, `<Stage>_Sky`,
  `<Stage>_Beams`, `Roof_Beacon`, and the crowd's seats (`arena_seats_<stage>.txt`): the gym (bleachers on three sides
  full of people, a lighting rig with its beams, arched windows on the city, banners, bags, a scoreboard), the roof
  (deck, parapet, string lights, a water tower, AC units, an antenna, a billboard; the city's towers far, the sunset
  sky), the summit (a plank deck, rocks and snow, prayer flags, a hut, pines; the peaks over a sea of clouds; a red
  canvas: white, it melted with the snow and the yeti into one bright haze), the stars (a neon octagon, pylons with
  orbs, floating crystals, the citadel; the Earth, a ringed planet, the moon, a nebula). Shaders: `Tundu/Arena` (lit at
  the vertices: the toon light, sky and bounce, rim, occlusion, glow, haze; `_SKY` the dome, `_LITE`), `Tundu/ArenaGlow`
  (beams and halos, added, the near side only, faded at the vertices (the cones come in rings) where they turn from the
  eye and within ~3 m of it: cameras in the gym's cones saw a golden wash; faded per pixel, both sides, they cost the
  box ~35 ms), `Tundu/Portrait`. The crowd: Sporte!'s `Fans` on the seats, tinted per stage, cheering at the big moments
  only, camera flashes. Effects (`BoxingFx`): comic bursts (POW, BAM, WHAM, BOOM, K.O.!), stars, sparks, sweat, rings,
  confetti, the stage's weather (dust in the gym's light, snow on the summit, sparkles among the stars), dizzy stars,
  glows and bolts for the power punches and the fireball. The HUD (`BoxingGameHud`, one `HudBatch` draw from
  `tools/boxing/art.py`'s sheet `boxing_ui.png`: the bursts, panels, icons, the move figures, the stage icons): Wii-like
  plates (each boxer's face from `Portraits`: drawn once into a 256 px texture after its first pose; the name, health in
  ten segments, knockdown stars), the round and its clock, the power gauge, calls in the lower third, popups, the count
  over whoever is down, the intro's stage card and VS card, the map (the fight card with a tip about this opponent, the
  rows, the five moves' figures, the climb with its stage icons), the results card. Music "Champion's Corner"
  (`boxing.ogg`), the map "Sky Patrol", 12 `box_*` sounds. Scene `Games/Boxing/Boxing.unity` (`BuildBoxingScene`: no
  shadows, no post: the editor shows what the box shows), home tile 6, `BoxGraphics` "Boxing". PerfLab: `autoplay=1`
  (the hero fights by itself: the right defence after each tell, punches where the gloves aren't, an uppercut into the
  cover, the super; nothing saved), `stage=0-3` (that stage's champion, switching without reloading the scene).
  **Balance** (`BoutTests.Balance_ByDifficulty`, `BoutSim`: simulated players with the camera's lag who read the tell
  after their reaction time and move the head or raise the gloves, punch where the gloves aren't, uppercut a cover and
  counter after a dodge; wins of 6 at the first / middle / last fight): Easy: perfect, good, careful child, child, a
  masher (punches nonstop, never defends) 6 6 6, struggling 6 6 5; Medium: perfect, good, careful child 6 6 6, child 6 6
  3, struggling 6 5 0, masher 6 6 1; Hard: perfect, good 6 6 6, careful child 6 6 4, child 6 2 0, struggling 6 0 0,
  masher 6 2 0; a turtle (only the guard) and standing still never win; a fight 0.4-3.3 minutes.
  **Tests**: EditMode `BoutTests` 22 + 2 explicit reports (the punches' geometry, the guard, the commit, the camera
  wait, openings, defending and countering, the cover and its break, the dodge's stagger and the counter, dizzy, the
  robot's beat, the shadow learning, knockdowns, the count, TKO, the decision, the super, fireballs, the climb, the
  balance), `BoutMovesTests` 6, `BoxingProgressTests` 4 (save format "b2": the old progress starts over); quick runner
  `B=unity/MoveItGames/Assets/Games/Boxing; M=unity/MoveItGames/Assets/MoveSDK/Runtime; tools/logic-tests/quick/run.sh
  -- $B/Scripts/{Campaign,BoxingLevel,Bout,Bout.Brain,BoutMoves,BoxingProgress}.cs
  $M/{PunchDetector,OneEuroFilter,Body,Joint,JointTimeline,HandInterpolator}.cs $B/Tests/Editor/*.cs` (32, ~2 min with
  the balance); PlayMode `BoxingGameTests` 3 (port 5031): every stage's map, intro and fight (`boxing_stage<n>_*.png`,
  `boxing_intro_vs.png`), `fake_sender --script box` through the camera pipeline (44 thrown, every kind: 32 landed, 9
  blocked; the guard, both leans, the duck and both arms up seen), a fight won by knockouts (`boxing_knockdown.png`,
  `boxing_count.png`, `boxing_ko_side.png`, `boxing_ko_front.png`, `boxing_results.png`).
  **On the box** (2026-11-19 evening, docs/hardware.md "Superboks!'s overhaul on the box"; PerfLab `autoplay=1` +
  `stage=0-3`): the first build's gym ran 17 fps uncapped at 300 MHz: its eight cones of light (per-pixel fades, both
  sides, additive over the ring) cost ~35 ms; now in rings with the fades at the vertices, the near side only: ~3 ms.
  Uncapped at a pinned 300 MHz with the NPU loaded like one followed person: the map 34.2 fps, the gym 36.6, the roof
  44.1, the mountain 46.2, the stars 46.6 (the first-person build: 31.8-39.3). As it runs on a hot box (81-82 °C, the 30
  fps cap, clocks free): the fights 29.2-30.0 fps (0.2-5.7 % of frames late, the gym the most; main ~12 ms, render ~7
  ms), the map 28.9 (7.5 % late, main 17 ms as before). No errors; the AI kept 30 poses a second. The box runs this
  build (2026-11-19 ~23:00; the first-person one is `builds/android/Tundu-2026-11-19-before-boxing-overhaul.apk`).
  **Not yet**: the user's and a child's play test (above all: the view from behind and above on the TV, whether the
  see-through hero hides too much or too little, the tells' length per difficulty, the cover-up and the uppercut that
  breaks it, the dodge's slow motion, the shots between), the Albanian (`BoxingStrings`: everything, the opponents'
  names, titles and tips, the stage names, the moves' captions, "Superboks!", "NGRIHU!"), two players, a training mode
  (Wii's bag and dodging drills).
  **Wii Boxing's mechanics from the disc (2026-12-07, the user: "take more mechanics from the wii box game, while keeping
  the progressive gameplay of ours")**: Wii Sports Boxing read from the user's disc as Tenis! was (**`docs/wii-boxing.md`**:
  its code at 0x802FC0B4-0x8034A000 of `SportsPackUP.dol`, the punch table (jab 5, straight 10, hook and uppercut 15 × the
  swing's strength × how square it landed), hit classes, the damage gauge and its stagger, the knockdown rule, the count at
  50 frames, slow-motion presets, the crowd's excitement, no music in the ring, the 39 ranked opponents by skill points,
  the three trainings; the decompile in `D:\WiiStudy\out\box_v.c`, `D:\WiiStudy\scripts2\fn.sh <address>` prints one
  function with the paired-single noise taken out by `clean.py`; the computer's moment-to-moment choices weren't traced).
  Taken, the climb, opponents, stars and difficulties unchanged: **Wii's knockdown rule** (`Bout.Stagger` 0..1: every
  landed punch rocks the opponent, `StaggerOf` 0.13 × its damage up to 0.3, times its chin `BoxingLevel.StaggerScale`
  1..0.85; it drains only once left alone, Wii's ramp; a knockdown gets up at the count `2 × (4 × stagger + knockdowns -
  ExtraGetUps)` (`Bout.GetUpCount`; one for strength from 0.5, one for a champion), from ten it stays down; the climb's
  `DownsToKO` ceiling kept; Superboks!'s addition: the opponent landing a punch keeps 35 % of its stagger, `StaggerKept`,
  else a player punching nonstop without defending won 79 % of Hard's middle fight; a gold gauge under its plate, a star
  when a knockdown would be a knockout), getting up with Wii's 90/80/70/60 % × `GetUpShare` 0.6..0.55, +10 % between
  rounds, the count at 0.83 s, a hook = an uppercut = 1.5 straights, speed 0.85..1.2, **hit classes** (`Bout.ClassOf`,
  `BoutEvent.Class`: small, medium, big, counter, each its burst, sound, shake and a hit-stop 0.03-0.13 s in
  `BoxingGame`), a knockout's fall at 12 % speed, **no music during the rounds** (`BoxingGame.FightMusic` false; the music
  on the intro and the results): `box_crowd` (a murmur loop), `box_ooh`, `box_cheer` (tools/music/sfx.py) and an
  excitement level after Wii's. Balance (`Balance_ByDifficulty`, wins of 6 at the first / middle / last fight): Easy all 6
  6 6; Medium perfect, good, careful child 6 6 6, child 6 6 3, struggling 6 6 0, masher 6 6 1; Hard perfect, good 6 6 6,
  careful child 6 6 4, child 6 3 0, struggling 6 0 0, masher 6 3 0; turtle and still never; fights 0.4-2.9 min (the old
  table within one win). Tests: EditMode 35 in Unity (new `WiisKnockdownRule_...`, `TheStagger_BuildsWithPunchesInARow_...`;
  quick runner 33), PlayMode `BoxingGameTests` 3/3 (the scripted boxer's flurry knocked Beni out at the first knockdown,
  stagger 1.0). **On the box** (2026-12-07 ~22:15, `builds/android/Tundu.apk`; the one before is
  `builds/android/Tundu-2026-12-07-before-wii-boxing.apk`): each stage's champion fighting by itself 30.0 fps (0-0.3 %
  late, main ~10 ms, render ~6 ms, 57-59 °C), a live fight with `fake_sender --script box` over Wi-Fi 30.0 fps, 0 % late,
  73 punches read, no errors. **Not yet**: the user's and a child's play test (do flurry knockouts feel earned, is the gold
  gauge readable at TV distance, the crowd instead of music, the hit-stops' weight; no new strings), the training drills
  (Wii's mitts, dodging thrown balls, the sandbag).
  **The general polish (2026-12-07 night, the user: "do a general polish now")**: **our own comic lettering**
  (`tools/boxing/lettering.py`: Shpata!'s stroke alphabet for the whole Albanian alphabet leant forward like a comic's
  action lettering, heavier, an ink outline, a 3D block with halftone dots; a white set the HUD tints and a gold set;
  `--preview` writes `tools/boxing/out/lettering.png`), packed into `boxing_ui.png` (now 2048 x 2496, `BoxingArtImport`
  up to 4096) and laid out by `BoxingLettering.cs` (Shpata!'s `SwordLettering` with Superboks!'s metrics): the title
  "SUPERBOKS!", the names on the plates, the clock, the round, "SUPER", the popups, the count, "NGRIHU!", the calls (gold
  for the big ones, popping in), the intro's stage and VS cards, the map's names and stages, the results; **comic cards**
  (the sheet's `card` piece: a thick ink outline, a lit top edge, a shaded bottom, over a soft offset shadow:
  `BoxingGameHud.Card`) for every panel; **the faces in their true colours** (`Portraits.Atlas`: every boxer's face cut
  round into one texture by `Resources/TunduPortraitAtlas`, the batch's second texture: drawn by IMGUI they came out pale
  on the box; mind that `HudBatch.Nine` reads the second texture unless `fromSheet: true`: the first polish build drew
  every panel from the faces' atlas, i.e. not at all); **the see-through hero's hair as one glassy volume**
  (Tundu/AthleteGhost's `_GhostHead` set to the hero's head every frame, as Shpata!'s; runtime copies of the ghost's two
  materials); **a glint at the end of every tell** on the opponent's wind-up glove (earlier on Easy); **the map's own
  tune** "Rruga e Kampionit" (`boxing_map.ogg`, `tools/music/boxing_songs.py`: a training montage's swagger, G major, 112
  BPM, whistle over electric piano and pizzicato, 34 s, at the others' loudness), replacing Fluturo!'s "Sky Patrol". Tests:
  EditMode Superboks!'s 35 pass (the run also had the training session's `TrainingTests`, its balance test failing while
  that work goes on), PlayMode `BoxingGameTests` 3/3 (screenshots in the new style). **On the box** (2026-12-07 ~22:50,
  `builds/android/Tundu.apk`; the one before the polish is `builds/android/Tundu-2026-12-07-wii-boxing.apk`): each
  stage's champion fighting by itself 30.0 fps (0 % late, main 8.4-9.8 ms, render 5.6-6.2 ms, 62 °C), a live fight with
  `fake_sender --script box` 30.0 fps, 0 % late, 75 punches read, no errors; the lettering, cards and faces checked in the
  TV's screenshots. **Not yet**: the user's look at the lettering and the map's tune on the TV.
  **The trainings (2026-12-07/08, a side session: Wii Sports Boxing's three, docs/wii-boxing.md "The trainings, built")**:
  the map's new first row ("Loja": the climb, or a drill; remembered) opens three drills in the gym's ring, the referee as
  the coach (`RefereeView.FollowCoach`: throwing, holding mitts, clapping), the climb, stars, belts and difficulties
  untouched. Rules engine-free (`Drill` and `DodgeDrill`, `MittsDrill`, `BagDrill`; what the camera saw decides, every
  moment waits up to 0.25 s for its news): **Shmangu!** (dodging): Wii's ten levels read again from the disc (speed 0.8-2,
  a spin, the pause after a throw 20, 16, 4, 8, 2, 3, 3, 5, 10, 5 frames, the next level once the score passes 3, 6, 10, 15,
  25, 35, 40, 50, 55, a special chance, two patterns): a tennis ball at the head (ping-pong on the curving levels), two
  with one beside the head (which way not to go: a baseball on level 3+), an underhand bowling ball (big), a golf ball
  (quick); aimed at the head as he lets go, `Bout.Meets`' geometry over the last 0.25 s; score dodged minus hit (Wii's);
  **the third hit ends it** (at most 100 s: a timed minute gave every good player the same score); **Dorashkat** (the
  mitts): 7 patterns (straight, hook or uppercut mitt for either hand, a one-two), taught one at a time, 2.3 s to punch
  shrinking to 1 s, its hand = 1 point, its punch too = 2, the closed (turned-away) mitt = the coach's "no", -2; a minute;
  **Thesi** (the sandbag): 30 s, Wii's punch table (a hook or an uppercut 1.5x) times how hard, punches in a row up to
  x2, the bag a pendulum, flying off at the whistle. Medals bronze to platinum (`Drill.MedalScores`), each drill's best
  in `BoxingProgress` "b3" ("b2" still loads). Views: `TrainingView` (balls, mitts, bag; art/boxing/boxing.py's new
  `Mitt`, `Ball_PingPong/Tennis/Baseball/Golf/Bowling` in Boxing.fbx, the old `Bag`), dodging and the mitts from a
  three-quarter camera behind the right shoulder (`BoxingGame.DrillCamera`: straight behind, the hero's head hid the
  coach), the bag the fight's; HUD `BoxingGame.TrainingHud.cs` (score card, clock, lives / streak / combo, a figure over
  each open mitt for the first calls, results with a medal and a best, the map's drills panel), pictures in
  `tools/boxing/training_art.py` (badges, medals, a ball, hook and uppercut figures; art.py adds them), sounds `box_throw`,
  `box_ball_*`, `box_mitt`, `box_mitt_perfect`, `box_mitt_no`, `box_bag`, `box_bag_chain`, `box_bag_fly`, `box_level`
  (sfx.py `training`). Keys: ← → lean, ↓ duck, J K straights, U I hooks, N M uppercuts, OK the open mitt / the bag.
  PerfLab `drill=0|1|2` (+ `autoplay=1`): that drill by itself, nothing saved. Balance (`TrainingTests.Drills_ByPlayer`,
  `TrainingSim`, 6 seeds, mean score (medal)): dodging perfect 65 (platinum), good 64 (P), careful child 48 (gold), child
  14 (bronze), struggling 5, masher and still 0; mitts 161 (P), 111 (G), 77 (silver), 42 (B), 14, masher 57 (S), still 0;
  sandbag 2857 (P), 1949 (G), 1197 (S), child 1243 (S), 693 (B), masher 2191 (G). Tests: EditMode
  `MoveIt.Games.Boxing.Tests` 48/48 in Unity (`TrainingTests` 12, a b3 progress test); quick runner as above plus
  `$B/Scripts/{Drill,DodgeDrill,MittsDrill,BagDrill}.cs` (filter `Training`); PlayMode `BoxingGameTests` 5/5 (new
  `Training_TheThreeDrills_FromTheMap_ToTheirResults`: the game playing each drill, `training_*.png`;
  `Training_TheSandbag_TheScriptedBoxersPunchesThroughTheCamera`: 15-17 punches of `fake_sender --script box`, each landed).
  **On the box** (2026-12-08 ~11:30, `builds/android/Tundu.apk`; the one before is
  `builds/android/Tundu-2026-12-07-boxing-polish.apk`): each drill playing itself 30.0 fps (0-1 % late, main 8.5-10 ms,
  render 5.2-5.7 ms, 45-48 °C), no errors; a live drill through fake_sender over Wi-Fi not checked (its packets didn't
  arrive). **Not yet**: the user's and a child's play test (does a lean read in time against the quicker levels, the mitts'
  hand-and-punch reading with a real camera, the three-quarter view on the TV, the bag's flight), the Albanian
  (`BoxingStrings.Training.cs`: all of it), the trainings' own music (Wii has three tunes; "Champion's Corner" plays).
  **Each glove the player's hand, an opponent that boxes, less is more (2026-12-12, the user: "make the box hands move
  independently like in the wii game, the ai more behaving like ai and not quick time events, but rather boxing like in
  the wii game, where you move the hands to try and find openings. reduce overall sloppiness and ai wordings, effects.
  less is more")**. Wii's computer boxer traced from the disc first (**docs/wii-boxing.md "The computer boxer and the two
  gloves, traced"**: it writes the same input record as a player's controllers; a mode a frame, a row of personality
  bytes (its wait 0.5-1.5 s, its power, its hand, its slips); it watches the player's body and punch, lines up and
  throws; it never chooses a guard: its gloves rest in front of it and a punch into a glove is the block; each controller
  is one glove). **The hero's gloves** (`HeroPose.LeftGlove` / `RightGlove`, metres against the shoulders' middle): each
  the player's own hand (`BoutMoves`: the median of three of the wrist carried on along the arm like `Body.HandPoint`, an
  unsure wrist holds it), drawn there on the camera's clock (`BoxingGame._hands`, `HandInterpolator` 1 / 4 / 2, margin
  0.5), the face's zone mapped onto the chibi's face (`BoxerView.FollowHero(b, left, right, ...)`; the hero's gloves 1.2x);
  a punch carries its glove out toward the opponent along its way and back (`BoxerView.Thrust`). **Blocks are physical,
  both ways**: a hero glove in the face's zone (-0.11 .. 0.45 m, `HeroPose.FaceLow`...) on the side a punch comes down
  (`PlannedAttack.Hand`), or in the body's zone (down to -0.46 m) on its side, blocks it (`HeroPose.Guards`); an uppercut
  comes up between the gloves, power punches go through; a punching glove guards nothing for 0.4 s
  (`HeroPose.LeftOut`, `BoutMoves.OutSeconds`; a quick raise read as an uppercut with the arm folding doesn't count,
  `RaiseFold`). The opponent has two gloves (`Bout.HoldOf(side)`, `GloveAt` Down / Face / Body; `Bout.Guard` is now
  derived, `Guard.Mixed` new): the hero's punch down a side (`BoutPunch.Side`: where the fist was heading,
  `BoutMoves.SideOf`) is blocked by its glove there; an uppercut by a glove held low; the glove it punches with is out
  (`Bout.GloveOut`). **The opponent** (`Bout.Brain.cs` rewritten in its middle): sees the hero's gloves through its
  reaction time, throws into the zone they leave open (`Decide`: each move down each side weighted by `Opening(guarded)`,
  an uppercut against gloves held high, a hook at a lean), sooner when it sees one, sooner still when no glove is up;
  puts the glove on that side where a punch is coming (`SeesPunch`, by `DefendSkill`) or slips; its gloves drift to where
  it was hit (`PreferredHold`, one glove at a time: `Restance`); its stance from the profile (Rina both up, Magneta both
  low, Beni mostly down); the shadow guards the zone hit most. **Wii's counter**: its punch landing while a hero glove is
  out counts 1.3x (`Bout.TradeHit`); a hero punch into its glove invites its counter into the side that punched.
  **Shorter wind-ups**: `Tell` 0.8 .. 0.45 s, jab 0.58 .. 0.32, power punches 1.3 .. 0.9, `AttackGap` 2.2 .. 0.95 s.
  **Less is more**: the fight shows the names, the health, the round and its clock, the super's gauge (its word and
  "raise both arms" line gone), the count, "NGRIHU!" with the punch figure and its bar, the result's word; gone: every
  popup (block, dodge, counter, the cover broken, dizzy, combos), the guard tips, "BOKS!", "RRËZIM!", "Pushim", the power
  punches' names, the super's call, the stagger's gold gauge, the red flash, the dodge's speed lines, the glint at the end
  of every tell, the comic words on ordinary punches (`BoxingFx.Tap`: a few sparks), the camera's kicks, the duplicate
  "KO!" burst; kept: hit-stops, the dodge's and the knockdowns' slow motion, the bursts on knockdowns and the super, the
  crowd. The map lost its subtitle, the fight card's tip and the places' lines; the intro its lines and the champion's
  call; the results one stat line; the drills their "+1 / -1", lives and streak calls (the mitts' judgements stay). **The
  fight's camera** higher (0.4, 3.1, -2.85) looking at (0.02, 0.95, 0.6), 45 degrees: the opponent's belly-high gloves
  were behind the see-through hero's head (placed by numbers). Keys: ↑ both gloves up, ↓ a duck with the gloves low,
  else loose at the belly. The pose model: **full** (`BoxGraphics` "Boxing", was "auto"). `fake_sender --script box`
  adds a glove lowered over the belly while the other jabs, each side (`low_guard_jab`). Balance (`Balance_ByDifficulty`,
  `BoutSim` rewritten: simulated players hold a stance with two gloves moving at a hand's speed, bring the glove on the
  punch's side into its zone or dodge, punch into open zones, their punching glove out; the camera's lag and glove
  glitches; wins of 6 at the first / middle / last fight): Easy perfect, good, careful child, child, masher 6 6 6,
  struggling 6 6 4; Medium perfect, good, careful child 6 6 6, child 6 6 1, struggling 6 2 0, masher 6 6 1; Hard perfect
  6 6 6, good 6 6 5, careful child 6 5 1, child 6 0 0, struggling 6 0 0, masher 6 1 0; a turtle and standing still never
  win; fights 0.4-2.8 minutes (a child loses more of the late fights than before: Medium's last 1 of 6, was 3). Tests:
  quick runner 52 (`TheHerosGloves_EachGuardsItsOwnSide_APunchingGloveGuardsNothing`, `ItsGloves_GuardTheirSide_TheOneItPunchesWithIsOut`,
  `ItThrowsIntoTheZoneTheGlovesLeaveOpen` (Magneta on Hard: 40 into the open zones, 10 into gloves),
  `ItsGlove_GoesWhereThePunchesCome`, `TheGloves_FollowEachHand_OnTheirOwn_TheModelsGlitchesDontMoveThem`,
  `APunch_GoesDownTheSideItsGloveHeadsFor_AndItsGloveIsOut`), Unity EditMode `MoveIt.Games.Boxing.Tests` 54/54, PlayMode
  `BoxingGameTests` 5/5 (the scripted boxer: 37 punches read, both one-glove-low guards seen, the hero's drawn gloves with
  the low one lower in 432 of 472 held frames; `boxing_glove_low.png`). **On the box** (2026-12-12 ~19:50, `builds/android/Tundu.apk`;
  the one before is `builds/android/Tundu-2026-12-12-before-boxing-hands.apk`), under the app's own heat policy: each
  stage's champion fighting by itself with the NPU loaded like one tracked person 29.9-30.0 fps (0-0.5 % late), with full
  main 12.1-12.2 ms, render 7.5-7.9, NPU 18.9-19.6 ms, 30 poses/s, 0 skipped (lite: main 10.8-11.1, render 6.5-6.8, NPU
  12.8-13.1): main + render ~20 ms, at the heat budget's edge like the duel's; 8 minutes of live fights with
  `fake_sender --script box` over Wi-Fi 30.0 fps (0-0.3 % late, main 8.6-10.8 ms, render 5.3-7.1), 64-66 °C flat, no
  errors; the scripted boxer beat Rina and Leka on Easy (the box's saved climb has them won now). The TV's screenshots:
  the opponent's guard shows above the see-through hero; the knockout said "KO!" and "NOKAUT!" (the burst removed after,
  in this build).
  **Not yet**: the user's and a child's play test (above all: do the gloves feel like their hands at TV distance, is the
  face's zone right (a guard at the chin counts, the chest doesn't), the higher camera, the shorter wind-ups for a child,
  whether the opponent's openings read at TV distance), the Albanian that changed: `FinalRound` "RAUNDI I FUNDIT",
  `MenuHint` "↑ ↓ ← →  ·  OK: boks!", `KeyboardHelp` "J K grushta · U aperkat · B në bark · ↑ dorezat lart · ← → anoju ·
  ↓ ulu · S super", `TrainingLine` "Me trajnerin" (was "... si te Wii": Nintendo's name out of the UI), `DrillLine` "Shmangu
  topave. Tre goditje: mbaron." / "Godit dorashkën e hapur." / "Godit thesin: 30 sekonda."; the remaining strings
  (`BoxingStrings`, `BoxingStrings.Training.cs`) are the screens' whole text now.
  **The gloves read Wii's way, the opponent in focus (2026-12-14, the user: "the boxing game is not working correctly ...
  cleaner, simpler and less is more design, while giving focus to the enemy movements ... the boxing hands to be tracked
  better, following the logic how the wii game does the boxing game, this is the big issue ... the combat feel very smooth
  like in the wii game")**; details in docs/wii-boxing.md "The gloves read Wii's way". Seen first in the PlayMode
  screenshots: from the old fight camera (3.1 m up, 2.35 m behind) the hero's gloves were small, over the opponent's belly,
  in the same red as most opponents' gloves (four red gloves in a heap; the opponent 37 % of the screen's height). Measured
  on the box's routine recording against the heavy teacher (**`tools/motion/box_bench/GloveBench.cs`**, run with the quick
  runner, header has the command; `teacher_jsonl.py` turns a tracklab teacher .npz into a recording): the 12-12 gloves
  followed the hand closely but moved 9.2 cm (on the chibi) on each of the pose model's glitches (~33 a minute) and flipped
  the guard 65 times a minute. Now: **`GloveTracker`** (engine-free, `GloveTrackerTests` 6): the hand trusted only for
  moves a hand can make (over 0.15 m in a sample waits for four agreeing samples; the way back from a jump that passed is
  never held up), a **hold** per glove (face / body / nothing: raised at once, lowered after three samples, a margin to
  stay) that the rules see (`HeroPose.LeftGlove` = the hold's place, `HeroPose.Guard` both at the face), a punch's way out
  and back ignored; drawn at the trusted hand through the camera-clock interpolator as before. On the recording: held still
  0.34 cm a frame (teacher 0.27, before 0.46), 7.5 cm on glitches (9.2), guard switches 49 a minute (65; the teacher's
  hand 60), missed 1.4 % (1.3), forgiven 6.8 % (0.6), ~33 ms more lag (a rope and snapping to holds cost more: left out).
  **The punch** is Wii's clip from where the glove is (`BoxerView.HeroPunch`): out in `Bout.PunchTravel`, held 0.07 s,
  back in 0.24 s, at the opponent's face, belly or the glove that guards that lane (`BoxerView.AimFor`); the body leans in.
  **The view**: `BoxingGame.FightView(size)`: close behind the see-through hero (1.95 m up, 1.15 m behind it, centred;
  higher, further and wider for a bigger opponent, placed with tools/boxing/shots.py): the opponent 63-75 % of the screen's
  height, its face over the hero's head; the hero 0.78 (was 0.88), fainter
  (`_Alpha` 0.17 on the runtime copy), its gloves at its cheeks (`BoxerView.HandOnChibi`), big at the bottom, in its
  corner's blue (`BoxingLooks.Gloves[0]`, was red); the referee by the ropes out of the picture while they box
  (`RefereeView.RoundWatch`). **The opponent moves**: a weave, its weight in and out, its gloves circling a little while it
  waits; every action starts from where its glove is (`SetAction`, `_armFrom`: wind-up and strike poses jumped), springs
  between actions (`Spring` in GloveTracker.cs), its guard at the chin and apart (it hid its face), steps into its punches,
  a hit snaps it back on an under-damped spring (`_snap`), a softer flash. **The screen**: a face, a name and one slim
  health bar a side whose lost part trails off, a small clock; the super's gauge gone (the gloves glow when it's ready).
  Tests: quick runner 58 (the 52 + `GloveTrackerTests` 6; the balance unchanged: the simulated players set their gloves
  directly), PlayMode `BoxingGameTests` 5/5 (twice, in Unity from the command line; ShootBlock was open in the editor).
  **On the box** (2026-12-14, `builds/android/Tundu.apk`; the one before is
  `builds/android/Tundu-2026-12-14-before-wii-gloves.apk`; `unity/captures/boxing-wii-20261214`: `boxrun.sh` each stage's
  champion by itself, `live.sh` a live fight with `fake_sender --script box` over Wi-Fi): on a quiet box every stage 30.0
  fps (0-0.3 % late, main 11.0-12.6 ms, render 6.6-8.3, 71-72 °C: as the 12-12 build; a first run while Google Play
  Services compiled after the install, dex2oat at load 8-9, gave 24-29 fps: void); live, 92 punches
  read in 96 s, a knockdown and its count, no errors; the TV's screenshots show the view as designed. **Not yet**: the
  user's and a child's play test (above all: do the gloves feel like theirs now, is a guard held as it should be, the
  close camera and the hero's faint outline on the TV, the opponent's moves), a loss's results shot against a big opponent (the camera behind its back: as before), the measuring bot never punching
  Jeti (it defends his sweeps all round).
- **Boks! (game 14, 2026-12-14: the core system; 2026-12-16 the punch's feel; 2026-12-17 night Wii's look as a baseline; 2026-12-25 THE FULL GAME: a ladder of twelve, two people, a look of its own, just below).** The user: "i need a box game that matches the mechanics of
  the wii sports boxing game ... start by ignoring all the work in superboks ... the very basic bare bones game and work only
  on physics and mechanics. no other graphics". Superboks! is untouched and nothing of it is used.
  **THE FULL GAME (2026-12-25**, the user: "i want to make the new box game into a full game. what i like about it is everything. the mechanics physics and the character setup ... update only the graphics to match more
  our system, dont make it ai looking ... a boss system where you fight from easiest to hardest x amount of enemies. enemies should not be very unique to each other, should be easy for me to change by hand ... most important here is the
  multiplayer and it should be very performant"). **Read this first**; what follows it is the core's history: rules, reader, computer and feel are still as it says, its Wii look (art/ring's boxers and hall, `RingShine`, `RingHall`)
  is gone (`D:\Backups\boks-wii-look-2026-12-25`; `art/ring/common.py` stays, other games' art uses it). docs/wii-boxing.md "The full game".
  (1) **The ladder**: twelve, weakest first, four in each of three places, the last of each four a boss with a belt: the club (Arta, Beni, Mira, Dritan), by the sea (Sara, Genti, Lori, Goni), the big night (Elira, Toni, Kampioni, Mbreti).
  **One line each in `RingRoster.Opponents`** (how good, their guards), three stars each (won, a knockout, never down), saved as `ring.progress` ("r1", `RingProgress`); whoever one keeps losing to gets quietly easier. Simulated bouts
  for the whole ladder: good 14, careful child 22, child 41.
  (2) **Two people** (↑ ↓ on the title, never because two are seen): each behind their own see-through boxer in their half; whoever is behind in the series is helped 7 % a bout (`RingSeries`); one steps away = it waits.
  Two persons' punches have a few numbers of their own (`RingRules`, People): two alike box 3-4 minutes. Against the computer nothing changed.
  (3) **The boxers are the user's to change by hand: `art/boks/boxers.blend`** (`art/boks/README.md`; the text *Export to Tundu* in it): one body, other hair and colours; a glove's colour is also their health bar's. In the game three meshes
  moved by bone matrices in the shader (`RingFigure`, no skinning), lit by a small picture of a ball taken from the place, the shadow a plain shape laid flat.
  (4) **The places** are code (`art/boks/places.py`, `scenes.py`), all light baked (`run.sh bake sea|club|night`, a minute each, one at a time): one picture for the big flat things, the corners' colours for the rest. The screen's sheet
  `tools/boks/hud.py --write`, the faces `tools/boks/faces.py`, the songs `tools/music/ring_songs.py`. A small white person teaches the first bouts (`RingLessons`), no words.
  (5) **Speed**: at import a place is cut into what a camera sees or doesn't (`RingArtImport`: middle, ahead, behind, left, right) with small corners; the screen 0.7, two halves 0.6, four samples an edge (`msaa=1|2|4`); a split bout that can't keep
  60 runs at an even 30 (`RingGame.KeepPace`). PerfLab: `autoplay=1` (up the ladder by itself), `opponent=0-11`, `mode=versus`.
  **Checked** (2026-12-25): `unity/captures/boks/rules.sh` (117, a minute, side by side), EditMode Ring + motion + Common 175, PlayMode `RingGameTests` 5, `RingLadderPlayTests` 2 (wins, belts, a loss, the end; two people through the camera: `fake_sender --script box_duo --alternate`,
  every punch by their own boxer), `RingPicturesTests` 2 (every screen into `unity/captures/boks/shots`: look at them after any change of looks); from the command line `unity/captures/boks/unity.sh scene|play [filter]|edit|apk`; in MuMu (`mumu.sh <apk>`) one, two people and
  the last boss without an error. **Not on the TV box yet**: `builds/android/Tundu-boks-1.apk` (the main folder of 2026-12-25 11:18, every game as it was there) waits for the user's yes; then `unity/captures/boks/box.sh` (5 minutes: one person, two, two with fewer samples an edge); if two halves don't hold 60, first `msaa=2`, then the crowds' triangles (night: 12-14 k a side).
  **Not yet**: the user's look and play test (the look, two real people side by side, is the help for the weaker one right), a child, the Albanian: the tile "Dorezat janë duart e tua: mund të dymbëdhjetë, ose boksoni dy veta", on the screen "Rrëzim!", "Fitove!", "Humbe", "Barazim", "Kampion!",
  "Fitoi e kuqja!", "Fitoi e kaltra!", "Raundi i fundit"; the names of the twelve and of the songs ("Rruga për te Brezi", "Fitove!", "Brezi"). Made in the worktree `D:\Projects\moveit-boks` (branch `boks-full`, nothing committed), copied back; what it replaced: `D:\Backups\moveit-before-boks-2026-12-25`.
  **The core's history**: built from assumptions
  (12-14: "this doesnt behave at all like the wii game"), then on Wii Sports run in Dolphin (12-15, reviewed the same day),
  then with the person's gloves as free hands (12-15 evening, after "it isnt working at all ... the hands are too linked to
  the arms, they should be freeform"), then for the fun of it (12-15 night, after "this feels much better. but there is still a
  ton of work ahead ... match the movements ... more fun and more responsive"). **docs/wii-boxing.md is the reference**:
  "Review and re-study" (Wii's rules, each confirmed / wrong / unknown), "The free gloves", "What makes it fun: hits,
  turns, openings", **"The punch's feel"** (Wii's effects and sounds, measured, and ours) **"Six punches, read as they're
  thrown"**, "Swings by their two ends, one punch once, and the King" and **"A punch as hard as it's thrown, and none lost"**
  (2026-12-17, the last three sections). Backups: `D:\Backups\boks-before-{review,free-hands,core-feel}-2026-12-15`,
  `boks-before-moves-2026-12-17`; in git since 934daf0.
  Code `Assets/Games/Ring` (namespace and assemblies `MoveIt.Games.Ring`, scene `Games/Ring/Ring.unity` by
  `Editor/RingSceneBuilder.cs`; home tile "Boks!"; `BoxGraphics` "Ring": 60 fps, the full pose model).
  **The person** (`RingReader`, engine-free; tuned on a recording of the user boxing while the TV prompted each move,
  `motion-service-py/sessions/clips/boks-20261215`): each glove is its hand all the time (110 ms behind it); a punch is the
  hand rushing at the other boxer, seen by samples the pose model is sure of (the idle hand hidden behind the turned body
  jumped in unsure ones: most of the false punches); **six punches** (2026-12-17, after "the swings are not registering,
  everything looks like punch to the face"): straight, swing, uppercut, each at the head or the body, told as it's first seen and
  again with every picture for the first 0.65 of its way (`PunchShape`, `RingReader.Now`, `RingFight.Press`; the glove bends to
  it): how far round by how far out the hand just was (0.42 .. 0.74 torso lengths, a swing from 0.64; straights bend a little
  too), an uppercut from under the belly or shooting up near the middle, as high as the hand goes. A big step it's sure of is a
  fast swing, not a mistake (it crosses a torso length between two pictures), and a swing or an uppercut is also told by its two
  ends, surely out and then surely across, whatever a blurred picture between shows (`CameThrough`). **How hard** (2026-12-17 evening,
  after "some movements not being translated that well into punches"): the hand's own speed on a scale for each kind (`Force`;
  before, its quickest ever: after one hard punch all were full ones). **A doubtful one is a light punch** (`Strike`: at most 0.22 until
  the hand has gone 0.5 torso lengths): up from a hand held across the middle, while the body moves, slow ones, jabs in the depth only;
  nothing: a hand sliding home, both hands brought up, the idle hand swinging low, a depth that flips there and back. An uppercut
  from the hips that goes ahead more than up becomes a straight on its way (`GoesAhead`: hands hanging between punches). **A read
  punch always answers**: held through the 0.13 s of being hit (`Glove.Held`), a glove in the air while nobody boxes (`Glove.Air`).
  `ring-punches.txt` beside the game's saves on the box lists, with the bout's seconds, every punch read, where the hand went next, what
  came of it, and the rushes that were none with the reason (`RingLog`, text only), and since the user's yes of 2026-12-17 (numbers only,
  no picture) **`ring-poses/`** keeps the joints of the newest 12 bouts (`RingPoses`: only where a file `ring-poses.on` lies beside the saves:
  never on a family's box). **When the user says something wasn't read: `unity/captures/ring-20261217/moves/pull.sh`** fetches both and
  plays each bout through the reader (`RING_SET=Field=value,...` tries numbers on that very bout). The body is theirs too: the lean,
  a real **duck** (`FighterInput.Down`: punches at the face go over it), the shoulders' turn (drawn). The camera losing them:
  the gloves stay for 0.8 s, then the bout waits (also before anyone steps in).
  **The bout** (`RingRules` every number, `RingFighter`, `RingFight`; 60 Hz, gloves in 8 sub-steps): Wii's damage by kind, the lone
  straight's half and the other hand's full one right after a landed punch, the weaker hand, stagger, knockdowns, the count,
  rounds, judges. A person's punches fly the way they're thrown (`FreeAt`: a swing out beside the head or the ribs and in, an
  uppercut from below under the chin or into the belly) over 60 % of the 1.2 m between the boxers, and go on past what they hit
  (`Glove.Follow`: across, up). **A hit throws the body** (`Knock`: Wii's, measured: head, body,
  gloves, along the punch; knocked gloves stop nothing) and **time slows as Wii's does**: a big hit to half speed for half a
  second, a counter to 5 %, a knockdown to 10 % (`RingFight.TimeScale`, at most one in 3 s); the person's own gloves and body
  never slow. A hit on the person kicks the view.
  **The feel** (2026-12-16, the user: "create the basic effects that make the game feel fun: the gloves, impact, effects ...
  whatever you can find what the wii game used to increase the punch feel. no hard focus on graphics yet"): Wii's effect file read,
  every kind of punch photographed frame by frame in Dolphin, its sounds measured, then ours at the same counts and times
  (`RingFeel` the numbers, `RingFx` all effects as two meshes made anew each frame, `RingBoxer` the boxers as drawn, `RingShapes`
  the glove, `RingSounds`): real gloves pointing along the forearm, drawn out as they fly and flattened on what they hit, a wisp
  behind each; a hit = a star burst in the hit boxer's colour (a counter's gold), streaks, sparks, sweat, gone in ~8 frames but
  hanging in the air while time is slowed; the head turns away and the face winces, **his gloves are knocked apart**
  (`Fighter.GlovesApart`: also an opening); a block = a green ring; being hit = orange lines in from the screen's edges, your
  boxer solid for a moment, the view rolling over; stars round a rocked head, ghosts of a dodge, dust and a thud on the mat, what
  a hit took white on the gauge. Sounds `ring_*` from `tools/music/ring_sfx.py` (a swish with every punch, slap / thump / boom by
  size, a dry block, everything lower in a slow moment, a crowd that reacts), no music.
  **The computer** (`RingCpu`, `RingRoster`): Wii's moods, sway, tells and five rows by skill (`CpuStyle.At`), and ours on top:
  **guards with a hole each** (`GuardShape`: before the face = hook or body; at the cheeks = straight or body; low = the face;
  an uppercut through all), Arta low, Dritan front, Mira cheeks, Genti, Lori and Kampioni changing; **turns**: yours while it
  sways; hit 2-4 times in a row it closes up (only an uppercut gets in), then, or when its mood takes it, it's its turn (1-3
  told punches; light hits don't stop it, a big one or a counter does); blocked or dodged, it stands wide open for 0.7-1.1 s.
  **The seventh, "Mbreti"** (`RingRoster.King`, 2026-12-17, the user: "make a very difficult npc"): he looks at you, 0.17 s late
  (`CpuStyle.Reads`, `Seeks`, `Learns`, ...; 0 for the others): a hand drawn out wide finds his gloves there or his head ducked, his
  guard follows what you throw most and where you just hit, he punches where your gloves aren't, with the other glove up. Fooled by
  a wide draw and a straight. Simulated wins of 24: perfect 24, good 0, the others 0. **The remote's ← → choose the opponent**
  (remembered: `ring.opponent`).
  Keys: ← → lean, ↓ duck, C gloves at the chest, G the belly, B the waist, F J the left's / right's punch, R U their hook (from
  the waist a body punch and an uppercut), Shift light, OK a right straight, 1-7 the opponent, P plays itself, H the debug text
  (PerfLab `autoplay=1`, `opponent=0-6`, `hud=full`). The log says each punch read (`[Ring] R Hook 0.52 from .. at ..`).
  **On the recording** (its 79 punches labelled by kind and height) 77 read, 74 as their kind, 71 at their height, 13 extra ones, mostly
  light (strengths p10 / p50 / p90 of all: 0.22 / 0.51 / 0.9); lite 58 and 32: keep the full model. It was prompted one move at a time:
  `moves/Free.cs` simulates fighting freely. **Balance** (`RingCpuTests.ThePeoplesFights_AgainstTheLadder`, simulated people, wins of 6
  against the six and Mbreti; a person's punches 0.55 of Wii's health, `Tough` 0.8 .. 2.7, Mbreti 2.8): perfect 6 everywhere (0.7-2.7 min), good
  6 6 6 6 6 6 1 (1.6-3.7 min), careful child 6 6 6 5 0 0 0, child 6 6 1 0 0 0 0, masher 6 6 6 6 4 0 0, turtle and still 0. Since 2026-12-21 (shorter
  flights, 24 fights each, which the test runs now): perfect 24 24 24 24 24 24 24, good 24 24 24 24 23 21 0, careful child 24 24 24 20 4 0 0, child 24 24 1 0 0 0 0, masher 24 24 24 24 9 3 0, turtle and still 0.
  **Tests**: quick runner 102 (`R=unity/MoveItGames/Assets/Games/Ring; M=unity/MoveItGames/Assets/MoveSDK/Runtime;
  tools/logic-tests/quick/run.sh -- $R/Scripts/Ring{Rules,Fighter,Fight,Cpu,Roster,Reader}.cs
  $M/{HandInterpolator,OneEuroFilter,Body,Joint,JointTimeline}.cs $R/Tests/Editor/Ring{Fight,FreeHands,Cpu,Reader}Tests.cs`;
  `RingFeelTests` needs Unity), Unity EditMode Ring + motion 146/146, PlayMode `RingGameTests` 4/4 (port 5041; `ring_*.png`;
  muted; `TheFeel_OfEveryHit_PictureByPicture` writes twelve kinds of hit and a dodge, a sixtieth of a second a picture, into
  `unity/captures/ring_feel`: `feel.sh` runs it alone, `strip.py <name>` makes a sheet). Work tools in `unity/captures/ring-20261215` (gitignored):
  `bench.sh` replays the recording through the reader and whole bouts (`RING_SET=Field=value,...`, `RING_FPS=60`), `why.sh` where
  a bout's time and punches go, `kinds.sh` + `kinds2.py` the kinds read, `lag.py` the glove's delay, `pair.py` the game beside
  the camera's frames; in `ring-20261217`: `read.sh` scores the reader against the labels (`truth2.txt`; `RING_SET=Field=value,...`),
  `stress.sh` the recording made faster, wider and blurred, `king.sh` the King against simulated people (`RING_SET=` his numbers),
  `kingrec.sh` opponents against the recorded punches, `fake.sh` the punches read while the hand hardly moved (three recordings), `frames.py` the camera's frames, `kinds_sheet.py` the
  six punches side by side, `moves/` (`run.sh <Test> <file.cs>`: `FreeIt` the simulated fight, `SpeedIt` the strengths, `RefIt` every refusal beside
  the heavy model's hand, `UpIt` uppercuts against straights, `BoutIt` a pose log; `runold.sh` the reader before; `build4.sh` tests and APK), `rec2/` the TV prompts for a second recording with all six. **Dolphin**: `D:\Tools\dolphin\Dolphin-x64` (keep its sound off), study scripts
  `D:\WiiStudy\scripts4` (`rig.py` scripts both boxers with no keys, saved state 1 = round 1; `react.py` a hit's body, `slow.py`
  the slow moments, `breff.py` the effect file, `fxshots.py` every frame of a punch, `sounds.py` + `soundlook.py` its sounds).
  **On the box** (2026-12-17 17:35 box time, `builds/android/Tundu.apk`: strengths, held and doubtful punches, the pose log switched on
  there; the recording sent over Wi-Fi, loaded like two people: 51-56 fps, 88 punches read, the AI 30 a second, no errors; by itself against Mbreti 54-58 fps, 60-66 °C; before it
  `Tundu-2026-12-17-before-boks-moves.apk` (the King's build), before that `Tundu-2026-12-17-before-boks-king.apk`; the numbers here are the six punches' build's, before that `builds/android/Tundu-2026-12-17-before-boks-kinds.apk`, before the effects `Tundu-2026-12-16-before-boks-effects.apk`; `box.sh`
  sends the recording over Wi-Fi, `boxfx.sh` films it boxing by itself): 55-58 fps with the recording and the NPU loaded like two
  people (main 12 ms, render 8.4, GPU 12.4; 52-53 while a screenshot is taken), the AI 30 poses a second, 88 punches read (60
  straights, 11 swings, 9 uppercuts, 8 at the belly: most of the recording is prompted straights), no errors, 63 °C. URP's full Lit took ~9 ms for the floor alone: simple materials; the game holds
  its 60 itself (`RingGame.KeepPace`: BoxGraphics went down to 30 for 20 s after a rough two seconds), 30 with nobody there. Twice
  the frames is over the heat budget once it has art: measure again then.
  **The look (2026-12-17 night**, the user: "lets on the graphics on the box game. i dont want to take anything at all from superboks.
  i want to first build from the wii games box. mimic their graphics, then on another session we will adapt to my style ... heavily
  stylized, not heavy on the box, not ai like, less is more design, no useless texts. study the wii game very closely"): **docs/wii-boxing.md
  "How it looks"** has the study (its models, textures and light files parsed: `D:\WiiStudy\scripts7` `brres.py`, `geo.py`; every
  moment photographed in Dolphin with the camera read from memory: `cams.py`, `where.py`, `down.py`, `win.py`, pictures in
  `D:\WiiStudy\dolphin\look`). Wii's secret: no lights, one small picture of a ball read by the surface's way to the eye (the arena's
  lamps mirrored in it), the hall's light painted, a long lens low behind the see-through you, almost nothing on the screen. Ours,
  all as code, nothing of Nintendo's: `art/ring` (Blender headless, `art/ring/run.sh --boxers --arena --portraits --preview --export`,
  ~10 s; previews worked out with the game's own sums in `art/ring/previews`): eight boxers of our own (you, Arta, Dritan, Mira,
  Genti, Lori, Kampioni, Mbreti with a crown), Mii-like build (a big head, a cone body, flared shorts, big shoes, no arms, gloves
  nearly the head's size), the ring with our name on the canvas and pads, four ropes, a dark hall, its people (cones with painted
  faces, half as big again, few, darker each row, hopping as the crowd gets worked up), lamps and screens; `tools/ring`: `light.py`
  (the light ball, `ring_light.png`), `faces.py` (four faces each: looking, blinking, hurt, glad; the crowd's), `hud.py` (the sheet
  `ring_ui.png` and `Scripts/RingSheet.cs`: names, scoreboard with lamp digits, health pies, fire words `Boks!` `Rrëzim!` 1-10
  `K.O.`, `FITOVE!` `HUMBE` `BARAZIM`, VS, in Inter (OFL, from Blender's folder)). In Unity: `RingStage` (the rules box 1.2 m apart
  with fist-sized heads; drawn at Wii's 1.98 m and sizes, the way between them 1.65 longer, nothing of the rules changed),
  `RingBoxer` (pieces placed from the rules, legs that step, faces, the see-through you via a depth pass, posed for the pictures
  round the bout), `RingLooks`, `RingArena`, `RingHud` (one `HudBatch` draw), shaders `Tundu/RingShine`, `Tundu/RingHall`,
  `Tundu/RingDepth` (`Tundu/RingToy`, `RingShapes` and the primitives' materials are gone). Shots: before each bout the two side by
  side in VS (2.7 s; OK skips; `RingGame.Intro`, tests turn it off), the bout through Wii's camera (2.35 m behind, 1.3 m up, 30
  degrees), rising over whoever's down as the count goes, the winner from low under the lamps with the result on a band, then the
  next opponent with ‹ › and two gloves knocking (two punches). The health shows only as a pie beside a boxer just hit. The skeleton
  mirror only with H. Effects re-scaled to the drawn sizes; the burst now many thin rays with a clear middle, the trails streaky.
  Tests: `RingGameTests.TheLook_EveryPicture` (every opponent, VS, falls and counts both ways, K.O., won, lost: `ring_look_*.png`;
  `unity/captures/ring-look`: `scene.sh`, `look.sh [test]`, `prof.sh [install]`, `heat.sh`, `box.sh`), Ring + motion EditMode 146/146,
  PlayMode 6/6. **On the box** (2026-12-17 ~23:45 box time, `builds/android/Tundu.apk`; the one before is
  `Tundu-2026-12-17-before-boks-graphics.apk`): playing itself with the NPU loaded like two people 52-57 fps (main ~11.3 ms, render
  ~8.5, the GPU ~30 % busy at 600 MHz: the art costs the GPU what the grey prototype did), 10 minutes under the app's heat policy
  settling at 70.6 °C with the clocks never trimmed, no errors; at the screen's full resolution 52 fps (0.8 is worse: 48), so 0.65
  stays. **Not yet**: the user's look on the TV and their own style (the next session's), a child's.
  **Not yet**: the user's play test of the strengths, of what is read now and of the gloves that always answer (2026-12-17 evening), then
  `moves/pull.sh` and the bout's own pose log: what "unsure" refuses (the commonest refusal in their later bouts), whether the straights
  from the hips now go where they meant, whether hands sliding home flat were punches; a second recording with all six prompted (its own yes needed; nobody
  has recorded swings or uppercuts at the belly, nor straights from a chin guard: simulated only); still the effects' amount and
  loudness, the slow moments' length, the tells with the camera's lag; a child), the Albanian (the tile "Boks!" / "Dorezat
  janë duart e tua: mbaju lart, gjej hapësirën dhe godit", the sheet's words in tools/ring/hud.py).
- **Dueli! (game 15, 2026-12-16: the core system; 2026-12-22 the full game, at this bullet's end).** The user: "ignore all the work done for the sword game, i hate
  it. i want to build a fresh one, and at the moment set up the mechanics and physics and fun of the wii game ... dont work on
  graphics or anything else, we just need first to study the game and build on mechanics and physics and fun. ignore the
  current sword game on tundu completely". Shpata! is untouched and nothing of it is used. **docs/wii-sword.md is the
  reference**: its first sections (the 2026-12-08 disc reading: the computer's database), then **"Running the duel in Dolphin
  (2026-12-16)"** (Resort's Swordplay run in Dolphin, the player's sword scripted frame by frame: the arena, the sword, the
  lunge, hits and pushes, the guard rule, the recoil and counter, rounds) and **"Dueli!: a fresh game"** (what maps to what).
  Code `Assets/Games/Blade` (namespace and assemblies `MoveIt.Games.Blade`, scene `Games/Blade/Blade.unity` by
  `Editor/BladeSceneBuilder.cs`; home tile "Dueli!" after Boks!; `BoxGraphics` "Blade": Boks!'s settings, 60 fps, the full pose
  model). **Wii's, measured or read**: a round platform of radius 5 m over water, the duellists start 4.56 m apart and hover
  ~1.95 m apart (out of reach); a cut carries its duellist in (up to 1.4 m in 0.13 s) and meets the other at the end of its
  lunge; its class by its speed in Wii's measure (the blade's turn, degrees a 60 Hz frame: under 8 light, under 13 medium);
  it pushes the other along the cut by its speed (0.055 m a unit: a medium hit ~0.7 m); **a guard stops a cut whose way
  crosses its blade by more than 40 degrees** (Wii's: within 50 of the cut's turning axis), so a cut gets past a guard only
  along it; a blocked cutter recoils (1 s, open) and a cut into it lands; 45-second rounds, a draw at time-out, first to two, a
  final when tied; the computer from Wii's records (ranks 99, 82, 64, 47, 33, 22: attack rate, the tell, guards, defending,
  counters, feints, combos). **Ours, marked so in the code**: the camera's inputs (below), the tells + 0.18 s for the camera, a
  hit on an open duellist pushes 1.5x, the minimum push 0.3 m, the lunging attacker walks back to the hover gap and a pushed
  duellist walks back in half of its push (Wii's measured 0.4 of 0.76 m), the computer attacks only while the other is free
  (Wii's "while the player is within reach and free"), takes a 0.5 s breather, may drop its wind-up to guard, doesn't circle
  toward the water. **The person** (`BladeReader`, engine-free): **the guard = both hands up and apart, held still, as a sword
  held at both ends: the line between the wrists is the blade** (Wii's B button and its angle); **a cut = a hand (or both
  together) moving fast (3 torso lengths a second, upward 7: raising the sword is no cut) and far (0.5)**, its way the way it
  went, its speed x 2.2 = Wii's measure; both hands moving alike, the arm coming back within 1 s (unless very hard) and the
  pose model's jumps are nothing; a cut passing beside or over the other misses. **Keys** (no camera): G held = guard (↑ level,
  → / ← diagonals, else upright), A D S Q E W = cuts (← → ↓ ↙ ↘ ↑), Shift light, OK a chop, P plays itself, H details, 1-6 the
  opponent, N / OK the next match; PerfLab `autoplay=1`, `opponent=0-5`, `hud=full`. **Balance** (`BladeCpuTests`, simulated
  people with a camera's lag reading tells, guarding across them and cutting along the other's guard; wins of 6 against Ari,
  Bora, Kreshnik, Dafina, Gjergj, Teuta): perfect and good 6 everywhere (0.3-0.9 min), careful child 6 6 6 6 2 2, child 5 6 3 4
  2 0, masher (nonstop, never guards) 6 6 6 6 5 3, turtle and still 0. Diagnostics (Explicit): `BladeWhy` (every event counted
  per match), `BladeTrace` (one match second by second). **Tests**: quick runner 27 (`B=unity/MoveItGames/Assets/Games/Blade;
  M=unity/MoveItGames/Assets/MoveSDK/Runtime; tools/logic-tests/quick/run.sh -- $B/Scripts/Blade{Rules,Duel,Roster,Cpu,Person,Reader}.cs
  $M/{Body,Joint,JointTimeline,HandInterpolator,OneEuroFilter}.cs $B/Tests/Editor/*.cs`), Unity EditMode
  `MoveIt.Games.Blade.Tests` 27/27, PlayMode `BladeGameTests` 2/2 (port 5045: a whole match played by itself, screenshots
  `blade_*.png`; `fake_sender --script blade` through the camera: every guard's line read, the cuts going their ways).
  Dolphin tools: `D:\WiiStudy\scripts5` (`rig_swf.py`, `swf.py`, `rec.py`; Dolphin's saved state 2 = a duel under way; its
  Remote now has the Nunchuk off for Resort: the boxing config is `User/Config/WiimoteNew.boxing.ini`).
  **The hands reworked (2026-12-17, after the user's play test: "the sword more responsive to the movement of the hand; a way
  to tell blocking from attacking by the hands; read the Wii game again for what made it fun"; docs/wii-sword.md "What Wii's
  computer does with the player's sword")**: Wii read and run again first: **its computer watches the player's sword** (a
  guard that follows turns square to the line the player's blade is held in within 6-9 frames; a stance that follows leans
  with it; the strong ones guard again out of a stagger), and a sword held without B stops nothing. Now: **the person's sword
  is their hand every frame** (`BladeReader.PoseAt`: the hilt at the sword hand, the blade along the arm from its shoulder in
  3D, an arm that looks short pointing at the other; Boks!'s gloves' timing; `BladeView.Draw(d, dt, held)`, both fists drawn,
  knocked back 0.35 s when blocked); **two hands up and apart = the guard** (no holding still: it turns with the hands),
  **one hand, or both together on the hilt, swung fast = a cut** (2.6 torso lengths a second, 0.32 far: sooner than 3 / 0.5),
  one hand breaking out of a guard while the other stays = a cut; the computer (`BladeCpu`: `Watch`, `Follow`) reads the
  person's `DuelInput.SwordAngle` / `SwordShown` its reaction late and turns a following guard at `BladeRules.GuardTurnRate`
  480 degrees a second (Wii's `defenseFollowShare` per record: `CpuStyle.GuardFollow`, `StanceFollow`, `StaggerDefense`,
  `TurnShare`); a recoiling duellist may guard again from `StaggerGuardAfter` 0.85 s and still walks back to its spot. Simulated
  people wind up before each cut (`PersonStyle.Aim`: the arm to where the cut starts, which a following guard reads). Balance
  (wins of 12 against the six): perfect 12 everywhere, good 12 12 12 12 10 3, careful child 12 11 5 9 0 0, child 12 7 7 6 1 0,
  masher 12 12 12 12 8 1, turtle and still 0 (harder at the top than before). Tests: quick runner 32 (new: the guard turning
  with the hands, a breakout cut, the sword is the arm; the computer's guard following the sword; the recoil's guard; a held
  sword stops nothing), Unity EditMode 34/34, PlayMode 2/2. On the box (2026-12-17 ~12:15; before:
  `builds/android/Tundu-2026-12-17-before-dueli-hands.apk`): playing itself settling at 60 fps, the scripted player over
  Wi-Fi 46-57 fps with the details overlay on, no errors.
  **Not yet**: the user's play test of the rework (above all: does the sword feel like their hand, is "two hands apart = guard,
  one hand = cut" clear, can they beat a following guard by changing their sword's line), a prompted recording of the user
  duelling to tune the reader on (some wind-ups read as light cuts), the Albanian (`BladeGame`'s few words, the help line "Dy
  duart lart e larg: mbrohu · tunde një dorë (ose të dyja bashkë) shpejt: godit", the tile "Dueli!" / "Mbaje shpatën tërthor
  goditjes, pastaj godit: shtyje kundërshtarin nga platforma").
  **The full game (2026-12-22**, the user: "need to fully develop the new sword game. dont look into the old one at all, instead take
  inspiration from the wii sport game"), **two games since 2026-12-23** ("i want to keep the first 2 games only": Kalaja, the walk to the castle,
  is out). Swordplay watched whole in Dolphin first (docs/wii-sword.md "The whole of Swordplay, watched in Dolphin", "Dueli!, the full game").
  One set of rules, one reading of the hands (`BladeGame` the house, `BladeMode` a game: `BladeMenuMode`, `BladeDuelMode`, `BladeCutMode`):
  **Dueli** (seven opponents one after another: Ari, Bora, Niko, Lea, Tomi, Dea, Maks; Wii's shots: the walk-in, the fall filmed from under the
  floor, the splash, a replay from the side, the winner; the fourth round on a smaller floor, 3.4 m, the red ring breaks off; or two people, the
  screen split) and **Prerja** (Speed Slice: the judge throws things onto two stumps, an arrow, the first right cut has the point, first to ten; 42
  degrees either side counts; things really cut along the swing, `BladeSlicer`; the ladder or two people). Saved as text in `blade.progress`
  (`BladeProgress` "b2", reads "b1"); a lesson the first time only.
  **The sword follows the hand (2026-12-23**, the user after playing it: "the sword isn't responsive enough, the model or the game needs
  improvement to track the hand swings"; docs/wii-sword.md "The sword follows the hand, and a plain look"). Measured on the user's own fast arms
  recorded on the box (31 minutes: seven Boks! bouts, the prompted punches, the routine): the old reader found **70 of 207 strikes**, the new one
  **185** (81 of 92 upward ones), at the swing's fastest moment (eight in ten within -67 .. +43 ms). The rules lost them, not the pose model:
  the free hand made every swing a guard, the drawing back was taken for the cut and the cut for the arm coming home. Now how fast a move must be
  depends on how much of its way lies before it to the chest's middle (`BladeReader.Need`), to and fro is a cut each way, both hands up or down
  together are a guard (`NeedAlike` 9). The price: 23 of 112 draw-backs, 73 of 272 comings home read as (mostly light) cuts. Also: a second quick
  cut waits its turn (`Duellist.Waiting`, `CutWaits` 0.45 s), a person's lunge takes 0.08 s (`PersonLungeSeconds`), the drawn sword whips along a
  cut the moment it's read (`BladeActor.Whip`), Prerja judges another way only once the swing is through and a wrong one waits 1.5 s
  (`PersonCaution`). **Check a change with `tools/motion/blade_bench/score.sh <recordings>`** (10 s; `LIST=1` every strike, `BLADE_SET=Field=value,...`
  tries numbers; the recordings: `unity/captures/sword/real` in the worktree; `record_script.py` makes one from a fake_sender script).
  **The look: plain (2026-12-23**, the user: "i didnt mean for the style to be albanian, just need cute normal production ready models ... keep it
  simple and less ai looking. less is more. also the characters should not be this unique, i have to fix by hand. do mii style characters for
  now"). **The people are the user's to change by hand: `art/blade/people.blend`** (ten people and the sword, one simple body and skeleton, ordinary
  bone names; the text *Export to Tundu* in it writes the game's file; how: `art/blade/README.md`; `people.py` made it once and never writes over it
  without `--again`). Unity takes the file's own material colours into the corners and the faces from `blade_faces.png` (`Editor/BladeArtImport.cs`). Two
  places, as code: the white round platform with a red ring in a calm sea (`arena.py`), a round of pale stone on a lawn (`park.py`), the things to
  cut (`things.py`): `art/blade/run.sh --people|--arena|--park|--things --preview --export`, seconds each. `tools/blade`: `light.py` (the light ball),
  `faces.py`, `sky.py`, `hud.py` (flat colours, one round edge a word -> the sheet and `Scripts/BladeSheet.cs`; the menu's two pictures are taken in
  the game: `BladePicturesTests.Cards`, cropped into `art/blade/portraits/card_*.png`). A person is one skinned mesh (`BladeFigure`), yours pale glass
  with solid hands and sword (`_Glass` in `Tundu/BladeFolk`); effects one dynamic mesh (`BladeFx`), the screen one `HudBatch` (`BladeHud`). Remake the
  scene and its materials with *MoveIt -> Build Blade Scene* (`BladeSceneBuilder`). Don't swap `sharedMesh` on a skinned renderer while it shows (Unity
  stopped drawing it with an error): two renderers, one enabled. **Sounds** `tools/music/blade_sfx.py` (steps on a firm floor, a splash, the sea
  underneath; two loops of soft drums of one length, no tune in a duel), the menu's tune `tools/music/blade_songs.py` (`blade.ogg`). Earlier looks:
  `D:\Backups\dueli-first-look-2026-12-22`, `D:\Backups\dueli-carved-look-2026-12-23` (animals in costume on a drum; the walk's code too).
  **Balance** (simulated people; duel wins of 6 / cutting wins of 24 against the seven): good 6 6 6 6 5 2 2 / 24 24 24 24 22 18 15; careful child 6 5 4 2 0
  0 0 / 24 24 24 17 5 2 1; child 6 4 3 6 0 0 0 / 24 24 14 5 0 0 0; standing still never.
  PerfLab: `game=duel|cut`, `opponent=0-6`, `mode=versus`, `autoplay=1`, `hud=full`. Keys as before, a second person J L K I U O and right Ctrl.
  **Tests**: EditMode `MoveIt.Games.Blade.Tests` (all but `BladeSlicerTests` in the quick runner too), PlayMode `BladeGameTests`, `BladeCameraTests`
  (scripted bodies: `fake_sender --script blade|blade_cuts|blade_duo --alternate`), `BladePicturesTests` (every screen into `unity/captures/blade`).
  Built in the worktree `D:\Projects\moveit-dueli` (branch `dueli-full`), copied back uncommitted; work scripts in its `unity/captures/blade`
  (`rules.sh`, `edit.sh`, `play.sh <Class.Test>`, `scene.sh`, `apk.sh`, `sheet.py`) and `unity/captures/blade-20261222` (`box.sh`, `live.sh`, `heat.sh`:
  they stop if the remote was used in the last 10 minutes, somebody may be playing, and keep the box's log before clearing it).
  **On the box** (2026-12-23, installed with the user's yes; `builds/android/Tundu-dueli-plain.apk`, the one before is `Tundu-dueli-own.apk`;
  docs/hardware.md "Dueli!'s plain look on the box"): both games 56-59.5 fps of 60, a frame's start to the screen 35-41 ms (as the carved look), two
  people 30, a scripted swordsman over Wi-Fi 55-59 with all eight of his cuts read, no errors. Eight minutes of duels one after another: 64 -> 68 °C and no
  longer rising, 57.4-59.5 fps, the CPU's clock never trimmed (the limit is 78 °C). The box's Play Store is switched off
  (`pm enable com.android.vending` brings it back).
  **An open field of cherry trees, nobody falls (2026-12-25**, the user: "fully polish the new sword game. i dont like that at the moment it is in a platform like in the wii game. find another environment
  (not round like and where you fall off) i dont want the game to look like ai at all"; of three finished pictures they chose the cherry garden, then "make it an open field cherry field, something (only in
  concept) you would find in tsushima"). **Read this first**; what the bullet says above about platforms, the fall, the sea, the lawn and the see-through player is history; the hands and the computer are as it says.
  (1) **The rules** (`BladeRules`, `BladeDuel`; docs/wii-sword.md "A field of cherry trees, and nobody falls"): each duellist starts before their own old cherry tree, hits push one back to it (`BackAt` 4.6 m, `TreeAt` 5.35);
  cornered there, **the next clean hit knocks the sword out of the hand: the round is lost** (`Stance.Disarmed`). 45 s a round, two of three; the time up = who gained more ground, nearly even = "Goditja e fundit!" (the next hit decides). No draws.
  Balance (duel wins of 6 against the seven): good 6 6 6 6 6 4 3, careful child 6 6 5 6 0 0 0, child 6 6 4 5 4 0 0, only guarding or standing still 0; the cutting as before.
  (2) **The look** (painted, simple surfaces, rich field; nothing of that game's): `art/blade/field.py` (`run.sh --field --ground --preview behind wide --export`; the light is worked out into the corners, the wind moves them: `Tundu/BladePlace`),
  ~53 000 corners in view, a morning, an afternoon, an evening (`BladeLooks.Days`). **You are solid**, seen over your left shoulder (`BladeShots.Behind`: further out when the two are close, round your side at your tree; it once stood inside a trunk: `BladeShotsTests` tries every place the two may stand, run it after any change there). The people
  (`people.blend`) got new hair, trims and shoes and a painted wooden sword. A hit = one white stroke and petals the way of the cut (`BladeFx.Hit`), no comic stars or speed lines. The screen: two faces on a line between two little trees, a flower a round won,
  cream letters cut by one stroke (`tools/blade/hud.py`). Prerja stands in the same field, on two stumps. Menu tune "Fusha me Lule", the wind instead of the sea.
  (3) A foot is taken along when a lunge is quicker than a step (`BladeFigure.Legs`: legs were drawn out for a few pictures); the wind-up of an upward cut shows its sword beside the body (it was hidden: that is the tell).
  Before it: `D:\Backups\dueli-platform-look-2026-12-25`; the main folder before the copy: `D:\Backups\moveit-main-before-dueli-field`.
  (4) **Tests** (2026-12-25): the quick rules 52, EditMode 57 in Unity, PlayMode all of `BladeGameTests`, `BladeCameraTests`, `BladePicturesTests` in the worktree, work scripts there as before (`play_main.sh` runs tests in the main folder, `to_main.sh` copies back only
  Dueli!'s own files and backs up what was there). Copied back into the main folder the same day; there the home screen, a whole duel and the menu were run again.
  **Not yet**: the TV box (`builds/android/Tundu-dueli-field-1.apk`, the main folder of 2026-12-25, waits for the user's yes; nothing measured: ~53 000 corners a picture is far more than the platform's; the levers are the grass counts in `field.py` `grass()` and the far blossom), the user's play test of the new rules, the swings and the look, a recording of the
  user duelling (the reader is tuned on their boxing: ask first), the sounds by ear (only measured), the Albanian ("Goditja e fundit!", "Fusha me Lule", `tools/blade/hud.py`'s words, the names, the tile's line "Shtyje kundërshtarin te pema e tij dhe rrëzoji shpatën, ose pre nga tregon shigjeta").
- **The delay from a hand to the TV (2026-12-21**, the user: "it doesnt feel responsive at all. are the games not parsing inputs
  correctly, or the model not good enough", then "Build the fixes"; docs/hardware.md under that name). Mostly delay, not misreading. Hand
  to HDMI on the box, both builds measured alike: Boks! 168 -> **113 ms**, Tenis! 163 -> **110**, Vrapo! 154 -> **130**. (1) **The camera's
  fast mode** (640 x 480, ~64 pictures a second, 18 ms old when the AI gets them instead of 45): `CameraModes` lays a changed copy of the
  camera HAL's settings file over the box's own (a bind mount through `su`, gone after a restart, done again when the app starts);
  `CameraTuner` is the automatic exposure there (**with the camera's own it stops sending pictures within seconds**; never ~8 ms),
  `MotionService.watchCamera` wakes it if it stops, `due` picks the freshest picture, at most 36 a second. Too dark, no root or no exposure
  control = the ordinary 1024 x 768 at 30. Ordinary on purpose (`Settings.Camera`): the home screen, Vrapo!, Gara! (heat), Vishu! (its picture). A
  player stands ~13 % further back in the fast mode. PerfLab `camera=1024x768|640x480`, `poserate=`. (2) **Unity's frame pacing off**
  (`BoxBuild`; `TUNDU_PACING=1` = on): a finished frame reaches the HDMI in ~25 ms instead of 50; ~1 frame in 10-20 of Tenis! then stays one
  refresh longer or shorter. (3) Boks!'s punches fly 20-25 % shorter (`RingRules.FreeOut*`; the reader's thresholds were left: earlier meant
  false punches). (4) The camera's brightness no longer sticks at full gain in daylight. Measure with `unity/captures/lag-20261221/ab.sh` +
  `hdmi.py`. **Not yet**: the user's play test; an evening (does the fast mode have light enough, lamps' flicker at 16 ms); a hot room; the
  TV's own delay (its game mode by hand); why 9 % of that morning's poses were missing.
- **The hands drawn ahead (2026-12-21, branch `look-ahead`**, the user on the fixes: "much better. but i feel we can improve even more",
  then "build it, but ... on a new branch so that we can test"; docs/hardware.md "Drawing the hand ahead"). `HandInterpolator.LookAhead`
  (one for all games) for hands with an `AheadUnit` (a torso length in their units): Boks!'s gloves, Dueli!'s sword, Superboks!'s gloves,
  Lunapark!'s hands; not Pikturo!'s brush, Zana!'s wand or the readers. On the user's recordings, the game's own code: a fast move from rest
  123 -> **109** ms late, a moving hand 131 -> **114** (40 ms ahead, the default; 70: 105 / 104), paid in evenness (a step differs from the
  hand's own by 41 -> 67 / 84 %) and a little further past a stop (2 -> 5 / 8 % of a torso). **The remote's up arrow in Boks! and Dueli! goes
  round 0 / 40 / 70 ms** (`HandAhead`, remembered; PerfLab `ahead=`). Python and C# agree to the third decimal: after a change run
  `unity/captures/ahead-20261221/final.sh`. No cost on the box (Boks! 48-53 fps, Dueli! 56-57 at every setting). **Not yet**: the user's choice of 0 / 40 / 70 on the TV, then the branch into main; the
  Albanian "Duart: 40 ms përpara" / "Duart: si më parë".
- **What was still laggy (2026-12-22, branch `look-ahead`**, the user on the hands drawn ahead: "it feels better but a bit laggy";
  docs/hardware.md under that name). Read from their own bout and painting that evening, five causes: (1) the poses came 31 or 47 ms apart by
  turns, 26 a second (`MotionService.due` left a picture for the next one over a 3 ms wait): now ~31 a second and even, 33 instead of 24 in lamp
  light; (2) Android's compositor collected each finished frame a refresh late: `BoxDisplay.java` wakes it 9.5 ms after a refresh (SurfaceFlinger's
  call 1019 through `su`, Android 11 only, on every scene, gone after a restart; PerfLab `collect=1` = as it was); (3) a game at a steady 60 always
  had one more finished frame waiting: **`FramePacer`** (`PaceClock` the engine-free rule, `frame_pace.cpp` Android's own frame times) starts each
  frame as late as it can be, in every game (PerfLab `pace=0`); (4) Boks!, Dueli! and Pikturo! run the CPU at 1.608 GHz (`Power.Quick`); (5) loading
  Pikturo! alone put it at 30 fps for 20 s and more (`BoxGraphics.Struggling`: now half the frames must be late, the first 4 s don't count).
  **A frame's start to the screen: Boks! 54.5 -> 41-42 ms, Dueli! 53.5 -> 33.5, Tenis! 47.8 -> 42.3.** The [Perf] line now says it for every game
  ("start to screen ... ms"): **watch it, not only the fps** (a game that keeps 60 less well shows hands later). **Not yet**: the user's play test.
- **Vishu!'s clothes are real 3D garments (2026-12-23**, user: "update all clothes and accessories in the dressup game. currently the look very ai
  generated and dont fit well. there are also some ai slop indicators. also the performance is terrible"). **Read this first; the next bullet is the history up
  to it**: of the drawn clothes (the atlas, tools/dress's item scripts, Tundu/Outfit, the body mask, `OutfitRig`'s warping, the vanity frame, jewels, cameos,
  charms, cursor trails, the magazine cover's lines) nothing is left; the old files are in `D:\Backups\vishu-2d-2026-12-23` and in git up to bbcd27f.
  (1) **The wardrobe is the user's to change by hand: `art/dress/wardrobe.blend`** (42 items, the doll, her bob; a collection each, ordinary names, the text
  *Export to Tundu*; how: `art/dress/README.md`). The scripts made it once (`tops.py`, `bottoms.py`, `hair.py`, `extras.py`, `doll.py`, tools in `kit.py`; the
  gown and the winter skirt are a real cloth simulation) and never write over it without `--again`. `run.sh --export [items]` bakes what changed (Cycles: the
  light into each item's picture, so the box works out no light: red = the light on the chosen colour, green = the shine, alpha 0 = fixed colours; about 10 s
  an item, three at once) and packs it (`pack.py`: `Art/Wardrobe/<item>.png`, one `wardrobe.bytes`, `wardrobe.json`). Patches lie 16 px apart in the pictures:
  closer, their colours ran into each other at TV distance. `run.sh --rooms` renders the boutique and the stage (`room.py`).
  (2) **They sit on the body by 24 bones** (`OutfitBody.cs` = `ties.py`, compared by `OutfitBodyTests`; after changing either run `reference.py`), worked out from
  the camera's joints once a frame; the graphics chip carries the meshes (`Tundu/Dress`). Real depth sorts everything (z squeezed 0.012): a crown goes round the
  head, turning needs no tricks. The body itself is drawn as depth only for a player (`Tundu/DressBody`, a little further back: `_Behind`), with the shade
  the clothes throw. **What goes over what is one rule each in the vertex shader** (`OutfitRenderer`): a top is tucked into the skirt's waistband (`_Tuck`), a
  skirt stays inside the winter coat and the fairy top's petals (`_Coat`, `_Slim`), hair stays under the sun hat (`_Hat`), hair and wings lie over
  the top, its collar and sleeves from every side (`_Front`: only the depth moves, never the place on the screen), a bag swings 35 degrees at most.
  (3) **The player** (`Tundu/DressPerson`): the camera's picture inside soft shapes round the joints, only where no clothes cover them (a grown-up is wider than
  a child's dress). Exposed for the player's face, not the wall (`MirrorLook.Meter`, eased), half of the room's tint taken out, the colour from a small average
  (the grain is mostly coloured). Tuned on five of the box's recordings; the dim one of 2026-11-01 is the hardest.
  (4) **Plain screens** (`tools/dress/hud_art.py`, `DressGameHud.cs`): paper, one rose, one dark ink, one soft shadow; two strips of round buttons, five actions on
  top; one message a screen in the show; the cover is the title, the photo and the theme. The item buttons show the garments themselves (`WardrobeThumbs`).
  **Tests**: EditMode 31, PlayMode `DressGameTests` 9 (`dress_fabric_*.png`: the four magic fabrics); **`ARealPerson_WearsTheClothes`** plays a recording of a real person into the game (`VISHU_CLIP`, `VISHU_FROM`;
  `dress_real_*.png`): look at those after any change to the fit, the scripted player's proportions hide things. `tools/motion/dress_bench` unchanged: the
  joints shake as little as the body itself (`lookaheadFrames` 2 stays).
  (5) **What stands still in the show is in the room's picture** (`stage_open.png`: the stage, its open curtains, its darker edges, made by hud_art.py from `stage.png`: run it again after
  `run.sh --rooms`), the spotlights are plain shapes behind the player (`StageBeams`), the audience one picture; magic fabrics' stars and glitter are round specks (they were white blocks).
  (6) **The doll is a character of ours (2026-12-24**, user: she should be one of Tundu's main characters): a friendly girl with big brown eyes, round cheeks, a side-parted bob with one
  coral clip, a white top, blue shorts, socks and coral slip-ons (`doll.py`, `hair.dollhair`; `redoll.py` puts them into `wardrobe.blend` without touching a garment). **Her eyes and mouths are
  objects of their own** (`doll.eyes open|shut|happy`, `doll.mouth smile|grin|oh`; one of each shows: `OutfitRenderer.Eyes`, `Mouth`), chosen by `DollPoses.Face`: a smile, a grin as she waves, laughing
  eyes for the star, "oh!" and a laugh when something new is put on, blinks. 11.9 k triangles, two small draws more. Plain colours on her face read a solid swatch in her picture
  (`export.py` `swatches`: laid out like cloth, patches that small ran into each other in the game). Changing only her measures the garments' shade again (a minute), their pictures stay. How to change
  her face by hand: `art/dress/README.md`. Test `Doll_HerRoutine_AndHerFace` (`dress_routine_*.png`, `dress_face_*.png`). The user has seen her: "Keep her". **Not yet**: the box.
  (7) **Every garment checked on a real person (2026-12-24**, user: "evaluate each piece of clothing and see which fit the video of me", then "Fix the clothes"). **`DressFitTests`** (PlayMode,
  runs only with `FIT_RUN` set) puts all 42 and 36 combinations on the user's recordings, frozen in 16 poses, and takes a picture of each: 20 of 42 weren't right. Run it after any change to a garment or
  the fit: `unity/captures/dress-fit/work/all2.sh <suffix> [abcd]` (6 minutes), then look at `ba.py` (before over after), `sheet2.py`; `after.py` makes the before/after page. **The recordings and their
  pictures show the user at home: they stay on this computer** (gitignored, no artifact). What was behind the faults: **a hand hanging beside a skirt lies on it** (`OutfitBody.Reach`: `NearL`, `NearR` move
  only the depth of the arm's bones; a player's bare arm and hand are as big as real ones: `RealArm` in Tundu/DressBody); **the player's own picture ends where a garment begins** (`BuildPerson` with `hem`,
  `wide`, `sleeve`, `frill`, measured from the meshes by `pack.py`: own clothes only from the hem down and no wider than it, legs from under the hem, less in front of the chest when turned); **capes** are one
  cloth from a yoke over the shoulders, drawn behind, among or over everything by how far one is turned (`_capeMode`, `_yoke`); a balloon tips at most ~35 degrees; loose sleeves (tie `frill`) follow a raised
  arm half the way; hero skirt and tutu are hidden by the long coat (`_hidden`); the tail is a skirt to the knees with its fin there (the picture ends at the knees). **The dark halves of the waistbands were
  the exporter's**: empty places between the patches counted as black light (`filled(..., there)`). The arms' triangles come
  first in the body's mesh (`Wardrobe.Mesh`): a player's body is a shade laid on the picture, and the trunk's showed through the arm in front of it as cracks. `OutfitTracker`'s guard against swapped sides gives
  in after 2.5 s (`SwapLasts`: a first look that was the swapped one kept the clothes back to front for good). `run.sh --remake <items> --again` makes single garments anew from the scripts. Checked after:
  all 42 and the combinations in every pose, EditMode 31, PlayMode `DressGameTests` 9. **What stays**: the player's own sleeves show below short ones, and a soft rim of the room round the arms (there is no
  cut-out of the person, only soft shapes round the joints). **On the box since 2026-12-24** (first `Tundu-pikturo.apk`, now `Tundu-pikturo-3.apk`, installed from the Pikturo! session): the doll, the mirror, the runway and
  the judges 30.0 fps (0-0.3 % of frames late), no errors; the doll looks as in the editor. The clothes on a real person weren't looked at there.
  **Things worn together (2026-12-24 afternoon)**: all 42 garments looked at on the TV (`unity/captures/dress-20261224/lookbox.sh`: six looks on the doll, then the scripted player turning; the saved look is put back)
  showed what single garments never did: long hair cut into tops from behind and half turned, raised shoulders and fur collars swallowed it, sleeves and arms came through the wings. Fixed in `OutfitRenderer`
  (`lies`, `_backHair`, `_hairFrom`, `_wings`), checked on the recorded person: `work/hair.sh <run>` (every long hair over every top, six poses) + `hairsheet.py`, `work/wings.sh <run>` (wings, capes), and
  `changed.py <old run> <new run>` (which pictures differ at all: look only at those). **After a change to a garment run these too: most faults are between two garments.** EditMode 31,
  PlayMode 9 after it. All 42 garments on the TV: right from the front, 29.8-30.0 fps with a full look on (main 12-15 / render 6-8 ms). **The box still runs the build before this fix**
  (`Tundu-pikturo-3.apk`); the fixed one is `builds/android/Tundu-vishu-4.apk`, to be installed on the user's yes.
  **On the box** (docs/hardware.md "Vishu!'s 3D wardrobe on the box"; the drawn clothes' build right beside it, the same look on): at a hot box's clocks (GPU 200 MHz, CPU 1.104 GHz, uncapped)
  the doll 22 -> **35-40 fps**, the mirror 14 -> **36**, the runway 12 -> **34**, the judges 12 -> **28.5**; as a family's box runs it every screen settles at **30.0** (0-0.3 % of frames late), the
  graphics chip at its lowest 200-300 MHz (the drawn clothes: 533-600). Six minutes of the mirror on end: 29.9-30.0 fps, 66 -> 69 °C and hardly rising (the limit is 78), the clocks never trimmed. That build: `builds/android/Tundu-vishu-3.apk` (with that evening's Vrapo!; the one before is
  `Tundu-vrapo-lush5.apk`). Scripts: `unity/captures/dress-20261223` (`ab2.sh` four screens, `parts.sh` a piece's price, `heat.sh`, `make.sh` scene + tests + APK).
  **Not yet**: the player's own picture seen on the TV (measured with a scripted player; nobody was photographed), the user's look, a child in front of the camera, fonts. No new Albanian (three lines went: the tagline, "Numri special", "Gjyqtarët thonë...").
- **Vishu! (replaced Fruta on 2026-10-16, user: "replace the fruit game with a new game tailored towards girls: dress
  up that follows and sticks to your skeleton; the default view is the camera view of yourself; search the top games of
  this kind first and match them; fully develop it with proper assets and graphics").** Fruta (Slash) is deleted: scene,
  scripts, `slash` song and its sounds (in git history up to 0a6b124). Researched first: Barbie's Kinect "Dream Closet"
  mirror (browse with gestures, outfits cut into parts and scaled onto the skeleton, a photo), the Disney/Zero10 princess
  AR mirror at Macy's (animated magic that follows the body), Dress to Impress (a theme, a timer, the runway with poses,
  1-5 star ratings), Style Savvy (fashion shows judged by a theme), Love Nikki (themes weighted by attributes), Barbie
  Fashion Closet / Magical Fashion (mix and match, princess/fairy/mermaid transformations, then a photo). The game:
  **the mirror** (the camera picture, mirrored, framed on the player like Pikturo's camera mode); 7 categories on the
  left (tops, skirts, hair, headwear, face, wings/capes, in hand), the category's 6 items on the right (+ "nothing"), the
  top row Magic (6 effects: sparkles, hearts, butterflies, bubbles, snow, stars), Surprise (a whole themed look), Show,
  Photo (3-2-1, PNG with the outfit, no buttons), Clear. Bubbles are pressed by holding a hand on them (0.6 s, 1 s for
  show/photo/clear) or with the remote (arrows move to the nearest bubble, OK presses). **Choosing the worn item again
  changes its colour** (each item has 4-9 colourways; dots under it show them). **The fashion show**: a random theme
  (princess, fairy, mermaid, superhero, summer, winter, party) and 60 s to dress ("Gati!" ends early), then the runway
  (curtains, spotlight, music "Runway Glow"): 3 poses from 6 (star, hands on hips, heart above the head, wave, superhero,
  airplane), each counts when held 0.5 s (`PoseCheck`, forgiving, 7 s each, a photo at the first one), then 3 judges
  (Mimi the cat: the theme; Lumi the bunny: colours + a complete look; Dino from Vrapo!: poses + fun) give 2-5 stars each
  with a remark (`ShowJudge`), the stars add up (`DressProgress`, PlayerPrefs `dress.progress`) and unlock 4 **magic
  fabrics** (rainbow 8, glitter 20, gold 36, galaxy 56 stars; shader effects that join every item's colour cycle). The
  look is remembered (`dress.look`). Nobody in front of the camera (or no camera picture yet): a **paper doll** wears the
  outfit (breathing, swaying).
  **How the clothes stick** (`OutfitRig`, engine-free, tested): every piece of art is drawn in one body template (torso
  length T = 1, shoulders +-0.40 at y 0, hips +-0.24 at y 1, eyes +-0.064 at y -0.47; see tools/dress/draw.py) and mapped
  onto the joints by its rig: tops bilinear between the shoulder and hip rows; skirts from the top's waist row (0.8), then
  rigid along the thighs (knees together don't pinch a ball gown) with a swinging hem; the mermaid tail through waist,
  knees and ankles; sleeves along shoulder-elbow-wrist; hats/hair/glasses on a head frame (eye midpoint, roll, a head
  width that grows at once and shrinks slowly, so turning the head doesn't shrink a crown); long hair hangs below a line
  and sways; wings flap around a pivot (faster when the arms move); capes swing; hand items point up along the forearm,
  stand upright, hang and swing (bag, a Verlet pendulum) or float on a string (balloon). Joints the camera can't see are
  estimated from the body's proportions and faded in/out. **Sync**: the clothes are fitted to the joints at the camera
  picture's own capture time (`PoseTimeline` interpolates the raw samples, then a light body-relative One Euro filter):
  the picture and the pose packets travel separately. **Layering without segmentation**: soft body shapes drawn from
  the skeleton into a small mask texture (`Tundu/BodyMask`, R = body, G = arms) hide wings, capes and long hair behind
  the body and tops/skirts behind the arms. The whole outfit is **one mesh, one draw call** (`OutfitRenderer`,
  `Tundu/Outfit`: tint from a grey + tint-mask encoding, the 4 fabrics, a white "poof" flash). Particles in `DressFx`
  (poofs, glints on gems and sequins, the wand's trail, the effects, confetti). The bubbles are anchored to the player's
  shoulders in the current framing (fixed offsets in torso lengths), held still while a hand presses one: anchoring them
  to the *intended* framing missed by ~60 px because the framing only re-centres past a tolerance.
  **Art as code**: `tools/dress/outfits.py` (42 items + the doll, 57 pieces, ~6 min) -> `Art/outfit_atlas.png` (4096,
  ASTC 6x6 on Android) + `outfit_mask.png` (half size, EAC R) + `outfit_atlas.json`; `tools/dress/ui_art.py` -> icons,
  pose figures, theme icons, the 3 judges, curtains, stars, particle sheet `dress_fx.png`, item thumbnails
  (`outfit_thumbs*.png`, coloured by the same shader in the UI). `--preview` writes `tools/dress/out/looks.png` (8 looks
  on the doll) and `items.png`; `--only <item prefixes>` redraws a few items for a quick look (no atlas). Music
  "Sparkle Boutique" (`dress.ogg`) and "Runway Glow" (`runway.ogg`), 10 `dress_*` sounds. Code `Games/Dress`:
  `DressCatalog`, `DressLook` (+ `DressProgress`), `OutfitRig` (+ `OutfitPose`, `OutfitMotion`), `PoseTimeline`,
  `ShowRules` (`PoseCheck`, `ShowJudge`), `OutfitArt`, `OutfitRenderer`, `DressFx`, `DressGame`, `DressStrings`.
  Keyboard: 1-7 categories, arrows + Enter, F photo, R surprise, E magic, S show, X clear, H the other hand holds things.
  Checked 2026-10-16 in the editor (PlayMode, `fake_sender --script dress` / `runway`, screenshots `dress_*.png`): the
  scripted player dresses itself with both hands (ball gown, top, hair, crown, wings, a second colour, magic), the
  clothes follow when it sways, steps and raises its arms, the show runs from the theme to the judges (14 stars, rainbow
  unlocked), every item drawn on the doll. **Not yet**: the user's review of the look and of all the new Albanian
  (`DressStrings`, item names in `DressCatalog`: e.g. "Vishu!", "Sfilatë", "Gati!", "Duart në mes!", the judges'
  remarks); a try with the real camera (head size and the face hole, the hip/knee estimates, pose thresholds come from
  the scripted player and simulated poses only); the APK on MuMu and the box (memory with the 4096 atlas, the frame
  rate, `Graphics.DrawTexture` thumbnails and IMGUI colours on Android); segmentation (MediaPipe's person mask) would
  allow real backgrounds and better layering; two players dressed at once.
  **Polish round (2026-10-19, user: "visual glitches, not good enough art direction; when rotating the clothes get
  glitched since it is 2d").** *Turning* (`Turn` in `OutfitRig.cs`): the body's turn (`OutfitPose.Yaw`) comes from the
  world joints' shoulders and hips (`OutfitPose.WorldYaw`), else from how narrow the shoulders look against their
  facing width plus which way the nose went (narrow shoulders with the nose in the middle = raised arms; under ~25
  degrees reads as 0). The head's turn: the nose against the ears, front or back from the body's turn; its roll stays
  within 90 degrees of the shoulders (from behind the eye line points the other way: crowns were upside down). Rigs
  keep the facing widths (`FrontShoulderHalf`/`FrontHipHalf`), and pieces wrap: tops, skirts, the tail and hats round
  an elliptical section as wide as the art at each height (the `profile` outfits.py writes into the manifest), as two
  sheets, the front and the back (the art mirrored, a little darker), each shown only where it faces the camera (the
  rest collapses onto the silhouette, never a fold). Side on, the sides sit 10 % inside the art's edge (its rim was
  stretched into a gap at 90 degrees), and those pieces' vertex columns follow the section, exactly on the sides and on
  each sheet's horizon (a uniform grid made a sawtooth). Glasses and the hair over the face lie on a sphere (front
  only); wings, capes and the hair behind the head on planes behind the axis, drawn over the clothes when facing away.
  `fake_sender --script turn` (45, 90, -60 degrees, a full spin) -> `dress_turn_*.png`. *Art*: smaller round puff
  sleeves, the fairy top a satin bodice in a cup of soft petals, the petal skirt fewer bigger petals over tulle, hair
  darker at the roots, the doll a cute mannequin (lilac leotard, socks, pink shoes) with her own bob (item `dollhair`,
  shown while no hair is chosen). *Sitting in the picture*: a soft shadow pass (the same mesh, `Tundu/Outfit`
  `_Shadow`: blurred alpha nudged down) and the room's light (a 16x9 copy of the camera picture 4x a second, its last
  mip = the average colour, `_TunduAmbient`: the clothes take a little of its hue and brightness). *Interface*: a
  dressing-room vanity mirror (vignette, a thin glowing frame, warm twinkling bulbs), frosted dark panels with a light
  rim, bubble shadows, a gold glow on the worn item, the category's name on a pill in its colour, label pills, a
  "Vishu!" badge, a toast that pops in. **Not yet**: turning with the real camera (MediaPipe's depth side on, and
  whether it swaps left and right when the back faces the camera; without world joints only <= 90 degrees is
  estimated); the user's look at all of it.
  **Rework (2026-11-09, user, with three dress-up game screenshots as the bar (Fashion Diva-like glitter gowns, a school
  dress-up, Stardoll's dressing room): "very jittery, buggy, all assets are very low quality"; asked, they chose to keep
  themselves in the mirror (not a doll game), a fashion doll for the paper doll, and saw all four bug kinds: clothes
  shaking/sliding, wrong place/size, hands and buttons, show/photos/screens).** Their box photos showed why: a grey,
  noisy evening picture with clip-art stickers on it. *Measured first* on their box clip (`routine-20261101`, real
  frames + MediaPipe full poses) with **`tools/motion/dress_bench`** (the C# rig run with the box's timing: picture +45
  ms, pose +70 ms; shake = frame-to-frame acceleration of what's drawn against the body path's own, error = distance
  from the path smoothed both ways): the old pipeline shook the clothes 10-15x more than the body moved (shoulders 10.5
  vs 0.7 % of a torso, wrists 23 vs 2.4), sat 7-13 % off and trailed by ~25 ms, mostly from extrapolating the poses to
  the newer picture and a light filter. **`OutfitTracker`** (replaces PoseTimeline in the game): the picture waits
  `lookaheadFrames` 2 camera frames for its poses (`CameraFeed.History`/`ShowAt`/`Pump`: a game can now show an older
  kept frame), and every joint is fitted from samples on both sides of the picture's moment: a robust line (Theil-Sen:
  glitches of 1-2 frames can't pull it), samples > 0.3 torso off it dropped, then a weighted line whose window follows
  the joint's speed (sigma 0.10 s still, 0.045 s fast). Result on the clip: shake at the body's own (shoulders 0.64 vs
  0.66, wrists 2.35 vs 2.42), 0.6-1.7 % off, no lag; cost ~67 ms more picture delay. **Side swaps**: the pose model
  swaps left and right for up to a second when someone walks up close (37.4 s of the clip: the world turn read 175
  degrees, the outfit's back sheet showed); a sample whose world-joint turn jumps > 100 degrees from the running turn has
  its sides put back (`FixSwaps`; a real turn moves < 30 degrees a frame), and the world turn is averaged robustly
  (`WorldYawAt`). Turns under 15 degrees (12 for the head) read as facing (`OutfitPose.Facing`: the box read -5 +- 3
  facing the camera, which slid the clothes sideways). **Head size**: the widest eye/ear spacing of the last ~25 s was
  kept (one lean toward the camera made hats float above the head for half a minute): now the eyes' share of the torso,
  learnt slowly while facing (`_headRatio`). Body: `Body.RawWorld` (unfiltered world joints). *Game*: the framing
  stays put and re-frames (a 0.32 s glide) only when the player is > `reframeAfter` 0.55 torso lengths or a fifth
  nearer/farther from where it framed them; the bubbles anchor to that framing (static), fit on the screen at any
  distance (they ran off the top when the player came close); cursors are the fitted hands (on the hands in the
  picture); a bubble's time runs only while the hand is nearly still on it (< ~1.6 torso lengths/s), with a wider
  exit than entry; Surprise and Remove-all hold 1.3 s and leave an undo ("Rikthe", 6 s, Z key); the photo shows as a
  polaroid for 3.4 s (encoded to PNG on another thread). *Picture* (`Tundu/Mirror` + `Hidden/Tundu/MirrorPrep`,
  `MirrorLook`, materials `Mirror.mat`/`MirrorPrep.mat` wired by the scene builder): each new frame denoised against
  the last (still pixels settle, moving ones don't ghost), brightened toward a target from the picture's average
  (`_TunduAmbient`, up to 2.2x), +22 % saturation, a little warmth, the player 1.22x brighter than the room, and the
  room round the player (the body mask widened) blurred, dimmed and tinted violet like a portrait; the box asks for the
  camera's full 1024 px width (was 640). *Art*: everything redrawn in **`tools/dress`**: `style.py` (form shading from
  height fields lit from the top left, fold fields with valley shading, satin highlights, cast shadows, thin outlines in
  a deep shade of the fabric, glitter with flares, sequin rows, tulle, lace, cut gems, pearls; boxed drawing: ~10x
  faster), modules `wardrobe.py` (registry, shared parts), `tops.py`, `bottoms.py`, `hair.py`, `heads.py`,
  `faces.py`, `backs.py`, `hands.py`, `doll.py` (a fashion doll: lashed eyes, glossy lips, a sleek bob), `outfits.py`
  (the build; warns when a piece touches its cell's edge; `outfits_v1.py` = the first wardrobe, no longer used). Tops
  cover from the neck to the hips with sleeves (a T-shirt must not show round them). Body art at 330 ppt, head 460,
  hands 400; one 4096 atlas. The shader's `Shade` makes shadows a deep, saturated, slightly cool shade of the colour
  (style.shade_rgb is the same). Replays: **`tools/motion/clip_replay.py`** streams a box clip (frames + poses) into
  the editor with the box's delays (Temp/moveit_dress_look.txt starts Vishu! in a look, editor only). **Not yet**: the
  user's play test on the box (the 67 ms extra picture delay; the cursor on the delayed hands; the mirror's look and its
  GPU cost there; the new art at TV distance), the Albanian of `Undo` "Rikthe" and `LookBack` "U rikthye pamja!".
  **Console polish (2026-11-23, user: "do a complete polish of the vishu game. graphics animation music effects models. i
  want it to be a game ready for production for a console. keep in mind the performance of the box. see other games
  critically acclaimed and match so that it doesnt look like an AI game").** Researched first: Style Savvy (the genre's
  acclaimed series: an airy boutique, its music "breezy bossa nova and light jazz" under catchy melodies, contests judged),
  Infinity Nikki (its presentation praised; an outfit changes in a flash, not a long sequence), magical-girl
  transformations (light, ribbons of sparkles, a swell), Dance Central's Kinect menus (forgiving, big targets, teach the
  move), Dress to Impress (a theme, a timer, the runway, stars), Barbie's Kinect Dream Closet, purikura (the photo as a
  keepsake), a TV talent show's panel with paddles. The box's screenshot showed why it read as an app: the doll pasted over
  a grey, grainy living room, dark translucent panels with coloured circles. **Now a magic boutique**, art as code in
  **`tools/dress/hud_art.py`** (the house style; two sheets: `dress_ui.png` the mirror, `dress_show.png` the show (the HUD
  batch's second texture); `boutique.png`, `stage.png`, `dress_fx.png`; `hud_mock.py` lays the mirror screen out with the
  game's numbers for a look before Unity): (1) **nobody in front: the doll poses in a painted boutique** (a striped wall, an
  arched alcove with string lights and sheer curtains, a rail of dresses, shelves, a plant, pendant lamps, a pedestal; the
  camera picture isn't read at all) in a routine (`DollPoses`: a hand on her hip, three-quarter turns each way passed to the
  rig as her turn (never past ~35 degrees: her face is part of her head's art), a wave, the runway's star and heart, a bow;
  ~26 s); (2) **someone steps in: the mirror wakes up** (their outfit rises onto them with the transformation's light) and
  **they stand in the boutique**: Tundu/Mirror's `_Backdrop` with `_RoomBackdrop` 1 replaces the room (its blurred light
  shades it a little), the camera picture only inside the body's own shape (`_TunduBodyMask`) and `_HaloKeep` 0.3 of the
  widened ring (hair, sleeves); where only the boutique shows the camera picture isn't read; on the stage `stage.png`
  (velvet, bokeh, a lit catwalk) instead (PerfLab `boutique=0` = the room as before); (3) **the HUD** (`DressGameHud.cs`,
  three batches: under the item thumbnails, over them, over the photos): a white-lacquered vanity frame with gold beading
  and warm bulbs (a light runs down them when something is put on), the logo "Vishu!" in our candy lettering, the
  categories as jewels in gold bezels on a lacquered strip (the chosen one grows, a halo turns), the items in cameo frames
  (the worn one glows, a gold star sticker, its colours as fabric dots; the column flips in after a category change), the
  category's name on a satin ribbon under the items, the actions as charms hanging from the frame on chains (a wand, a
  gift, a star rosette, a camera, an empty hanger; undo, ready, a hand mirror) that swing when a hand arrives and when
  pressed, paper tags, a star pointer per hand with a sparkle trail, a ring of gems filling round a held button, the
  toast on a ribbon, a title card, the 3-2-1 on a jewel, the photo as a polaroid flying into an album; (4) **the show**: a
  roulette of theme cards slowing onto the theme (a drumroll, ticks, the reveal on a burst), the stopwatch while dressing
  (it shakes and blushes in the last ten seconds), the stage (velvet curtains opening, swags, two sweeping spotlights, the
  audience's silhouettes with phones up, camera flashes, a flash storm and a cheer when a pose counts), pose cards like
  Just Dance's (a girl's pictogram on a violet card), "Bukur!" on a sticker burst, **the judges in 3D** (`DressJudges`:
  drawn by the mirror's own camera through their lens since 2026-12-03, below; Mimi and Lumi as chibis (cat ears and heart glasses; bunny
  ears and round glasses), Dino from Vrapo! with its clips; each in turn thinks (a hand to the chin, a drumroll), raises a
  paddle with their stars (their little voice, a clack, the stars counting up), cheers, claps or nods, their remark in a
  speech bubble; the desk and paddles are the HUD's; a chibi is turned through a holder, as in Lunapark!: its own root
  keeps its import turn), **the results as a magazine cover** (the runway photo's portrait crop, the masthead, "Numri
  special: <theme>", the judges' words as cover lines, the stars on a sticker, a barcode; `jingle_cover`) and **a gift
  box** opening on a new magic fabric; (5) effects (`DressFx`): the transformation for Surprise and the mirror's wake-up (a
  band of light rising up the body, sparkles spiralling round it, each piece popping in as it passes: `RiseAt`), a burst
  from every pressed button, the hands' trails, the particles redrawn with shading the tint keeps; (6) **music**
  (`tools/music/dress_songs.py`): "Butiku i Yjeve" (`dress.ogg`, a breezy bossa in F, 112 BPM, 81 s in sections),
  "Sfilata" (`runway.ogg`, a four-on-the-floor strut, A minor to C, 120 BPM, 60 s), `jingle_cover`; sounds
  `dress_drumroll`, `dress_reveal`, `dress_paddle`, `dress_mimi`, `dress_lumi`, `dress_dino`, `dress_cheer`. Shared code
  touched: `HudBatch` (`Picture`: either texture, turned about any point; `Nine(..., fromSheet)`), Tundu/Mirror. The scene
  (`BuildDressScene`) gets the sheets, the backdrops, Vrapo!'s Dino (`Hero.mat`) and a flat ambient for the judges.
  Pieces stretched across the screen (the frame's edges, the ribbon's middle, the white fill) sample only their middle
  (`DressGameHud.Stretched`): a 64 px tile stretched ~25 times smeared its cut end and the sheet's gap into a faded
  stripe at every corner of the frame on the TV. PerfLab **`show=walk|judges`** holds that part of the show on the screen
  for measuring (it loops and never reaches the results: nothing saved); `stagehide=spots,audience,curtains,valance`,
  `judges3d=0` and `judges=full` price the show's pieces, `judgescam=overlay` draws the judges with their own camera as
  before 2026-12-03. Tests: EditMode 26 (`DollPosesTests` new;
  `DressArtTests` checks both sheets), PlayMode `DressGameTests` 5, 6 since 2026-12-03 (new screenshots `dress_intro.png`,
  `dress_transform.png`, `dress_show_roulette.png`, `dress_show_theme.png`, `dress_judges_first.png`,
  `dress_results_gift.png`). **On the box** (2026-11-24, docs/hardware.md "Vishu!'s console polish on the box"; held at a
  hot box's clocks, the CPU at 1.416 GHz and the GPU at 200 MHz, uncapped, fake_sender's player): nobody in front 13.2 ->
  23.9 fps (the boutique alone, the camera picture not read), the mirror with a player 13.8 -> 14.0, the runway 12.6 and
  the judges 11.4 (after drawing the beams as their cone, `HudBatch.Corners`, and the judges as the low-detail chibis);
  as it runs (the 30 fps cap, 76-82 °C) the doll 29.9, the mirror 29.1, the runway 27.2, the judges 26.9 (their main
  thread was URP rendering a second camera: since 2026-12-03 the mirror's camera draws them, below). Also fixed:
  fake_sender's `BODY_MOTIONS` (`sway`, `tiptoe`, Kap!'s `arcade_steps`), lost in 5bc17ca, so every script using them
  (`idle`, `place`, `arcade_catch`) crashed at that step; with them back, Kap!'s test catches 11 and `GesturePipelineTests.IdleFidgeting_TriggersNothing` runs its whole script and fails with one false bowling throw (2 of 2 runs: `UnderhandThrowDetector`'s old flake, not investigated). The box runs this build (2026-11-24 evening; the one before the
  polish is `builds/android/Tundu-2026-11-23-before-vishu-polish.apk`). **Not yet**: the user's play test (the boutique
  round the player with the real camera and its halo, the judges, the music), a hot box as it runs (81-84 °C), the
  Albanian (`DressStrings.CoverIssue` "Numri special: {theme}"; the songs "Butiku i Yjeve", "Sfilata", "Na Kopertinë"),
  fonts (Fredoka/Nunito would lift every word: downloading them needs the user's OK).
  **The judges through the mirror's camera (2026-12-03**, from the performance pass: the judges were Vishu!'s slowest
  screen, 16.4-16.5 fps at a hot box's clocks, URP ~42 % of the main thread with their own overlay camera in the stack;
  docs/hardware.md "Vishu!'s judges through the mirror's camera"). While they show, the mirror's camera takes their lens
  (perspective, 24 degrees), placed so the clothes' plane (z 0) shows exactly as through the orthographic camera, the
  picture's quad behind it drawn that much bigger (`DressGame.FitCamera`, `DressJudges.Frame`); their little world (they,
  their light, their lens's place) turned, scaled 100x and put in front of it with their lens on the camera: the same
  projection and light. They draw last (material copies at queue 3200: the picture, the clothes and the sparkles draw
  with ZTest Always or no depth; Dino's copy with `_Curve` 0), the camera sorts transparent things along the view
  (`TransparencySortMode.Orthographic`), and it's orthographic again when they go. PerfLab `judgescam=overlay` (or
  `DressJudges.OldWay`) draws them the old way. New PlayMode test `Judges_DrawnByTheMirrorsCamera_LookAsThroughTheirOwn`
  (frames new, old, new, at rest and with a paddle up: the same round the judges with a pixel's shift allowed (their edges
  land up to a pixel apart: the old way's floats 60 km out were ~0.8 px coarse); one camera; `dress_judges_way_*.png`).
  **On the box** (`unity/captures/judges-20261203/boxrun.sh`, the old way by `judgescam=overlay` in the same build): the
  same judges in screenshots of both ways; at a hot box's clocks (GPU 200 MHz, CPU 1.104 GHz, uncapped, the NPU loaded
  like one followed person, lite, alternating) **16.5 -> 17.4 fps** (3 runs each, +5.5 %), main thread 28.6-28.9 -> 22.3-22.7
  ms, render 14.9-15.6 -> 12.6-12.8 ms, the app's CPU 141 -> 133 % of a core; still GPU-bound there. That build carried the
  YUV session's camera change (YUV off by default: RGBA frames as before), its `libtundupose.so` rebuilt from the current
  `cpp/` with the user's OK (its Java called natives the 2026-11-21 library lacked); the box got its own build back after (build 5 of the performance pass).
  **Not yet**: the judges as they run (the 30 fps cap, clocks free).
- **Tenis! (7th game, 2026-10-20/21, user: "a tennis game, like the wii games tennis one"; since round 5 (2026-11-07,
  near the end of this bullet) the toys run to the ball by themselves, the ladder is three difficulties with a single
  match or a tournament, the camera is steeper with a view from above, and the shadows and effects are new; since round
  6 (the same afternoon) one player and two against each other play **singles**, the racket is a bigger, strung one,
  the player's shots go in and backswings toward the ball hold it; since round 7 (the evening, at the end) a swing up is
  a topspin drive and **the computer's first five returns of every point are sure**: what follows is the history up to
  them. 2026-11-03: the body moves
  the player only sideways, the racket follows the hand; **2026-11-05, after playing it on the box**, user: "match the
  perspective of the wii game; the colours are very bright, not stylised; the red circle where to end up is not
  preferable, the system calculates if it is near or not; I didn't mean an exact hit, like in the wii game when it
  comes close enough it counts; the character is too big, the perspective doesn't let you see the ball; it shouldn't
  matter which side you are on; more fluid, and a second character closer to the net, like the wii game, controlled
  exactly like the first one").** **Doubles against two computer players** (`TennisMatch.Players`: the player's back and
  net player, then the computer's; "one up, one back"). **The body moves both of the player's players sideways only**
  (`TennisMatch.BodyToCourt(lateral)`: 0.9 torso lengths = 4.5 m, fed by `TennisGame.Steer` from where they stood at the
  match's start, `BodyGestures.LateralOffset`; `HumanWanted` may go a metre outside the court); the net player stays
  `NetOffset` 1.4 m to the left of the back player (`HumanNetX`): with both on one line it stood between the camera and
  every ball coming to the back player. Forward and back is the game's: the back player runs in for short balls and
  back to `HomeDepth` 12.6, the net player stays at `NetDepth` 4.6. Human toys run up to 12 m/s (the body's steps).
  **Who plays a ball** (`PlanHuman`, every step until 0.45 s before it arrives, `LockBefore`): the net player volleys a
  ball passing within `NetReach` 1.3 m of it, 0.35-2.4 m high, before the bounce (never a serve, not in practice);
  else the back player meets it after the bounce (at its depth if no higher than 1.7 m, else coming down to 1.05 m); a
  volley let through goes to the back player after the bounce. The hitter glides from where the body puts it to the
  spot beside the ball, up to `AssistSide` 1.6 m (the net player `NetReach`); farther, a swing in time is `TooFar`
  (hint "step toward the ball"). **No ring on the court any more.** **A swing hits when the ball is near enough** (Wii):
  any quick move of either hand, either way (`SwingDetector`), seen from when the ball is `EarlyReach` 3.5 m before the
  point where it's met (at least `MinEarly` 0.3 s) to `LateReach` 2 m past it (at least `MinLate` 0.18 s), on the
  camera's capture times. An early swing's hit waits for the ball (its toy swings at it as it arrives); a late one
  meets it at most 0.6 m past the player. When it came aims the ball: early pulls it across, late down the line, the
  ball within `PerfectReach` 0.6 m of its point = perfect (15 % faster); hand speed = power, up = topspin, steeply up
  (> 0.65) = lob, down = slice, met above 2 m = smash. A swing up to 0.6 s before the window is "Herët!" (too early),
  after it "Vonë!" (too late); earlier ones are just the arm moving (no hint, not counted). From the 3rd pair a swing
  at the window's very edge goes wide (`TennisLevel.WideFrom`). The computer's pair: its net player shadows where the
  player's shot crosses the net and volleys, its back player recovers to the middle; they aim into the corners and
  past or over the player's net player (`0.3 + 0.5 AimAway`). **Wii's camera**, measured from the user's clip (solvePnP
  on the court lines, 2.6 px): 6.47 m up at z -24.16, 17 degrees down, vertical field of view 32 degrees, following the
  back player sideways (x 0.75, +-3.2 m) and a little toward the net, never turning. **Wii's grass court**
  (`TennisStadium`): mown stripes in two greens across the court, cream lines, low dark green walls, beige stands, a
  crowd in soft colours, trees and hills in the haze; colours sampled from the clip and taken back by the light's gain
  (`Lit()`, `LightGain` 1.15); sun 1.0, flat ambient (0.47, 0.5, 0.55), fog 45-160 m; the editor's post is gentle
  (contrast 6, no saturation boost: the box has none). **The players are chibis at 0.92 scale** (~1.4 m, as tall as
  Wii's Miis on their court: `TennisPlayerView.Scale`), rackets 1.0x: the player the red-cap kid, the partner a
  cat-eared girl in the same red (`TennisLooks.Partner`), the computer's pairs from the ladder's ten
  (`TennisLooks.Opponents(level)`, `TennisLevel.Name / Partner / TeamName`: Ana & Beni, Era & Dini, Lea & Toni, Mira &
  Leka, Nora & Gent, then paired differently); their faces follow the points, their heads the ball; the scoreboard
  has a chip per player. **Both rackets follow the racket hand** (`TennisPlayerView.FromHand`: 150 degrees per torso
  across, height 1.07 m - 0.66 m per torso below the shoulders, reach 0.63 m; `HandInterpolator` on the raw samples);
  a ball coming to one of them pulls its racket toward its height and distance, and after a hit the racket goes
  through the ball and lets go within `HitMagnet` 0.18 s (`TennisGame.Racket`); an early swing that connects is drawn
  as a stroke timed to the ball, then the racket follows the hand again. The computer's toys keep their animated
  swings (`CourtPlayer.Preparing`, 600 degrees/s outside the hit). The toss leaves the hand at 1 m at 5 m/s (top ~2.3
  m). **Serve**: any quick move of either hand tosses (or it's tossed by itself), a swing while it's up serves, within
  0.12 s of the top = power serve; serves always go in, a missed toss is tossed again. Physics as on 2026-11-03 (no
  air drag, bounces keep half the fall, level 1 rallies 13.5 m/s +1 a level to 19.5, serves 15 +0.8 to 20); real
  scoring (`TennisScore`), the umpire's calls, "Jashtë!" / "Rrjetë!" at the ball, "Përsosur!" / "Lob!" / "Smesh!"
  after the player's hits. **A run is a ladder** (`TennisLevel.For(n)`, every number capped). Balance
  (`TennisMatchTests.Balance_OnTheLadder`: simulated players, camera samples 0.1 s late, swings timed to the ball with
  noise, sideways movement; wins of 10 at levels 1 / 3 / 6 / 9): perfect 10 / 10 / 10 / 10; good (+-0.09 s) 10 / 10 /
  9 / 5; child (-0.04 +- 0.16 s, 10 % no swing, slow) 10 / 7 / 0 / 0; struggling (+-0.25 s, 25 % no swing) 4 / 0 / 0 /
  0; never moves 9 / 6 / 0 / 0; standing still 0; 1.2-4 minutes a match. In 12 level-4 matches the player's net
  player volleyed ~92 balls, the back player hit ~160, the computer's net player ~78. **On the box** (2026-11-05, the
  user playing, 80-82 degrees C, GPU capped at 300-600 MHz): 28.7-28.9 fps with real-time shadows off there
  (`BoxGraphics`; blob shadows under the players, `TennisPlayerView.BuildBlob`) and the stadium on `_TOON_SIMPLE`; with
  shadows 27.5. The user's first rally swings: 7 hits, 5 too early, 1 too far; the hits came -0.78 to +0.28 of the
  window (mostly early). `TennisStadium` builds the stadium in code (~15 draw calls, ~470 spectators that jump on the
  player's points). The skeleton mirror is hidden while playing. Music "Center Court" (`tennis.ogg`) + 9 `tennis_*`
  sounds (a swish on every quick hand move). Keyboard (no camera): <- -> move, space / Enter / OK swings (hold W = lob,
  S = slice) or serves, the drawn hand goes back on the ball's side by itself and sweeps through on the key; H or the
  remote's up (with the camera) = the racket hand. Practice (tests): the computer's back player feeds at 12-20 m/s,
  timed to the scripted swings (`PracticeContact`); a feed that would come too early even at 12 m/s is fed later
  (a ball machine); the net players stay out of it. The scripted player (`fake_sender --script tennis`) swings
  forehands, backhands, a lob (scoop up), a slice (chop down); `--script tennis_move` steps to both sides, toward the
  camera and away (must not move the player). **Not yet**: the user's verdict on the doubles, the camera, the colours
  and the window (does a child's swing land in it? do they want the net player to volley this much?), the user's
  review of the new Albanian (`TennisStrings.HowTo`, `AimHint`, `SwingWhenClose`, `MoveToTheBall`, `TooEarly`,
  `TooLate`, `TheyWon` (plural now), `NextPlayer` ("the next pair")) and the pairs' names, the racket hidden behind the
  toy's big head when the hand is in front of the chest (the camera is behind and above), the frame rate on a cool box.
  **Round 3 (2026-11-06, the user after playing it on the box: "from the moment the ball first is served, its speed
  starts slow, on each hit it gets faster and faster"; "the movement of the arm is too jittery because of the model as
  well. i need it to not jitter, the character to hold the pad correctly, and to read the horizontal swings based on the
  speed of the swing. vertical swings should miss immediately"; "optimize the graphics even more").** *The rally's
  pace*: every ball flies at a time scale (`BallState.Pace`: velocity x pace, gravity x pace squared = the same arc,
  landing spot and bounce heights, only slower or quicker, so every reach and height rule stays valid; `BallPhysics.
  GravityOf`): the serve at `TennisLevel.ServePace` (0.85 for the first pair, +0.025 a pair up to 1; it was 0.6 and
  the user found it sluggish), every hit `PaceStep` 0.05 quicker, up to `TopPace` (1.35, +0.025 a pair up to 1.5);
  `TennisMatch.PaceFor(hits)`, a new point
  starts slow again; `Shot.Speed` is the flown speed (its own x `Shot.Pace`), so the computer's return chance drops as a
  rally speeds up. The swing window is in metres, so a slow ball gives more time (0.63 s at the start). Practice feeds
  time themselves with the same pace. *Swings*, from the user's real ones in the box's log: within ~25 degrees of level,
  arms raised or dropped at ~75, a backswing ~0.3 s before each stroke (it said "Herët!"), the left hand going up taken
  for a swing. Now only sideways swings hit (`TennisMatch.VerticalLimit` 0.77 = 50 degrees from level), the power is the
  hand's sideways speed; a racket-hand swing up or down at a ball in reach misses at once (`SwingResult.Vertical`,
  `MatchEventKind.Vertical`, `PlayerStats.Vertical`, the hint `TennisStrings.SwingSideways`; a volley let through is
  still the back player's); the free hand's up or down is nothing (`SwingDetector.RightHanded`: never reported, and it
  doesn't use up the racket hand's stroke); a swing toward the ball's side more than `BackswingBefore` 0.12 s before it
  arrives is the backswing (`SwingResult.Backswing`: no hit, no hint). The detector re-arms when the hand turns back and
  its cooldown is 0.22 s (0.35 dropped the stroke after a quick backswing). Tilt: topspin > 0.3, lob 0.6-0.77, slice <
  -0.42. *The racket*: the player's toys no longer follow the wrist every frame (it shook with the pose model's noise,
  magnified 150 degrees per torso length, bent the racket in the mitten, and MediaPipe's wrist jumps exactly when the
  hand passes in front of the chest, at the hit). They hold the racket like the computer's (ready now at the hip on the
  racket side, visible from behind; back on the ball's side as it comes) and every swing of the player is drawn as a
  stroke on both of their toys (Wii): the hit timed to the ball, any other swing at once from wherever the racket is
  (`CourtPlayer.SwingQuick`: forehand or backhand by the way the hand went, `Stroke.Scoop` up, overhead down), as quick
  as the hand (`CourtPlayer.SwingPower`: hit 0.14-0.07 s; a hit whose ball is there already at most 0.08 s). The keys
  swing across from the ball's side. Also fixed: an early swing's toy walked off its spot before the ball came (the
  held hit came out "too far"); views kept between matches restart with the new match's clock and swing count. Balance
  (realistic simulated swings: a backswing first, children 20 % the wrong way and 6 % straight up; with the 0.85 start):
  perfect 10 / 10 / 10 / 10, good 10 / 10 / 10 / 1, child 10 / 6 / 0 / 0, struggling 5 / 0 / 0 / 0, never moves 9 / 7 /
  1 / 0, standing still 0; 1.2-3.2 minutes a match. `fake_sender --script tennis`: the lob is a 43-degree scoop, each cycle ends with a swing straight up (must
  miss). *Graphics* (docs/hardware.md "Tenis!'s frame on the box"; `tools/dev/box-tennis-gpu.sh -g 300`: uncapped, the
  GPU pinned so the heat can't move the clock; the hot box sits at 200-250 MHz): the project's `androidBlitType` was
  Always (Unity copied every frame to the screen, on top of URP's copy for the render scale): now Auto (`BoxBuild`);
  the stadium's lawn no longer lies under the court; Tenis! draws 0.75 of the screen's resolution straight into the
  screen's buffer and the TV's display hardware scales it (`BoxGraphics.Settings.ScreenScale`, `Screen.SetResolution`,
  PerfLab `res=` / `boxres=`), the split screen too. Hot box, uncapped: 21.0 -> 28.4 fps; HUD text a touch softer.
  Skinning on the CPU was tried and changed nothing (back to GPU batched); the chibis still cost ~1-3 ms each whatever
  their triangles (not understood: leads in docs/hardware.md). Then the same scaler for every game below the screen's
  resolution (the user: "yes, do the others"): as played on the hot box (82-83 °C), Tenis! 29.7-29.9 fps, Vrapo!
  29.5-29.9, Shpata! 29.2-29.7, Fluturo! 29.7, Vishu! 25-25.5 (now CPU-bound: main and render threads ~21-22 ms),
  Sporte!'s football ~26 (unchanged at that heat, still GPU-bound). **Not yet**: the user's feel of all this on the box,
  the Albanian (`SwingSideways`; `HowTo` and `SwingWhenClose` now say "anash"), Sporte!'s GPU cost (nine athletes, the
  crowd) and Vishu!'s CPU time on a hot box.
  **Round 4 (2026-11-06 evening, the user after round 3 on the box: "the racket bigger and the character smaller; the
  player should reach into the ball like the Wii game (the area where close enough counts), outside it or mistimed the
  ball goes through; the model struggles with hands, they jump, which shows in the rackets: fix it in the model, or else
  read when a jump happened and don't register it; register even small hand moves, like a Wii remote: moving the whole
  arm is tiring").** *The hands*: the jumps are the pose model's own (our NPU engine matches MediaPipe; full glitches as
  often as lite on the routine's identical frames), so the swing detector now tells them from moves itself
  (`SwingDetector`, rewritten; details in its doc and docs/hardware.md "Hand glitches and Tenis!'s swings"): **raw
  samples** (the low-lag filter smeared a one-frame jump into a two-frame "move") through a **median of three** (one
  sample late: a one-frame glitch never gets through), a swing measured from where the hand **trustably** was (an anchor
  0.12 s back), started only when **both of its last two steps** carry it, confirmed while its fastest moment is looked
  for (no extra delay): at least `MinTravel` 0.18 torso lengths, **not all in one step** (`MaxStepShare` 0.7 + 0.05),
  **not straight back** (two samples under 0.45 of the way), unsure samples (visibility < 0.8) wait a sample more,
  under 0.6 skipped (since 2026-11-12: under 0.45, and never dropping a swing under way); a rejected move's samples lose their trust (`Ignored` counts them, the game logs "A hand's jump
  ignored"). Measured (`tools/motion/swing_replay.py`): on the box's hand-circle recordings 9 of the old detector's 15
  swings were glitches (some straight up: an instant miss), on a still hand with simulated glitches (flips of 0.4-1.2
  torso lengths for 1-3 frames) the old swung at every one, the new at none; a one-frame glitch in the middle of a swing
  keeps it, a two-frame one loses it (~1-2 % of swings). *Small moves*: `SwingSpeed` 3 → **1.6** torso lengths a second;
  a swing under `StrongSpeed` 3 is **`Gentle`**: it hits a ball in reach like any swing (softly), anywhere else it's the
  hand moving (no toy swing, no sound, no "too early", and up or down it is **no instant miss**: only a strong swing up
  or down misses at once). Forearm flicks of 0.25-0.5 torso lengths (12-25 cm) in 0.15-0.25 s: found 38-40 times in 40
  (the old: never), at 15 samples a second (two players) 19-37. On the routine (two models on the same frames as ground
  truth): 123 real swings and 2 glitches against the old 63 and 5. *Sizes*: chibi `Scale` 0.92 → **0.78** (~1.2 m),
  racket `RacketScale` 1 → **1.55** (~1.05 m long, as long as the toy is tall, like a Mii's). *The reach*: every hit's
  swing carries where the ball is met (`CourtPlayer.SwingPoint`, `SwingReaches`: the player's early, on-time and late
  hits, the serve's toss, the computer's returns), and `TennisPlayerView.ReachPose` solves the arm and the racket as two
  bones so **the racket's head is on the ball** at the contact (the mitten below the line to it), the backswing and the
  follow-through turning round the shoulder from there (the head sweeps through the ball); a ball beyond comfortable
  reach makes the toy **lunge** toward it (up to 0.5 m, leaning) or **hop** (up to 0.6 m); the head never sinks into the
  court (`AboveGround`). A ball the toy stands too far from (`ReachTolerance`) gets no reach: it swings short and the
  ball goes by; mistimed swings were already misses. The toss: 0.95 m at 4.4 m/s (top ~1.9 m: the smaller toy reaches it
  with a little jump; was ~2.3 m). Tests: `SwingDetectorTests` 13 (flicks, glitches of a still hand, a glitch mid-swing,
  15 Hz), `TennisMatchTests` +2 (`AGentleFlick_...`, `EveryHit_ReachesIntoTheBall_WhereItLeavesFrom`), PlayMode
  `Practice_SmallFlicks_HitTheFeeds_GlitchesAreIgnored` (`fake_sender --script tennis_flick --glitches 1`: flicks serve
  and return 6+ feeds, the small flick up is no miss, glitches ignored) and the racket test's reaches (the head within
  0-0.05 m of the ball near, far, high, low, backhand and serving; `racket_reach_*.png`). **Not yet**: the user's feel on
  the box (do flicks register reliably with the real camera, does anything else now swing, is 1.55 the right racket and
  0.78 the right toy), small flicks at TV distance with a child (the 0.18 travel is ~9 cm for an adult: a child's is
  less), the lunge's look from the game's camera in a real rally.
  **Round 5 (2026-11-07, user: "the perspective a bit more tilted, more top down view available; the characters move on
  their own and go near to where the ball will end up, depending on the difficulty not all balls need to be reached; 3
  difficulties, a single game and a tournament mode; more styling, shadows, effects, shaders, without breaking the
  performance").** *The toys run to the ball by themselves* (Wii): the body's steps move nothing any more
  (`BodyToCourt`, `SetWanted`, the assist and `LockBefore` are gone; the PlayArea needs only room for a swing, side 0.3).
  As a shot leaves the other side, `PlanHuman` picks the hitter (the net player volleys a ball within `NetReach` if it
  gets there in time, else the back player after the bounce), sets it off after its reaction (`CourtPlayer.Reaction`,
  `RunAt`) at its speed (`CourtPlayer.MaxSpeed` = `TennisLevel.HumanRunSpeed`), and `Contact.Reachable` says whether it
  makes it (`Reaches`: distance / speed + reaction + `RunMargin` 0.15 s); a ball it can't reach goes by, the toy dives,
  a popup says "S'e arriti!" (no blame hint). After its own shot a team covers the court (`Cover`, `SetHomes`: the net
  player waits `NetOffset` beside the back player, together on its player's `NetSide`). Balls out of reach for a player
  swinging well (`TheDifficulty_DecidesWhetherEveryBallCanBeReached`, the final's strength): Easy 0 %, Medium ~2-3 %,
  Hard ~15 %. *Difficulties and formats*: `TennisDifficulty` Easy / Medium / Hard and `TennisFormat` Match / Tournament;
  everything in `TennisLevel` follows one strength (0 gentlest .. 8 strongest, the old ladder's match number - 1;
  `StrengthFor`: Easy 0 / 0.5 / 1, Medium 2.4 / 3.4 / 4.4, Hard 5.2 / 6.6 / 8 per tournament round; a single match plays
  round 1's strength against a random pair); `WideFrom` now 99 / 0.9 / 0.75 / 0.6 by strength (with the toys running
  themselves the timing is all there is to get right, so the strongest pairs punish the window's last 40 %); the
  computer's error rate returning a serve is 0.35 of its usual (a player who only serves won an Easy match otherwise).
  Seven pairs (14 names: Sara, Arbi, Ema, Dion new, with their own looks in `TennisLooks`; the user should review the
  names). `TennisTournament` (engine-free, `TennisTournamentTests`): eight teams drawn at random, quarter-final,
  semi-final, final; the other pairs' matches decided by chance as the rounds go; lose once and you're out (the rest is
  played out so the bracket has a champion). Cups won counted per difficulty (PlayerPrefs `tennis.cups[2].<d>`, solo and
  together apart), shown on the menu. Balance (`Balance_ByDifficulty`, wins of 10, quarter-final / final): perfect
  10/10 everywhere; good 10/10, 10/10, 10/7; child 9/9, 9/6, 1/0; struggling 5/2, 0/0, 0/0; doing nothing 0.
  *The menu* (`TennisMenu`, on the waiting screen; the remote's ↑ ↓ pick a row, ← → change it, all remembered: players,
  game, difficulty, view): replaced the mode bar; ↑ swaps hands only in a match now. Phases: Waiting (menu) → Intro →
  Playing → MatchEnd → Bracket (a tournament between matches: `TennisBracketView`, hands up for the next) → Results
  (hands up = the same again, an arrow = back to the menu; a won tournament shows the 3D cup spinning with confetti, a
  lost one the bracket). `TennisGame.Continue()` / `TennisMatch.Award()` are test hooks (a tournament played through in
  `Menu_ATournament_TheBracket_TheCup`). *The camera* (`TennisGame.CameraViews`): classic 8.2 m up, 12.6 m behind the
  baseline, 22 degrees down, 34 degrees of view (Wii's: 6.47 / 12.3 / 17 / 32); from above 13 m, 14.1 m, 33, 38; the
  split screen's halves 8.4 / 10.6 / 26 / 46 and 12.5 / 11.5 / 36 / 48; eased into over 0.5 s when the menu changes it.
  *Styling* (`TennisFx`, `TennisStadium`): no real-time shadows anywhere (the scene's light too, so the editor matches
  the box); the sun's shadows as soft shapes on the grass: each toy's body stretched away from the sun as tall as it
  stands (hops and lunges move it), its feet's darker contact, its racket head's, the ball's (one dynamic mesh, one
  draw call: `TennisArt.ShadowAtlas`), and the fixed ones (net with its tape line, posts, the umpire on the chair,
  benches, the walls along the near end and the right side and behind the far one: one static mesh); the court a grid
  (`TennisStadium.Grass`, 2400 vertices) with worn grass baked into its colours (behind the baselines' middles, along
  them, the net players' spots, the service T) and darker at the walls' foot; a world-space grass detail in Tundu/Toon
  (`_WORLD_DETAIL`, the one texture sample the palette took anyway; `GrassDetail.asset` made by the scene builder from
  `TennisArt.GrassDetail`); particles (one system each): stars at a hit, grass and a scuff puff at a bounce, grass
  kicked up when a toy sets off or pulls up, confetti for a won match (a shower for the cup); the ball's glow (warmer
  and bigger after a perfect or power shot), its streak widening with its speed; a won tournament's results show the cup
  in 3D (`TennisArt.CupMesh`: a lathe with handles, gold with gloss on the actors' Tundu/Toon) spinning in front of the
  camera with confetti. Also: a swing up or down misses at once only when it's clearly strong (`VerticalMissSpeed` 3.6
  torso lengths/s; the arm coming back down after a small flick up measured 3.1 in the flick test with glitches and
  missed a ball). **On the box** (docs/hardware.md "Tenis! round 5 on the box"; `box-tennis-gpu.sh -g 300`, new configs
  `nofx`, `noshadows`, `nodetail`): the shadows, particles and glow cost nothing measurable (22.6 fps with and without),
  the grass detail ~0.6 ms; the first menu's IMGUI cost ~13 ms a frame (rounded, shadowed panels and outlined text),
  slimmed to ~4.2 ms like the old screen (waiting screen 28.5 fps uncapped at 300 MHz); a live match (the scripted player
  over Wi-Fi, the hot box at 80.6 °C, the 30 fps cap) 29.7-30.0 fps with 0-1.7 % of frames late. The box runs this build
  (2026-11-07 ~13:45). **Not yet**: the user's play test (the self-running toys' speed per difficulty, the camera views,
  the look of the shadows, the tournament's length), the Albanian (`TennisStrings`: HowTo, AimHint, KeyboardHelp,
  OutOfReach "S'e arriti!", the menu rows "Lojtarë / Loja / Vështirësia / Pamja", "NDESHJE / TURNE", "LEHTË / MESATARE /
  VËSHTIRË", "KLASIKE / NGA LART", MenuHint, StartHint, HandHint, RoundName, TournamentOf, SingleOf, ThroughTo, OutIn,
  Champion "Kampion! / Kampionë!", WonTheCup, TournamentWinner, NextMatch, RaiseForNext, Cups, AgainOrMenu) and the new
  names Sara, Arbi, Ema, Dion, two players trying the self-running toys.
  **Round 6 (2026-11-07 afternoon, the user after round 5: "the second character per team is not needed anymore, remove
  and work the game logic against it; the racket bigger, more like a tennis one with strings stylised, not a ping-pong
  flat surface; many cases where my shot goes outside, what is the logic? I want the upwards moves to count as well, at
  least shoot; horizontal swings depending on the speed should provide the best shot; the right hand's shots left to
  right when the ball comes to the left side are not registered that well").** *Singles* (`TennisMatch.Singles`: Solo
  and Versus; Together stays doubles, its second toy is player 2's): one player a side on the singles court
  (`TennisMatch.HalfWidth` 4.115: targets, in and out, the computer's aims scaled by `WidthScale`), each team's second
  `CourtPlayer` (Players 1 and 3) off the court (`Active` false: never placed, moved, drawn, swinging or volleying), no
  volleys, the back player plays every ball after the bounce. Opponents are single players (`TennisLevel.Singles`,
  `Opponent` = one of the fourteen, `OpponentCount`, `OpponentName`; pairs stay for Together: `For(..., singles:
  false)`); a tournament draws seven of the fourteen (`TennisTournament(..., singles)`, `NameOf`); `TennisLooks.Opponent`
  dresses them; the scoreboard has one chip a side; `TheyWon(them, one)` "Fitoi" / "Fituan". *Why shots went out* (the
  user's log: a Hard single match, strength 6.6): `TennisLevel.WideFrom` sent a hit timed in the window's outer share
  wide: the last 10 % on Medium, 25-40 % on Hard, and the user's hits came -0.53..+0.23 of the window (early), at Hard's
  0.6 edge. Now never on Easy, Medium or Hard's quarter-final, beyond 0.85 from strength 6.5 (Hard's later rounds), never
  a lob or a smash; a mistimed hit is weaker instead (`MistimedFrom` 0.4 down to `MistimedPower` 0.55 of its power at
  the edge: slower, shorter); versus `VersusWideFrom` 0.75 (was 0.6). *The best shot from speed*: `Shot.Power` is the
  sideways speed (3 → 10 torso lengths/s), less when mistimed; perfect (15 % faster, the hardest to return) needs a
  sideways swing of at least `PerfectPower` 0.35 (5.5 torso lengths/s) right on time (it was the timing alone). *Up
  counts*: the racket hand up at a ball in reach lobs it (`KindFor`: vertical share > 0.6; `DepthFor(Lob)` 9.8-10.8 m),
  gentle or strong, never perfect; only a strong swing down (>= 3.6) misses at once (`SwingSideways`: "Lëkunde dorën
  anash ose lart, jo poshtë!"). *Backhands*: the camera side sees them (`swing_replay.py`'s mirror of the detector:
  backswing then stroke 40/40 at 30 samples a second, backhand or forehand), the rules lost them: a swing toward the
  ball's side more than 0.12 s early was the backswing (no hit; the user's sense of the ball's side is the court's, the
  toy's is where it stands), and a rising backhand steeper than 50 degrees was a vertical miss. Now a swing toward the
  ball's side in reach holds the ball (`SwingResult.Held`): a stroke after it hits instead; with none it hits once the
  camera has shown `HeldSeen` 0.1 s past the ball's arrival, from where the ball was met (like any swing that reached
  the game late), its timing kept >= -0.6 (never wide); out of reach it's still the `Backswing`. *The computer*:
  without wide shots a good simulated player won Hard's final 80-4 (a diagnostic: the computer failed ~15 % of its
  shots, the self-running toy ~2 %), so strong opponents now attack a weak ball (`Shot.Power` < `WeakShot` 0.35,
  or a lob) with `TennisLevel.Attack` (0.05 + 0.08 k, at most 0.7): flat, `Speed` x 1.15 + 1.5, into the far corner
  (`HalfWidth - 0.35`); they're steadier (`Return` 0.8 + 0.035 k up to 0.98, `Pressure` down to 0.2, `Error` 0.14 - 0.018 k
  down to 0.02), and the player's toys are slower against them (`HumanRunSpeed` 10.5 - 0.5 k, at least 6.8;
  `HumanReaction` 0.06 + 0.022 k, at most 0.22; static fields `TennisLevel.HumanRunSpeedMin` ... for tuning). Balance
  (singles, `Balance_ByDifficulty`, wins of 10, Easy / Medium / Hard quarter-final and final): perfect 10 everywhere; good
  10 everywhere, Hard's final 87-29 in points; child 10/10, 9/4, 1/0; struggling 3/2, 1/0, 0/0; standing still 0. Out
  of reach for a player swinging well (`TheDifficulty_DecidesWhetherEveryBallCanBeReached`): Easy 0 %, Medium 0 %, Hard's
  final 27 % (its long rallies get to the top pace; a good player's ~2 %). *The racket* (`TennisPlayerView.RacketMesh`):
  `RacketScale` 1.55 → 1.85 (~1.2 m, as long as the toy is tall), a tube frame round the oval (36 x 8), an open throat of
  two arms, 4 mains and 5 crosses ~3 cm thick (drawn) in cream with the court showing between them; a far, low-detail
  toy's has its strings on a pale bed (`Low` swaps the mesh: open strings that small would shimmer); the shadow follows
  `RacketHead`. Tests: EditMode 208/210 (2 explicit skipped); new `Singles_OnePlayerASide_OnTheSinglesCourt`,
  `ABackswing_HoldsTheBall_TheStrokeAfterItHitsInstead`, `AMistimedShot_IsWeaker_NotOut`,
  `ASwingDown_MissesAtOnce_UpLobsIt_TheFreeHandsIsNothing`; the doubles volley tests moved to `TennisTwoPlayerTests`
  (`Together_...`); the 7 Tenis! PlayMode tests pass (practice: 21 hits, 6 of them lobs from the scoop and the swing
  straight up; flicks: 14 hits, 10 glitches ignored; screenshots `tennis_coming.png`, `tennis_bracket.png` with single
  names, `tennis_versus.png`, `racket_*.png`); quick rule tests 63. **On the box** (docs/hardware.md "Tenis! round 6 on the box"): Tenis!'s screen uncapped at a pinned 300 MHz
  30.0-30.2 fps (round 5's, four toys: 28.5), the split screen 26.5 (two toys drawn twice; round 4's four at scale 0.7:
  23.2); a live match (the scripted player over Wi-Fi, the 30 fps cap, 71-72 °C) 29.7-30.0 fps, 0-1 % of frames late; a
  gentle swing straight up lobbed the ball there. The box runs this build (2026-11-07 19:10). **Not yet**: the user's play test (does the
  backhand register now, the held backswing's aim, the lobs, the difficulty without wide shots, the racket's look), the
  Albanian (`HowTo` now singular "Lojtari yt vrapon vetë te topi...", `SwingSideways`, `TheyWon` "Fitoi").
  **Round 7 (2026-11-07 evening, the user after round 6: "too many lob shots, be more lenient; at minimum in all game
  modes vs cpu make the bot hit at least 5 times, after that it should depend on the difficulty; it's not fun to make
  1-hit points all the time").** *Lobs* (their log: 13 of 22 hits were lobs; their swings went up at 70-90 degrees): a
  swing up, tilted or straight, is a topspin drive as fast as the hand (`Swing` keeps its vertical share under 0.5
  unless it's a gentle scoop at least `LobFrom` 0.9 steep; `KindFor` lobs only from there; a perfect shot can be any
  but a lob); the keyboard's W sends a gentle scoop. *The computer's sure first returns* (`TennisMatch.SureReturns` 5,
  `SureRally`, `CpuReturnsThisPoint`; solo and together, never practice or versus): in every point its first five
  returns are sure: it gets to the ball (`CourtPlayer.Hurry`: a quicker speed for that ball, at most `HurryLimit` 18
  m/s) and returns it (no return roll, no error) within the player's reach (no attack, no corner, nothing past the net
  player); the player's toy gets to those balls and to the computer's serve (`_sureBall`: hurried, never "too far"),
  and the player's shots don't go wide; after the fifth the difficulty decides as before. The player's own misses still
  end a point. With every point six exchanges or more, a child's misses weigh more: against the computer the window is
  longer at the gentle end (`TennisLevel.WindowScale` 1.5 up to strength 0.5, down to 1 at 5; versus keeps 1, else two
  good simulated players rallied 250 shots) and the computer's return chance starts lower (`Return` 0.72 + 0.045 k, at
  most 0.98). Balance (wins of 10, Easy / Medium / Hard quarter-final and final): perfect 10 everywhere (2.9-3.8 min a
  match); good 10 everywhere, Hard's final 87-30 in points (6.4 min); a child who swings at every ball (new profile
  "careful child") 10/10, 10/9, 5/0; the child who lets one ball in ten go by 6/4, 2/1, 0/0; struggling 0 everywhere
  (13 points won of 93 on Easy); standing still 0. Matches got longer (a good player's 3.3-4 min, were 1.6-2.8).
  New test `TheComputer_ReturnsTheFirstFiveBalls_OfEveryPoint` (every difficulty, solo and together: a point the player
  wins comes after at least five returns; one they lose before that is their own miss, never a ball out of reach or a
  shot out). Tests: EditMode 209/211 (2 explicit skipped), the 7 Tenis! PlayMode tests pass (the versus test now
  checks that only whoever's turn it is serves: player 1 had won their game 4-0 and player 2 served the next, which the
  old check called wrong), quick rule tests 64. Their round-6 log replayed through the new rule: 1 lob of 20 hits
  (was 12). **On the box**: a scripted live match 29.7-30.0 fps, 0-1.7 % of frames late; the box runs this build
  (2026-11-07 20:00). **Not yet**: the user's feel of the sure rallies (five may be too many on Easy for a
  small child, too few on Hard), whether swings up now feel right as drives.
  **Round 8 (2026-12-06, the user: "start with analyzing tennis, and making our tennis game feel better by studying the
  wii sports physics" on their own disc, `Wii Sports + Wii Sports Resort (USA).iso` in the repo root, gitignored).**
  Read with Dolphin's DolphinTool, Ghidra 12.2 and the Gekko CPU from the GameCube loader extension: **docs/wii-tennis.md**
  (the method, every number, what was taken; the extracted and decompiled files stay in `D:\WiiStudy`, the tools in
  `D:\Tools`, nothing of Nintendo's in the repo). Wii's tennis: decimetres, 240 physics steps a second, gravity 12.44
  m/s², air drag (29 % of the speed a second), spin decaying 70 % a second, a Magnus push that builds up only as the ball
  nears the net (topspin dips after it, never into it; a slice's lift turned mostly into speed: it skids), bounces as an
  impulse (restitution 0.75, friction 0.2 of the fall's speed: the ball comes on), rally shots from a designed table
  (distance from the net x power x drive-to-lob x contact height: drives 22-34 m/s clearing the net by ~0.6 m, crossing
  in 0.8-1.4 s; power is depth), serves by the contact height (the rocket serve at the toss's top 2 %), the racket a
  swept arc 0.5-2.5 m round the player, the computer's skill 2 x the player's rating. **Tenis! now flies its ball like
  that** (`BallPhysics`: gravity, drag, spin decay, the Magnus push with its net ramp, the bounce's friction; gravity and
  drag integrated exactly per step; `Aim` a drag-aware solver flying the same steps; restitution **0.68**, a grass court's:
  at Wii's 0.75 our slower, loopier balls came up to 1.7-2.1 m behind the baseline), **launch speeds per kind**
  (`TennisMatch.LaunchSpeed`, fitted with `tools/tennis/wii_ball.py calibrate` to reach the other player when the old
  flight did at pace 1, times `Quicker` 1.05): a ball leaves quicker and arrives slower, flies lower (a 13 m/s rally ball
  peaks at 3.5 m, was 3.9; topspin 3.7, was 5.7) and is met at 0.5-1.5 m (was 0.35-1.05); **the rally's pace**: below 1
  the pace-1 arc in slow motion (gravity then ~Earth's), above 1 the ball really hit harder, flatter (before, the pace sped
  up time at every pace: at the top pace the ball fell at twice gravity; as a harder hit only, the slow start was a 6.7 m
  moon ball). Balance kept: a ball the toy would reach with less than 0.05 s to spare goes by (`ReadyBefore`; the slower
  balls after the bounce let toys a step late reach Hard's balls), the together mode's net reach 1.5 m (was 1.7: lower
  arcs gave the net toy as many balls as the back toy), a ball that bounces twice before the camera has shown its window's
  end counts as missed. Balance (`Balance_ByDifficulty`, wins of 10 E0/E2/M0/M2/H0/H2): perfect 10 everywhere; good 10
  everywhere, Hard's final 82-19 in points (was 87-30); child 5/4/3/1/0/0 (was 6/4/2/1/0/0); careful child 10/10/10/9/7/0
  (was 10/10/10/9/5/0). Tests: EditMode Tenis! + Volejboll! 98/98 in Unity (new `WiisFlight_DragSlows_TopspinDipsPastTheNet_SliceSkids`,
  `TheBounce_KeepsMostOfTheFall_AndComesOn`, `APacedBall_BelowOne_FliesTheSameArcSlower_AboveOne_IsHitHarder`; the aim test's
  swings 0.25 s early / 0.15 late), quick runner 67; PlayMode `TennisGameTests` 7/7. `Aim` now solves numerically: ~0.35 ms
  a shot on the PC. **On the box** (2026-12-06 ~20:03 box time; `builds/android/Tundu-2026-12-06-wii-ball.apk`, the one
  before is `Tundu-2026-12-05-kart2.apk`): a live Hard match with the scripted player over Wi-Fi 30.0 fps, 0-0.3 % of
  frames late, worst frame 33-34 ms at the hits (50 ms once, at the match's end), main thread 9-11 ms, 57 °C, no errors.
  **Not yet**: the user's feel of the new ball on the TV.
  **Wii's feel in our style (2026-12-07, the user: "match with our own style, their vibe and feel, for example animations
  and graphics")**, from the disc (docs/wii-tennis.md: the forehand's keyframes, the effects' list, the sound list): the
  swing's held finish (`TennisPlayerView.HoldSeconds` 0.22, the body turning on `HoldTurn` 0.45), a split step as the other
  side hits, bounce marks that stay 1.8 s (`TennisFx.Mark`), sweat from the 10th hit of a rally (`TennisFx.Sweat`), the
  crowd's "ooh" (rally hit 8, then every 6; a ball within 0.35 m inside a line) and applause after rallies of 8+, a camera
  punch on power serves and smashes, and **no music during play** (Wii has none; `TennisGame.MatchMusic` false brings it
  back): a crowd murmur bed instead. New sounds `tennis_ooh`, `tennis_clap`, `tennis_crowd` (tools/music/sfx.py). PlayMode
  practice test adds `tennis_mark.png`, `tennis_sweat.png`. Tests: EditMode 67, PlayMode 7. On the box
  (`builds/android/Tundu-2026-12-06-wii-feel.apk`, the box runs it): a live match 30.0 fps, 0 % late, main 9-10.5 ms,
  no errors; a 30 s screen recording shows the marks. **Not yet**: the user's look and listen on the TV (the murmur's
  level, whether they miss the music in play).
  **Round 9 (2026-12-25**, the user: "improve the tennis game wherever you can without making drastic changes. multiplayer is a bit slow, some shots are not triggered, the left to right swing
  isnt working, it should be faster, there is a bug where it looks inside bounds but it says outside"). **Read this first; what the rounds above say about backswings, `HeldSeen`, `VersusWideFrom` and the court's lines is changed here.**
  (1) **"Looks in, called out" was real**: in singles a wide ball came down 0.5-0.65 m past the singles line, inside the doubles alleys the court still showed (all 78 of 78 in a versus bench). Now the alleys are drawn only for Together (`TennisStadium.ShowDoublesLines`)
  and a ball called out lands at least 0.8 m past the side line, 1.4 m past the baseline (`TennisMatch.WideBy`, `LongBy`).
  (2) **Swings that weren't seen, or late**: the detector waited for a move's fastest moment and threw the quickest strikes away as glitches; and the rules gave a ball up while a move was still being looked at. `SwingDetector.Quick` (**only Tenis! switches it on**: Volejboll! and
  Shpata! read as before, their tests' numbers are the same) tells a clear stroke from the raw samples while the hand still moves; a jump home after a glitch is none (`JumpHome`). `SettledUntil`: the rules hear how far every swing has been told, no longer the newest picture's time.
  Simulated arms: told 165 -> 60 ms after the hand's fastest moment with one player, 235 -> 90 with two; full swings in time that hit 96-99 -> 99-100 % / 88-96 -> 99-100 %. The user's own strikes (boxing recordings, 299): found 79 -> 84 % at one player's rate, 66 -> 81 % at 15 pictures a second.
  False strong swings on the routine clip against the heavy teacher: lite 1 -> 2, full 0 -> 0; on the boxing clip 4 -> 9 beside 21 more real ones. Small flicks with two players are still lost ~8 % of the time, as before.
  **Real left-to-right strokes are hardly tested**: the recordings (boxing) hold only 15, 9 of them found (8 before); in the other six the pose model itself was unsure of the hand. A recording of the user playing tennis (ask first) is what would tell more.
  (3) **Left to right**: any strong sideways swing at a ball in reach is a stroke now, whichever side of the toy the ball is on (a move toward the ball's side counts as the racket going back only if it is weak or comes more than `StrokeWithin` 0.16 s before the ball: longer made a wind-up the
  hit and cost a good player Hard's final, measured), and **the toy swings the way the hand went** (left to right = a right-hander's backhand; 36-42 -> 92-100 % of strokes; with a hard wind-up right before the stroke only 40-55 %: the wind-up is then often taken for the stroke). `HandSide` (new, engine-free): the side the player holds their racket hand on while the ball comes: the toy's racket goes back
  there and, with time, the toy runs so that the ball passes on that side; else the racket reaches across (`TennisPlayerView._across`). An early ball is pulled the way the hand went. A hand's way back within 0.28 s of a hit is part of it (`SameStroke`).
  (4) **Two players play quicker**: `TwoPlayerQuicker` 0.17 (more a hit, at most 0.3) on every ball's pace (hit to hit in versus 1.08-1.22 -> 1.05-1.08 s), pauses between points 0.8 x, the swing's window 1.2 x; `VersusWideFrom` 0.65 of that longer window is about the moment it was. One player: the pauses a little shorter, the balls as quick as before, the balance nearly the same (a simulated good player loses 30 instead of 27 % of the points in Hard's final).
  **Check a change with `tools/motion/tennis_bench/bench.sh [loop|real|calls]`** (the game's own C#, half a minute: simulated arms through camera, detector and rules; the user's recorded strikes; where balls called out land; `TENNIS_SET=Field=value,...`, `TENNIS_FROM=<older Scripts>`) and `false.sh <run> <teacher>` (false swings).
  **Tests** (2026-12-25): quick runner 79 (`T=unity/MoveItGames/Assets/Games/Tennis; tools/logic-tests/quick/run.sh -- $T/Scripts/{SwingDetector,HandSide,TennisBall,TennisLevel,TennisMatch,TennisScore,TennisTournament}.cs $T/Tests/Editor/*.cs`; new `TennisStrokeTests`),
  Unity EditMode 231 (Tenis!, Volejboll!, Shpata!, motion, Common), PlayMode `TennisGameTests` 7 (new pictures `racket_across_*.png`: the reach across, both ways); from the command line `unity/captures/tennis-20261225/unity.sh edit|play [filter]|apk`.
  **Not yet**: the TV box (it wasn't on the network: nothing measured there; `builds/android/Tundu-tenis-1.apk`, the main folder of 2026-12-25 13:20 with every game as it was there (in MuMu it serves and rallies by the keys without an error: `mumu.sh <apk>`), waits for the user's yes), the user's play test (above all with two people: is it quick enough now, does left to right feel like their hand, do moves of the hand between strokes hit by themselves). If two players are still slow: `TwoPlayerQuicker`; if hands hit by themselves: `SwingDetector.QuickSpeed`. No new Albanian.
- **Two players (2026-11-05, user: "make a 2 player system; see the box's components and power; optimize to handle 2
  people if possible; evaluate; make tennis the first 2 player game, played like the Wii tennis version").** Details in
  docs/hardware.md "Two players on the X98K Pro". **The evaluation**: the RK3566 has one NPU core; two people = two
  landmark runs in a 33 ms frame. `pose_npu_test --people 2` (box idle, app paused): lite both every frame 28.0 ms of
  NPU thread a frame (max ~35 fps), full 35.5 ms (can't keep 30); in a game each lite run is 15-19 ms (memory bus), so
  both-every-frame doesn't fit beside a 3D game. And the box is already at its heat limit with one player: Tenis! with
  one real player at 83 °C ran 24.5-27.7 fps, GPU throttled to 200-400 MHz at 94-100 %, NPU 40-48 %: **the GPU, not the
  NPU, limits Tenis!**. **Decided: the NPU's landmark runs are a shared budget** (`BoxGraphics.Settings.TwoPlayerRuns`,
  30 a second: the two take turns, each ~15 poses a second, the NPU exactly as busy as with one player); the camera-clock
  interpolation draws them smoothly (~33 ms more lag than 30 Hz). **The engine** (`pose_npu.cpp`, `pose_npu.h`): up to
  `kMaxPeople` 2 tracks (crop box + MediaPipe's filters each, a stable track id), the detector's weighted NMS returns
  every person (not just the best), new people only where nobody is followed (`SamePerson`: hip centres within 0.4 of
  the smaller body's alignment distance; MediaPipe's IoU > 0.5 would merge two people side by side), duplicates dropped
  (the newer track), the detector looks for a missing second person every 0.5 s (a 45 ms frame then), `Schedule` = the
  budget (token bucket, taking turns, one person never waits), `SetPeople(max, rate, twin, keepTrack, bench)`: keep =
  the track that stays when dropping to one, twin = one person's landmarks twice (their cost), bench = fixed crops run
  as if people (cost with nobody in front: PerfLab `npubench`). JNI packs a frame of up to 2 people
  (`pose_npu_jni.cpp`); Java `NpuPose`, `Pose` (now people), `PacketWriter` (`tid`), `PoseEngine.setPeople` (MediaPipe
  fallback: `setNumPoses`), `MotionService.setPeople`. **Protocol** v1.1 `people[].tid` (docs/protocol.md). **SDK**:
  `BodyTracker` matches by `tid` first (a packet may carry only one of two people), then nearest pairs first (globally,
  not body by body), never across two live tracks; `PlayerSlots` (new, engine-free): player 1 = whoever stands on the
  left (re-sorted while waiting, locked in a match, a newcomer takes the free number), each one's calibration, lateral
  offset, hands-up "ready", placement, `TooClose` (< 1.4 torso lengths apart); `AndroidMotionService.SetPeople`
  (`PeopleOverride` for PerfLab), `BoxGraphics.Apply` asks for one person on every scene load. **Tenis! for two**
  (`TennisMode`: Solo, Together, Versus; Wii checked: MiiWiki/GemuBaka): **the remote chooses the game** (since
  2026-11-06; before, two people in view switched it): three cards at the bottom of the waiting and results screens
  (`DrawModeBar`: 1 LOJTAR / KUNDËR / BASHKË, names only, narrow enough to clear the skeleton mirror; the two-player
  screens describe the chosen game at the top), ← → cycles (`ChooseMode`, `NextMode`, PlayerPrefs `tennis.mode`; only
  solo without a camera service); in a two-player mode a card each on their side, both raise their hands (or OK once
  `BothCanPlay`) = start, one alone with raised hands plays solo after `JoinWait` 4 s if nobody else is there
  (`Tracker.SetActive`). **Versus**: singles since 2026-11-07 (Tenis! round 6; before, each player moved both toys of a
  doubles team), the screen split down the middle (player 1's half on the left, where they stand; each half from
  behind its team: `splitFov` 46, `splitHeight` 7.4, `splitBack` 10.6, `splitPitch` 22; a second camera made at runtime;
  the stadium's mirrored near end shown only then: `TennisStadium.ShowNearEnd`), scoreboard across the middle, calls in
  both halves, hints in the player's half; points can end on mistakes: `TennisMatch.VersusWideFrom` (0.6 until round 6,
  now 0.75: two good simulated players' longest rally ~50 shots a match on Easy's toys; 0.6 gave ~26, none ~200), no
  ladder (one match, rematch with hands up). **Together** (the only doubles since round 6): one
  toy each against the ladder, they change places every game except that whoever's turn it is to serve plays from the
  back (player 1 serves first; the net player's reach `TogetherNetReach` 1.7 m: else it got one ball for five of the
  back player's), a call when they change places, its own best (`tennis.best2`). Player 2 is a sky-blue headphones kid
  (`TennisLooks.Player2`, `Partner2`; nobody on the ladder wears sky blue). Each player's own swing detector, hands,
  handedness (J swaps player 2's), hints; a swing hits only a ball coming to that player's toy
  (`TennisMatch.Swing(slot, ...)`), the end of a point waits for the receiving player's camera (`SawUntil(slot, ...)`).
  Two players step 0.75 torso lengths to the court's side (solo 0.9: they share the room). The rules refactor kept solo
  identical (the balance table's numbers unchanged to the decimal). Tests: `TennisTwoPlayerTests` 9 (versus and
  together: own toys, own balls, the camera wait, whole matches between simulated players), `PlayerSlotsTests` 6,
  PlayMode `TwoPlayers_Versus_...` and `TwoPlayers_Together_...` with `fake_sender --script tennis_duo --alternate`
  (two scripted people, one per packet with track ids, like the box): screenshots `tennis_two_waiting.png`,
  `tennis_versus.png`, `tennis_together.png`. PC: `main.py --num-poses 2`. **Measured on the box** (`tools/dev/box-two.sh`
  with PerfLab `npubench=1`: fixed crops run like people, nobody needed; the box at 83 °C): one person 26.8 fps, two
  taking turns **27.2** (no cost), two at 45 runs/s 23.3, both every frame 24.0 (only ~23 poses/s each), **split screen
  21.6** (the four chibis drawn twice are all of it: hidden 27.0; the crowd hidden 24.2; scale 0.65 23.7). Done after:
  the crowd's heads 6 x 4 (was 8 x 5), the split screen at render scale 0.7 on the box (`Settings.SplitScale`,
  `BoxGraphics.SetSplit`): split **23.2 fps**, one view 27.3 (re-measured; since 2026-11-06 the split screen uses
  Tenis!'s screen scale 0.75 instead, not measured with two players yet). The box runs the build of 2026-11-06 21:57 (Tenis! round 4: the glitch-proof swing detector, gentle flicks, the
  smaller toys with bigger rackets reaching into the ball; on the box Tenis!'s waiting screen ran a steady 30 fps, no
  errors; not played yet). PerfLab also has `split=1` (`PerfSwitches`: Tenis!'s split screen
  without two players).
  **Round 2 (2026-11-06, the user after playing with a second person: "lower the quality of the graphics a bit in 2
  player mode and do more general optimizations; make 2 player mode selectable by the remote; when 2 people get close
  to each other then separate, the assignments change (I went from p1 to p2)")**. The swap: a track's next crop slid onto
  the other person, both tracks followed one person, `DropDuplicates` ended the newer and the survivor kept the wrong
  id. Fixed twice: `pose_npu.cpp` `Follow` ends a track whose next crop lands on another live track's person (the older
  keeps it, the detector finds the other again), and `PlayerSlots` makes a number a side of the room during a match
  (bodies the wrong way round by > `SideMargin` 0.3 torso for `SideSwapAfter` 0.25 s change slots, each slot keeping its
  calibration; `SideSwaps` counts). Graphics: a **low-detail chibi** (`art/chibi/build.py -- --low --ao --export` →
  `Chibi_Low.fbx`, `kit.LOW_DETAIL` 0.6 via `kit.lod()`: a dressed chibi 13.4k triangles instead of 33.6k), `Chibi.Low`
  (a second skinned mesh on the same bones, built on first use, bones matched by name), Tenis! draws the far team low
  always and all four low in the split screen (`TennisGame.ApplyDetail`, PerfLab `chibi=full|low`); spectators' hair is
  the top of their head (`PartMesh.Add(..., top, topFrom)`, one ball instead of two), tree crowns 12-segment balls
  (`PartMesh.Ball`). **Not measured on the box yet** (the run was cut short by a restart from the remote's power menu
  during the warm-up; docs/hardware.md "Two players, round 2" has the commands). **Not yet**: two real people trying the
  fixes (crossing, standing close), a low-detail chibi in other games, the user's review of the new Albanian
  (`TennisStrings`: SoloMode "1 LOJTAR", VersusMode "KUNDËR", VersusModeSub, TogetherMode "BASHKË",
  TogetherModeSub, ChooseMode, StandStill, RaiseYourHands, Ready, StepApart, WaitingFor, PlayingAloneIn, ComeBackPlayer,
  HoldStillPlayer, Us, UsVersus, PlayerVersusPlayer, WeWon, Won, SwapPlaces, AtTheBack, Hits, PerfectShots, Rematch).
- **Volejboll!'s look and feel made anew (2026-12-25**, user: "do a polish of the voley game, it currently looks and feels very ai made"). **Read this first**; the next bullet is the rules' history: the moves, the
  block-or-receive choice, difficulties, tournament and modes are still as it says and **`VolleyMatch`, `VolleyMoves`, `VolleyLevel`, `VolleyScore`, `VolleyTournament` weren't touched**; its chibis, Sporte!'s beach, IMGUI
  screens, words on discs and the "view" row are gone (`D:\Backups\volley-chibis-2026-12-25`, git up to bbcd27f).
  (1) **The people: `art/volley/players.blend`, the user's to change by hand** (`art/volley/README.md`; `players.py` made them): eighteen plain Mii-like players in vests and shorts (the player in the red cap, the girl with the ponytail,
  player 2's yellow pair, the seven opponent pairs by name) and the umpire, one body, one skeleton, five looks each on `volley_faces.png`; every one has a plainer twin (` Far`: the far side, both sides on two halves). A figure is one
  skinned mesh posed by code (`VolleyFigure`, `VolleyPlayerView`: receive, set, the bow and the swing, tip, block, dive, serve, a high five, glad and sorry), hands on the ball at the touch; **the player's own wrists move the arms of the
  one who plays the ball** until it is there (`VolleyArms`).
  (2) **The beach** (`art/volley/beach.py`, `run.sh --beach --export`, 12 s): a bay with hills and sails, parasols, a straw bar, palms, people on towels who look on and cheer; its light is worked out beforehand; the sea and the far things move at the
  corners. No lamp, no shadow map, no post: everybody reads one picture of a ball of light (`Tundu/Volley*` shaders), shadows are their own meshes laid flat. A tournament's three rounds are morning, golden hour, sunset (`VolleyStage.Hour`).
  (3) **The screen** (`VolleyHud`, `tools/volley/hud.py` -> `volley_ui.png`, `VolleySheet.cs`): two score tiles, the ball beside who serves; **a small white person shows the move wanted until one has done it**, two of them the choice at
  their hit (hands up / low, the seen one bigger), "!" over a smasher on Easy; one word when something is decided. Three menu rows with pictures, the bracket as faces. No scoreboard names, no hints in words but "step apart".
  (4) **The camera** (`VolleyCamera`) low behind the team, closer as a ball is set, at the net when the others set theirs; shots for the title, before a match (two people: each pair in its half) and the winners. A touch = a thin ring and a short
  held moment (`VolleyFx`, one mesh), sand from the feet, prints of the ball. Without a camera the pilot (`VolleyPilot`) plays the title's match.
  (5) **Sounds**: 22 of its own (`tools/music/volley_sfx.py`), the sea and the people under the match, no music in play; the title keeps `volley.ogg`.
  Drawn places = the rules' x 0.86 across, x 0.74 along (`VolleyStage`). `BoxGraphics` "Volley": 60 fps, 0.7 of the screen (two halves 0.55), lite, `Power.Quick`.
  **Tests**: the quick rules 31 (as below), PlayMode `VolleyGameTests` 4 (port 5022; `fake_sender --script volley | volley_duo --alternate`; `game_*.png`) and `VolleyPicturesTests` 4 (every screen, every move, strips of eight pictures of
  each move from beside the player: look at those after changing a pose), all into `unity/captures/volley`. From the command line there: `unity.sh scene|play [filter]|edit|apk`, `sheet.py out.jpg <names>`. Remake the scene and its
  materials with *MoveIt -> Build Volley Scene* (`Editor/VolleySceneBuilder.cs`; art import `Editor/VolleyArtImport.cs`). PerfLab: `scene=Volley`, `autoplay=1`, `mode=versus|together`. Made in the worktree `D:\Projects\moveit-volley` (branch
  `volley-polish`, nothing committed), copied back.
  In MuMu it plays by itself, one picture and two halves, without an error and looks as in the editor (`unity/captures/volley/mumu.sh <apk>`).
  **Not on the box yet**: `builds/android/Tundu-volley-1.apk` waits for the user's yes; its frame rate, heat and delay there are not measured (first: the match, two halves; the levers are the beach's corners, 0.7 of the screen).
  **Not yet**: the user's and a child's play test (is the far hitter's bow against the soft hand readable on the TV, are the small figures enough of a how-to, do the arms feel like theirs), the sounds by ear (only measured), the Albanian in
  `hud.py` ("Bashkë", "Kundër", "Ndeshje", "Turne", "Bllok!", "Fitoi e kuqja!", "Fitoi e verdha!", "Gjysmëfinalja").
- **Volejboll! (game 9, 2026-11-07/08, user: "update the volleyball game: take the tennis game changes, align it: the
  difficulty modes, effects, vs and together modes with 2 people; not time based / quick event based: two hands up raise
  the ball for another person, one hand hits it to the other side, the arm's speed is the hit's speed; to defend the
  player must do another movement (not sure what the model reads reliably); on tennis the hits in 2 player mode are
  processed slower, take that into account").** It replaced Sporte!'s volleyball (a ring closing on the ball, any arm
  move at the moment: deleted with its tests; Sporte! keeps the 100 m and football) and is a game of its own like
  Tenis!: its own home tile (nine tiles now), scene `Games/Volley/Volley.unity`, assembly `MoveIt.Games.Volley` (it
  references Tenis!'s for `SwingDetector` and `TennisArt`'s drawn-in-code cup, dot and shadow atlas, and Sporte!'s for
  the beach venue, `Daylight`, `Fans`, `SportsBalls`). Beach volleyball two against two with **the chibis**
  (`VolleyPlayerView`, `VolleyLooks`: tees and shorts; the player's team red, player 2's sky blue, each computer pair its
  own colour) on Sporte!'s beach, **a children's net at 1.5 m** (the chibis are 1.52 m, big heads, 0.34 m arms: the venue
  was rebuilt by `art/sports/venues.py` with `NET_H`; the set is met over the head, the spike at the top of a ~1.1 m
  cartoon jump, `VolleyMatch.SetHeight` / `SpikeHeight`).
  **The moves** (`VolleyMoves`, engine-free, on the camera's raw samples, a median of three per wrist): **both hands
  together low in front = the receive** (the defend move: both wrists 0.3 torso lengths below the shoulders, at most 0.5
  apart, in front of the body; arms hanging are ~0.7 apart), **both hands up = the set** (both wrists 0.3 above the
  shoulders), **one hand's quick move = the hit** (Tenis!'s glitch-proof `SwingDetector`, one per hand, any direction;
  not when the other hand moved along (a pose being made: `StillShare` 0.7), not steeply up (`UpLimit`: the wind-up)).
  A pose counts after 3 samples in a row. Why the receive is "hands together low": it's the real move (Kinect Sports used
  it), shoulders and wrists are what the model gives best, and it's held, not timed; a crouch was the alternative (the
  most reliable joints) but a jump's knee dip reads as one. Measured on simulated arms with the box's glitches (2 a
  second, a hundred times its usual rate): 0.17 false hits a minute at 30 samples a second, 0.42 at 15, a pose for 0.8 /
  1.8 % of the glitches (only when two come back to back; a pose only ever helps), a held bump stays held 90-94 %.
  **The rules** (`VolleyMatch`, engine-free, tested; positions as Tenis!'s: x across, z toward team 1, the net at 0): the
  toys run to the ball by themselves (the difficulty's speed, a dive covers the last 1.2 m); three touches a side, the
  toys taking turns: a free ball, a tip or a serve coming over the net is received **only with the bump** (both hands
  up or one hand at it = "Gabim!", a shank out), the bump sends it to the teammate by the net, **both hands up set it**
  for the first toy (a bump
  there sets it too, less well; one hand pushes it over), the set comes down at the net and **one hand spikes it** as fast
  as the hand went (`SpikeSlow` 9 .. `SpikeFast` 19 m/s; strong and on time = "Smesh i fortë!"; a pose there just pushes
  it over softly). The player's hits always clear the net and land in (into the open court, the swing's side leans it).
  One player plays both of their team's toys; two players together a toy each (player 1's covers the left half: the ball
  to your half is yours to receive, your partner sets it, you hit it); versus each plays their whole team. **Not timed
  like a quick-time event**: a pose counts if seen any time from the previous touch until the ball arrives (+0.15 s), so
  players get ready early; a hit counts from 0.65 s before to 0.25 s after (scaled up to 1.4x on Easy). The best move for
  the touch wins (`Priority`: bump at the receive, set at the second, hit at the third), a pose held on from the last
  touch isn't a new move (it must be let go 0.25 s and taken again: `PoseGap`). **The camera's lag** (the user's tennis
  point): a pose seen before the ball arrives is played at once (no lag at all); the set is floaty (0.4 g) and **its top
  is where the hit meets it**, so a hit the camera reports 0.2-0.3 s late still finds the ball ~0.1 m lower; a ball with
  no move yet waits for the camera (`SawUntil`, the reader's `Settled`), then is played from wherever it is (a "Shpëtim!"
  save from low down). Two players (each seen ~15 times a second): the ball 0.88x as fast, the late windows +0.1 s, the
  wait for the camera longer (`TwoPlayerPace`, `TwoPlayerLate`). Tested at 15 samples a second (sims and the reader).
  **The defence is a choice at the moment of the other side's hit** (2026-11-08. The first fix for the user's "the
  player can keep the hands together before the ball is shot" made the bump count only after their hit; the user: "not
  good: at the moment the ball is shot the player chooses between low hands save or high hands block on the net;
  depending on the type of shot the chosen save is correct or wrong; search alternatives, evaluate, implement, don't
  ask". Researched: Kinect Sports blocks with both arms up at the net when they spike; Switch Sports' block stops a spike
  and sends it back, a lob or an early hit goes over it; Sports Champions' volleyball was criticised for prompting each
  action, which takes the challenge away. The user's idea is the real block/dig choice and was kept, made fair by tells.)
  As a team sets up its hitter at a player's team (`VolleyMatch.Coming`, a `Threat`), the player shows **both hands up =
  block** (the set's pose) or **hands together low = receive**; the pose the camera saw at `Threat.DecideAt` =
  `BlockLead` 0.15 s before the hit (+0.1 with two players) is the choice (`ChoiceAt`: held then, within 0.3 s; the
  computer's hitter hangs at the top of its jump up to `DefenceWait` 0.2 s for the camera's news). The attack decides what
  was right (`Attack`): a **smash** is stopped only by the block (off the blocker's hands straight back down into their
  court: "Bllok!", the player's point, `Touch.Block`, `PointReason.Block`; received low it flies off the arms: "Shumë i
  fortë!", `TooHard`; nothing: it lands), a **tip** (soft, over the block, short) goes over a block ("Mbi bllok!",
  `OverBlock`, their point) and is received low (a tip read right is always reached), a **free ball** (no jump: a push, a
  serve) is just received, any time before it comes. The computer decides at its set (`PlanCpuAttack`): the first
  return of every rally a free ball, then free balls `VolleyLevel.FreeBall` of the time (0.42 the gentlest .. 0.12), else
  tips (`TipShare`: none on Easy, 0.13 Medium's first round .. 0.4) or smashes; its attacking set goes high and comes down
  to the hitter's jump (`SetAbove` 0.75 .. 0.3 m: ~1.4 s from the set to the hit against the gentlest pair, ~1.1 s the
  strongest; a set topping out at the hit gave 0.4-0.7 s, too little for a child). **How it's read** (`TellAt`): the
  hitter's look from the set (a smash: the arm drawn back high, a big jump, a whoosh; a tip: the hand forward, a little
  hop; a free ball: hands up, no jump), on Easy also a red "!" over a smasher (`ShowTell`); on Hard 40-50 % of the tips
  are disguised, looking like smashes until `TellBefore` 0.65-0.5 s before the hit; from Medium the pair reads the player
  (`Adapt` 0.3-0.35: tips up to that much likelier against a player who keeps blocking, `BlockRate`). Over the toy that
  would block, two discs show the choices (BLLOKO / PRIT), the one the camera sees lit; the PRIT icon never shows for a
  smash. Versus: a player's hit at the third touch is a smash, or a tip when gentle (`TipPower` 0.3), and the other
  player chooses as it comes; together: the defender is the player whose half the hitter attacks (their toy blocks).
  **Like Tenis!**: `VolleyMenu` (1 LOJTAR / KUNDËR / BASHKË, NDESHJE / TURNE, LEHTË / MESATARE / VËSHTIRË, KLASIKE / NGA
  LART; remembered under `volley.*`), `VolleyLevel` (strength 0..8 per difficulty and round: dig chance, pressure, attack
  speed, aim into the gaps, the attack mix and its tells (above), errors, serve speed, the player's toys' run speed and
  reaction, the pace, the window scale), `VolleyTournament` (eight pairs, the bracket `VolleyBracketView`, the 3D cup, cups per difficulty
  `volley.cups[2].<d>`), the rally's pace rising each time the ball crosses the net, **the computer's first two returns
  of every rally are sure** (`SureReturns` 2: it digs everything and never errs; each return of the player's takes three
  moves, so two is about Tenis!'s five hits; since 2026-11-08 only the first is a free ball: with two the computer hardly
  ever attacked a good player), Versus with the split screen (each half behind its team), `VolleyScore` (rally scoring, first to 7 with two
  clear, at most 10). Effects (`VolleyFx`, Tenis!'s approach: no real-time shadows): the sun's shadows as one mesh, the
  ball's shadow straight below it (where it comes down) and slanted, stars at touches (warm for spikes), sand splashes,
  sand kicked by runs, landings and dives, confetti, the ball's glow and trail; the crowd cheers points. An icon over the
  toy the ball comes to shows the move it wants (`VolleyArt.MoveIcon`: hands low, hands up, one swinging; "PRIT /
  NGRIJE / GODIT"); the waiting screen teaches four moves (receive, set, hit, block) and the defence's rule. Keys without a
  camera: ↓ receive, ↑ set / block, space / OK hit.
  Music `volley.ogg`, existing sounds (`sport_bump`, `sport_volley`, `sport_thud`, `sport_net`, `sport_whistle`, ...).
  Balance (`Balance_ByDifficulty`: simulated players with the camera's lag, reaction times (0.2 s perfect / 0.3 good /
  0.45 child / 0.55 struggling) and a read of the hitter's look (`VolleySim.ReadSkill` 1 / 0.92 / 0.85 careful child /
  0.75 child / 0.6; a disguised tip switched to only if quick enough), wins of 8 at Easy / Medium / Hard first and last
  round): perfect 8 8 8 8 8 8, good 8 8 8 8 8 7, a careful child 8 8 8 8 7 6, a child who lets 7 % go by 5 5 2 0 0 0,
  struggling 0, standing still 0; **the user's trick, a good player who always defends with the hands low, 1 1 1 0 0 0**;
  one who always blocks 8 8 7 4 1 0 (Easy never tips; on Medium's first round it concedes 32 points where reading
  concedes 7); 1.8-3.3 minutes a match. Balls out of reach for a good player: 0 % (a smash is the block's, a tip read
  right is reached). Tests: `ASmash_IsStoppedOnlyByTheBlock_ATip_OnlyByTheReceive`, `TheBlock_IsWhatThePlayerShowsAsTheHitterHits`
  (hands up until 0.04 s before the moment of the choice block, from 0.02 s after don't, with a 0.17 s camera lag at 15
  samples a second), `TheAttacks_ByDifficulty_EasyNeverTips_HardDisguisesAndReadsThePlayer`,
  `Versus_AStrongHitIsASmash_AGentleOneATip_TheOtherPlayerDefends`. **Not yet**: the user's play test (above all: can
  they read the far hitter's look in time on the TV, the drawn-back arm against the hand forward; is ~1.1-1.4 s from the
  set to the hit enough for a child; is "hands up as the hitter swings" right with the box's camera lag), the Albanian
  (`VolleyStrings`: HowTo, HowBump "Duart bashkë poshtë: prit topin", HowSet, HowHit, HowBlock "Kur hidhen për smesh: dy
  duart lart, blloko", HowDefend, Bump "PRIT", Set "NGRIJE", Hit "GODIT", Block "BLLOKO", Blocked "Bllok!", OverTheBlock
  "Mbi bllok!", TooHard "Shumë i fortë!", TipCall "Fintë!", BlockHint, TipHint, Blocks "Blloqe", ReceiveHint, SetHint,
  HitHint, ServeHint, Save "Shpëtim!", Wrong "Gabim!", FirstTo, TogetherModeSub, KeyboardHelp, ...), the pairs' names (`VolleyLevel.Names`: Drita, Ilir, Besa, Arben, Jona, Luan, Rina, Altin, Dea,
  Erion, Kejsi, Bledi, Ana, Driton), the split screen's frame rate on a hot box. **On the box** (2026-11-08, docs/hardware.md
  "Volejboll! on the box"): the waiting screen 29.6-30.0 fps, a live match with the scripted player over Wi-Fi 29.1-30.0
  fps (0-2.7 % of frames late) at 80-82 °C, the split screen 25.7-27.4 at 82.8 °C with the GPU throttled to 200 MHz (like
  Tenis!'s); no errors. The box runs the build with the defence (block or receive at the hit, 2026-11-08 evening): the
  waiting screen 30.0 fps, a live match 29.5-30.0 (0-1 % late, main 10-13 ms) at 73 °C, no errors.
- **Gara! (game 10, 2026-11-08, user: "a new game: a car game. see how Nex Playground, Wii, Switch and Kinect
  implemented theirs, choose the best gameplay and implement; see how tennis and volleyball were implemented, those are
  the most polished").** Kart racing with an **invisible steering wheel**, the chibis at the wheel. Researched first:
  Nex Playground's Miniacs: Steering Madness (hands up as if gripping a wheel, 1-4 players racing at once on micro
  tracks; community wants more feedback on opponents' positions), Kinect Joy Ride (invisible wheel; boost by pulling the
  hands back and pushing: reviewers found the boost inconsistent and the steering loose, Metacritic 52), Kinect Rush's
  Cars levels (arms as a wheel: "the easiest to get into"), Forza 4's Kinect mode (the game drives the pedals:
  "following a coloured line"), Kinect Star Wars podracing (most precise, tiring), Sonic Free Riders (lean steering and
  laggy jumps: the cautionary tale), Kinect Adventures' River Rush (two players steer one raft: the most fun with two),
  Mario Kart Wii (Wii Wheel tilt; a shake at a ramp = a trick = a boost on landing), Excite Truck (tilt steering; air,
  drift and near-miss stars; land flat = boost), Wii Sports Resort Power Cruising (gates, a boost meter), Mario Kart 8
  Deluxe (smart steering and auto-accelerate for children). **The design** (the best of each, robust for a camera): the
  kart always accelerates; both hands up like on a wheel and turned steer (`KartMoves`: the line between the wrists, the
  left hand higher = right; a 25-degree jump in one sample is held a sample (the box's hand glitches), a light One Euro,
  dead zone 4 degrees, full turn 60; the hands down: the lean steers (shoulders' tilt + torso), "Mbaj timonin me dy
  duar!" after 2.5 s and, after 1.5 s with nobody's hands on the wheel, the kart runs at 90 % (`NoWheelAfter`,
  `NoWheelPace`: else a hands-off kart on Easy, driven perfectly by smart steering, won races); **smart steering** by
  difficulty (`KartLevel.Assist`: Easy 1 = the kart follows the road by itself, the wheel only moves it across, it never
  leaves the road; Medium 0.75-0.6, Hard 0.55-0.3: the player steers the corners); **a jump** (BodyGestures' knee-dip
  rule on the torso) **or the wheel lifted quickly with both hands** (sitting on the couch) = a trick at a ramp (from
  0.6 s before the lip to 0.5 s after, times `WindowScale`; the camera's lag counts: a late jump still tricks while the
  kart flies) and a boost on landing (Mario Kart Wii), a little hop elsewhere, a quick start at "go"; **drift** = the
  wheel held hard (0.6 of a turn for 0.25 s): the drift follows the road by itself (the wheel tightens or widens the
  line from where it began: Mario Kart 8 Deluxe's drift with smart steering), sparks heat in three tiers (0.6/1.3/2.1
  s), letting go boosts; **both hands up** = the gift box's item: rocket (2.5 s at 1.6x, nothing slows it), paint bomb
  (flies to the kart ahead, spins it out, 3 stars lost), shield (stops one bomb/honey), honey (dropped behind, slows the
  next kart); items by place (behind: rockets, ahead: honey and shields; players get more rockets on Easy); boost pads,
  lines of stars (each +0.8 % top speed up to 10, respawn after 12 s). Six karts, 3 laps (~35-40 s a lap), the players
  start at the back. **The rules** (`KartRace`, engine-free, tested): karts in track coordinates (s along, d across,
  heading against the road, speed, height): walls are soft bounces (a new contact every 0.4 s, speed kept by
  `BumpKeep`), kart bumps push apart (a rear-end slows the one behind and ends its drift), the computer drives racing
  lines inside the corners with a lane, wobble and the odd wide corner, aims for pads and boxes (a hash per kart,
  feature and lap), tricks, drift boosts and items (`KartLevel`: pace 0.97 - 0.0068 k, its rubber band only across real
  gaps: from 20 m ahead it eases, from 40 m behind it catches up; it never paints a player on Easy). Boosts are strong
  on purpose (tricks 1.4 s at 1.45x, drift tiers 0.7/1.2/1.7 s, pads 1.2 s at 1.45x, quick start 1.5 s): with weak ones
  skill made no difference. **Tracks** (`KartTracks`, laid out in Python first and checked: closed centripetal
  Catmull-Rom, every corner >= 18 m radius, no part of the road near another): Bregdeti (the coast, 839 m: the sea along
  the long straight, a hairpin, S-bends inland), Fshati (the village, 825 m, up to 12 m of hill, the castle in the
  middle), Lugina e Dinozaurëve (935 m, a double jump on the long straight, the volcano). **Modes** (Volejboll!'s menu +
  a track row, `KartMenu`, remembered under `kart.*`): 1 player, versus (a kart each, the screen split, four computer
  karts), together (River Rush's raft: **one kart, both steer**: the average of the wheels held, either one's jump
  tricks, both within 0.5 s = a double trick, the second player rides on the back); one race or a **cup** (`KartCup`:
  the three tracks, points 10/8/6/4/2/1, standings between races, the podium's 3D cup, cups won per difficulty
  `kart.cups[2].<d>`); Easy/Medium/Hard (strength per cup race like the others); camera behind or high. Balance
  (`Balance_ByDifficulty`, simulated players with the camera's lag who aim for pads, drift and jump, mean place of 6
  over 12 races, Easy/Medium/Hard first and last race): perfect 1.0 1.1 1.3 1.8 1.6 1.9; good 1.4 1.3 1.7 1.6 2.2 1.8;
  child 1.7 2.3 2.2 2.8 2.4 3.1; struggling 2.1 2.7 2.5 3.8 4.1 5.2; standing still 6 everywhere; a race 85-115 s.
  Hard's last race is tight even for perfect (wins ~5 of 12: the computer takes every boost too). **The look**: the kart
  as code in Blender (`art/kart/kart.py`: a soap-bar toy body, side pods, a seat, engine and exhausts, a rear wing,
  chunky ribbed tyres; colour regions like the chibis, baked AO; `Kart.fbx` with KartBody/KartWheel/KartSteering), drawn
  with Tundu/Athlete per racer's paint (`KartLooks`: Tenis!'s cast drives, each their colour; the player red, player 2
  sky blue); the chibi seated at 0.74 scale, its mittens on the wheel's grips turned with the player's own hands
  (`KartView`), leaning into turns, faces by what happens; the scenery as code in Vrapo!'s palette style
  (`art/kart/props.py`: palms, cypress, olive, round and pine trees, bushes, flowers, rocks, white and stone houses, a
  lighthouse, a castle tower and wall, umbrellas, tyre stacks, cones, pennants, the gantry with its countdown lamps,
  gift boxes, grandstands; `KartProps.fbx`, 16 colours appended to `tundu_palette.png`'s spare cells); the dino valley
  uses Vrapo!'s ferns, cycads, rocks, volcano, the dino cheering by the start and circling pterodactyls; the track built
  at runtime (`KartWorld`: the ground grid following the hills, the road ribbon with kerbs, shoulders and red/white
  barriers, the sea plane, ramps, scrolling boost pads, spinning boxes and stars, mountains, Sporte!'s crowd on the
  grandstands, everything static-batched); effects (`KartFx`: soft sun shadows as one mesh, drift sparks by tier, boost
  bursts, dust, exhaust puffs, sparkles, paint splashes, honey puddles, bombs in flight, confetti); the HUD (place, lap,
  stars, the item roulette, the wheel turning with the hands (dim with them down), km/h, the minimap with every kart,
  calls and popups). Music "Tundu Grand Prix" (`kart.ogg`, `music/midi/kart.mid`), 17 `kart_*` sounds (an engine loop
  pitched with speed per player, a drift screech loop). Scene `Games/Kart/Kart.unity`
  (`MoveItSceneBuilder.BuildKartScene`), home tile 10 ("Gara!"; the tiles got a smaller type step for ten),
  `BoxGraphics` "Kart" (Volejboll!'s settings, split 0.7). Keys: ← → steer, space jumps, ↑/Enter the item. **Tests**:
  EditMode 28 (`KartTrackTests` 4, `KartRaceTests` 15 incl. the balance, `KartMovesTests` 6 on simulated bodies: the
  wheel, a glitch held off, the lean, a knee-dip jump (turning the wheel isn't one), the wheel lifted (one hand's glitch
  isn't), hands up once per raise; `KartCupTests` 2), quick runner `tools/logic-tests/quick/run.sh Kart -- <Kart Scripts
  minus the drawing> MoveSDK/Runtime/OneEuroFilter.cs Kart/Tests/Editor/*.cs`; PlayMode `KartGameTests` (port 5023): 3/3
  pass: solo with `--script kart` (a whole race on Easy driven by the scripted wheel: steering -0.66 .. 1.00 (up to 66
  degrees), 32 jumps and 17 raises of both hands seen, which reached the kart as 28 hops, 2 tricks at the ramps, 16
  drifts, 5 items used, 5 stars; 3rd in 113 s; `kart_menu.png`, `kart_countdown.png`, `kart_racing.png`,
  `kart_drift.png`, `kart_air.png`, `kart_item.png`, `kart_results.png`), versus with `--script kart_duo --alternate`
  (one person per packet like the box: each wheel steers its own kart, the split screen, `kart_versus.png`) and a cup of
  one-lap races at 4x speed (the standings after each race, the podium's cup, `kart_standings_1/2.png`, `kart_cup.png`).
  **Not yet**: the user's play test (above all: does the invisible wheel feel responsive with the box's camera, the dead
  zone and full turn, the jump at the ramps with the camera's lag, the drift, the speeds per difficulty, the no-wheel
  slow-down, the together mode), the Albanian (`KartStrings`: everything; the name "Gara!"; the tracks' names, "NISU!",
  "Xhiroja e fundit!", "Salto!", "Mbaj timonin me dy duar!", the items "Raketë / Bombë me bojë / Mburojë / Mjaltë", the
  menu's "GARË / KUPË", "PRAPA / LART"), the karts' and props' look on the TV, the split screen's frame rate (under 30
  while both drive), the hitch as a run starts. **On the box** (2026-11-08 night, docs/hardware.md "Gara! on the box"):
  a live race (the scripted player over Wi-Fi, Easy, the coast) a steady 30 fps (29.9-30.0, 0-0.7 % of frames late, main
  thread 12-16 ms) at 76-77.5 °C with the GPU at 700 MHz, 49-66 % busy; the split screen (versus, two scripted players)
  28.0-29.5 fps, 3-12 % late, at 79-80 °C (main and render threads ~21-25 ms: two cameras and two HUDs; the chibis are
  low-detail there already; Tenis!'s and Volejboll!'s split screens measured 26.5 and 25.7-27.4); a stall as a run
  starts (2026-11-25: 1.35-1.42 s, two thirds of it the new drivers' chibis; since the chibis' fix (the chibi bullet's
  "Making a chibi is cheap") 0.6 s on the dino track, the drivers 89 ms of it: the rest is the track's build, `SetTrack`
  → `KartWorld.Build`, plus a 333 ms gap in the dino track's intro); over Wi-Fi every move's age hits `KartGame`'s 0.35 s cap (the
  laptop's clock differs from the box's; with the box's own camera they share one). The box runs this build (2026-11-08
  23:00), its Gara! menu back on 1 LOJTAR.
- **Lunapark! is one roller-coaster ride through the whole fair (game 11, made anew 2026-12-25**, user: "the arcade game is very lame and ai generated. i want a complete rework in line with dino, dressup games. i dont want it to look and feel like ai", then, of three finished
  pictures (`unity/captures/arcade-looks`), **"Build the ride"**). The six booths of 2026-11-09 .. 23 are gone (git up to bbcd27f, `D:\Backups\lunapark-booths-2026-12-25`; what was in the main folder before the copy: `D:\Backups\moveit-main-before-ride-2026-12-25`).
  (1) **The ride** (`RideCourse`, `RideRun`, `RideRules`: engine-free): a blue tub car for two; Dino keeps the second seat until a second player takes it. On the way **balloons** to get with a hand, **bars** to duck under, yellow **boards with a shape to make** (judged by the arms' angles
  only), a big striped balloon for both hands (two players: one hand each). Nothing ends it: one brings home more or fewer, a row makes the pops climb the song's scale, and the picture the ride took in the drop is shown at the end with up to three stars. Twelve rides, 88 .. 62 s, quicker and
  fuller, four hours of the day by turns (`RideHour`); a ride without a star comes back easier, silently. Saved as `arcade.ride` ("v3"). Played with the arms and a duck, from the couch too. **No words but the name**: Dino does every move a second before it is due, a small white person shows it
  until one has done it twice or three times. The remote: ← → one or two riders, OK starts; without a camera ← → ↑ ↓ are the hands and the duck.
  (2) **Fair with a slow camera**: a hand counts from 0.26 s before to 0.20 s after its balloon (told up to 0.30 s late), a duck and a shape held a third of a second before. `RideReader`: sitting down is no duck for ever, a hand's jump of one picture is nothing. Simulated (share of the balloons,
  stars): good .98 (3), child .89-.94 (2-3), small child .61-.69 (1).
  (3) **The fair** (`art/ride`, README there; **`ride.blend` is the user's to change by hand**): the camera is on rails too, so every 24 m of the way has a mesh of its own with just what its cameras see, light worked out in the corners (`world.py`: Cycles says which triangles; at most 46 000
  corners a stretch). **`track.py` `view` and `title` = `RideTrack.View`, `Title`: change both, then `run.sh --world`** (90-200 s) and `--clear` (12 s: does anything stand before the camera anywhere on the way). The riders are Volejboll!'s people (`VolleyFigure`), Dino Vrapo!'s. No lamp, no shadow
  map, no post (`Tundu/Ride*`). The screen's sheet `tools/ride/hud.py`; songs "Xhiroja", "Në stacion" and 18 sounds `tools/music/ride_songs.py`, `ride_sfx.py`.
  (4) **Tests** (2026-12-25): `unity/captures/ride/rules.sh` (11, seconds), PlayMode `RideGameTests` 4 (port 5024; `RidePeople`: simulated people before a camera, one, two by turns, one who walks away; the remote alone) and `RidePicturesTests` 3 (every place of the way, the four hours, title and end:
  look at them after any change of looks; `RIDE_SHOTS=`, `RIDE_RIDE=`, `RIDE_TWO=1`); from the command line `unity/captures/ride/unity.sh scene|play [filter]|edit|apk`, `queue.sh "play ..." "apk"` waits for another session's Unity. Remake the scene with *MoveIt -> Build Arcade Scene*
  (`Editor/RideSceneBuilder.cs`). PerfLab: `scene=Arcade`, `autoplay=1`, `ride=1-12`, `mode=together`, `at=<metres>`. Made in the worktree `D:\Projects\moveit-arcade` (branch `arcade-ride`, nothing committed), copied back.
  In MuMu (`mumu.sh <apk> one|two`) it rides by itself without an error and looks as in the editor. **Not on the TV box yet**: `builds/android/Tundu-lunapark-1.apk` (the main folder of 2026-12-25 evening, every game and the new home screen as they were there) waits for the user's yes; its frame rate, heat and delay there
  are not measured (0.7 of the screen, 60 fps, lite; a box that can't hold 60 goes on at an even 30: `RideGame.KeepPace`; the levers are `GONE` and the forms' distances in `world.py`). The fair makes the APK ~25 MB bigger (`ride_world.bytes`, 24.5 MB, lies in it unpacked).
  **Not yet**: the user's and a child's play test (are the shapes readable in time, is the horizon's lean in the bends pleasant on a big TV, the duck from the couch, is Dino a good enough how-to), the sounds by ear (only measured), the songs' names; deleting `art/arcade`, `tools/arcade`, the sounds
  `arcade_*` (all but `arcade_boing`, `arcade_pop`: Superboks! and Shpata! use them), `arcade*.ogg` and fake_sender's `arcade_*` scripts waits for the user.
- **Yjet!: THE VOYAGE (2026-12-24/25**, the user: "i want it like the original where you explore the space to find planets until you find them all. i want the fell like mario galaxy"; on its film: "looks good. the only issue i have are
  the number of models/details in each planet. i may have to fix by hand, so either dont introduce too many, or make no mistakes"; then "no 2 players, but it feels kind of linear and not exploring?"). **Read this first. One player only, by the user's word.** Turned down on the way there: a
  little plane (its flying is the jetpack's now, docs/wii-plane.md; `D:\Backups\yjet-plane-main-2026-12-25`), one planet with hand-made things to discover on it (`D:\Backups\yjet-plane-and-turtle-2026-12-24`) and the first voyage, where a trail led to a launch star that led to the next planet
  (`D:\Backups\yjet-voyage-linear-2026-12-25`). **Keep the astronaut, the generated planets, an empty screen, and let nothing choose for the player: no trails, no steering to "the next one", no change of system by itself.**
  (1) **The galaxy** (`Galaxy`: one seed): 52 star systems on two arms, 329 planets of 13 kinds, 5-8 a system, small (13-36 m), wide apart round their star (82 m and more), in no order, nearly on one level so that something is in sight whichever way one looks; fire near the star, ice far out; the
  last of each system far out on its own.
  (2) **Exploring** (`Voyage`, engine-free): a planet he doesn't know is a dark ball with a glint. In space the open arms carry him the way he looks (they bend only to what is before him, known or not), the quicker the emptier it is; hanging arms let a planet draw him in, an unknown one sooner. **The other
  stars stand in the sky and he can fly to any of them, whenever he likes** (steer to one past the last planet; no cut: the next system is made while he flies); gold ones are found completely. **A planet's colours come only as far as he has seen it** and run on before him as he runs. A launch star
  stands on two planets of a system, always at the same place: a shortcut to the lone planet and back, in one system of four to somewhere far across the galaxy. After 20 s with nothing new the nearest unknown planet's glint flares with a soft bell. OK on the remote = the galaxy from outside.
  Simulated: 24 players took 17-21 different ways round a system (before: one); a grown-up and a child find everything, ~16 s a planet, the galaxy ~1.5 h of going; arms only held out find something new every 24 s; a small child doing now this, now that, ~3 planets in five minutes.
  (3) **What he does** (`Astronaut`, `Flyer`, `BodyReader`, `WingReader`: engine-free): each planet has its own gravity: run on the spot = he runs round it, jump = a leap, arms out = the jetpack; held level over a planet he knows they carry him off by themselves after a while.
  (4) **Few models, each clean** (2026-12-25): **eight** (`Tree`, `Pine`, `Palm`, `Cactus`, `Rock`, `Crystal`, `Mushroom`, `Lollipop`, 72-1124 triangles, closed surfaces) and the launch star, instead of 40; some in another colour on another planet (`COATS` in
  `art/space/kit.py`: the material `Main`). **`art/space/yjet.blend` is the user's to change by hand** (`art/space/README.md`). What stands where is one table (`Growth.Of`): at most two things a planet, 8-30 of them in loose groups, nothing on the gas planets. Free packs were
  tried under our light first (Kenney's platformer, pirate, graveyard kits): too blocky beside the round astronaut. The hills are softened maps (`Ground.Shape`; `GroundTests` measures every planet's steepest slope).
  (5) **The look** (`VoyageGame`, `SmallWorld`, `VoyageCamera`, `GalaxyMap`, `Shaders/YjetWorld`): space is always the sky, deep blue, a rim of light round every world, one ball of 6 500 corners a planet; on the screen only small discs, one a planet of this system, for a few seconds after one is found or a
  system reached, and a small person running or with its arms out till it has been done once. The song `voyage.ogg` ("Valsi i planeteve", `tools/music/voyage_songs.py`). Saved as `galaxy.progress` ("g2"). PerfLab: `autoplay=1`, `system=0-51`, `hud=0`.
  **Tests**: `unity/captures/yjet-20261224/voyage.sh` (the ten tests of the voyage side by side, 20 s), `rules.sh <GrowthTests|GroundTests|AstronautTests|ReaderTests>`, `unity.sh scene|edit|play "MoveIt.Games.Space.Tests.VoyageGameTests.<test>"|apk` (4; the pictures of every
  kind by name: `EveryKind_Pictures`, `YJET_KINDS=Home,Ice,...` picks some; `voyage_*.png`), `film.sh` (`unity/captures/yjet_voyage.mp4`, `YJET_SEED=` another journey), one journey told second by second: `TRACE=held|child|curious rules.sh Trace`. Made in the worktree
  `D:\Projects\moveit-yjet` (branch `yjet-wings`, nothing committed), copied back with `copyback.sh` on 2026-12-25.
  (6) **Not yet**: the user's verdict on the exploring; the TV box (speed, heat: up to eight balls in sight; the numbers in docs/hardware.md are the plane's); a real person in front of the camera (running on the spot, the arms, steering to a star); the Albanian of the home tile
  ("Vrapo, kërce dhe fluturo mes yjeve: gjej të gjitha planetet") and the song's name; the songs and sounds of the first Yjet! (`space*.ogg`, 7.7 MB in the APK, `tools/music/space_songs.py`) are used by nothing: deleting them waits for the user.
- **Zana!'s look, the second one (2026-12-25)**. **Approved** ("Keep it", 2026-12-25, on pictures of the game and the cover): the user turned the first down ("way too heavy and realistic, and not like the other games. i also hate the enemies and the desgin of the main fairy. i like the new gameplay
  mechanic"), then three toy-simple proposals ("too simple. take inspo more from dino and dress up games ... do something like the new winx game"), and chose the second of three richer fairies. The bar: Vrapo!'s painted, simple surfaces, but rich design. All of it
  our own, nothing of Winx's. The rules, signs, wand and sounds are the next bullet's, unchanged.
  (1) **Zana, the fairy of the night sky** (`art/zana/zana.blend`, the user's to change by hand, `art/zana/README.md`): a slim young fairy, a long blue-violet ponytail with a gold star, a blue and white petal dress, white boots, big patterned wings (`zana_wings.png`,
  `Tundu/ZanaWing`). 24 k triangles with all faces. Posed by code (`ZanaFairy`); hair, skirt and ribbons swing on springs; her wings stay turned to us (edge on they vanished).
  (2) **The wood's mischief** instead of shadows (`folk.blend`, `foes.py`; the code still says `Shadow`): imps, biting flowers (on foot and flying), young trolls, a great troll an hour (`TrollMoss`, `TrollCrystal`, `TrollBlossom`). **The sign is a shining rune on the
  body** (`Rune` bone; the next ones small on hands or shoulders), the small ones take its colour (`Folk Hide` / `Folk Accent` -> `_TintA`, `_TintB` in `Tundu/ZanaToy`). They hold a kid over their heads; freed, they are an animal again.
  (3) **The magic wood** (`garden.py`, no blend file; ~75 s an hour): a tree somebody lives in, a waterfall, a fairy castle, bellflower lamps, flowers as tall as a child; at night the moon behind Zana. Then `tools/zana/plates.py` (glow, beams), `light.py`.
  (4) **The wand is a star** whose five points light up; a dropped kid sinks in a bubble; golden stars and coloured puffs instead of seeds and ink; the name pink to violet. (5) **Covers**: `brand/zana`, posed in the wood itself (`pictures.py`), light and name by `poster.py`.
  **A change of looks can change the rules**: held higher, a kid fell for longer and was away from home longer, and simulated small children no longer always got through night 18; `Kid.Quick` makes the fall as long as before. Run the quick tests after moving anything in `Night`.
  **Tests** (2026-12-25): the quick 20, PlayMode 6 of 6 in the main folder (a recorded person's arms among them), EditMode with the motion SDK's and Common's 77, the home screen. The look before: `D:\Backups\zana-garden-look-2026-12-25` (art), `zana-before-new-look-2026-12-25` (what was written over). **The APK: `builds/android/Tundu-zana-2.apk`** (12-25 09:18, the main folder as it was then); in MuMu (`unity/captures/zana/mumu.sh <apk>`) it played nights 1 and 9 (two players) by itself, no errors, looks as in the editor. That says nothing about the TV box's speed.
  **Not yet**: the TV box (nothing measured: the three things to look at first are the wings drawn over the picture, up to eight boned enemies at once, MSAA 4), the user's and a child's play test, the home tile's Albanian "... nga krijesat e prapa të pyllit".
- **Zana! (game 13), made anew (2026-12-24**, user: "i want to rework the zana game. the performance is bad, the vibe is off, it looks a bit ai generated and it needs some rework into a proper
  production ready game. the staff doesnt follow the hand well. its not that fun either. see the work done in dino drawing and dressing games for stuff we can use here as well. i also want a main
  character better designed that i can use as in cover art"): the game as it plays (its first look, (3) and (4), is gone: the bullet above). The garden defence before it (2026-11-15 .. 12-23: the glowing lilac garden, spells, crystal, stardust, wings, elements,
  forms) is in git up to bbcd27f and `D:\Backups\zana-garden-2026-12-24`; of its code nothing is left, the paragraphs after this one keep what it taught about hands.
  (1) **The game** (`NightRules`, `Night`: engine-free): three goat kids with golden horns stand before the old tree; shadows come out of the wood from both sides, each with **a sign over its head**: a dash, a bar, a
  V, a roof, a ring, a bolt. **Swish a sign with the wand and every shadow in the picture that wears it is hit** (no waiting between signs, nothing to charge). Out of signs it bursts into petals and the animal it had swallowed
  stays in the meadow to watch. One that reaches the kids lifts one over its head and carries it off slowly: one more sign and it lets go, the kid sails down on a dandelion seed. **The kids are the health**, there is no
  bar. Nights are numbered: dusk, night and dawn (the light turns), four waves and a **great shadow** each (six signs and up; inside: a bear, an owl, the kids' mother), then one to three **golden bells** (a kid home = a
  bell). A new sign comes alone, waits, and a small wand draws it. **The wand is a dandelion clock** that fills with a seed a sign (16); full, both arms up blow it: everybody is hit. A firefly touched with the
  wand = two seeds. No menu of difficulties: `Strength(night)`; **a lost night comes back gentler, silently** (`Help`), so everybody gets through with at least one bell. Two players (the remote's ← →): two wands, each on
  its player's side of the screen, more shadows.
  (2) **The wand** (`Wand`): **70-80 ms behind the hand** on the user's own recordings (120-130 before; `tools/motion/wand_bench/bench.sh`, 20 s): the zone round the shoulders 560 px a torso length, `HandInterpolator` 2 / 6 / 3
  without a wait, a rope of 4 px; the game draws 60 frames and takes the camera's fast mode. **Signs** (`SignReader`): read while the hand moves, the best end of the last strokes, no rest needed before or after; simulated hands: a
  grown-up 99 %, a child 94 %, a small child 74 % (with all six worn at once); on real hands `tools/motion/sign_bench/bench.sh`. Change nothing there without both.
  (3) **How it is drawn** (still so): the garden is **three pictures rendered by Cycles** (dusk, night, dawn; a second picture of what stands before everybody), so the box draws two flat pictures; everybody in it is 3D, lit by one small picture of a
  ball (`Tundu/ZanaToy`: no lamp, no shadow map, no post), the light moves with the hour. The only word is the name; a small white person shows what to do (`ZanaHud`), a moon and a number the night.
  (5) **Sound** (`tools/music/zana_songs.py`, `zana_sfx.py`): a song an hour (Luleshurdha, Me Majë të Gishtave, Agimi), Hija e Madhe for the great one, a tune for a won night; each sign its own note.
  **Balance** (`NightTests.Balance_ByNight`: nights 1 / 5 / 12 / 18, bells of 3): good 3.0 3.0 2.9 2.9; child 3.0 2.7 1.8 1.1; small child 3.0 1.1 1.0 1.0; a night 3-4 minutes for a good player, a child's up to 6.6.
  **Tests**: quick runner `F=unity/MoveItGames/Assets/Games/Fairy; M=unity/MoveItGames/Assets/MoveSDK/Runtime; tools/logic-tests/quick/run.sh -- $F/Scripts/{SignReader,NightRules,Night,NightPilot,ZanaProgress,Wand}.cs
  $M/{HandInterpolator,OneEuroFilter,Body,Joint,JointTimeline,CursorRope}.cs $F/Tests/Editor/*.cs` (20, ~13 s), EditMode `MoveIt.Games.Fairy.Tests`, PlayMode `ZanaGameTests` 6 (port 5029; pictures `unity/captures/zana/*.png`: a whole night by
  itself, fake_sender's `zana` and `zana_duo`, a new sign shown, a lost night, and **`ARealPerson_HoldsTheWand`**: a recorded body holds the wand, `ZANA_POSES=<poses .jsonl>`: look at it after any change to the wand or the signs). Unity from the
  command line: `unity/captures/zana/unity.sh scene|play [filter]|edit|apk` (`queue.sh` waits for another Unity to end; `PROJECT=<path>` another checkout). Remake the scene and its materials with *MoveIt -> Build Fairy Scene*.
  PerfLab: `scene=Fairy`, `autoplay=1` (plays itself, nothing saved), `night=<n>`, `mode=together`, `msaa=1|2|4`. Made in the worktree `D:\Projects\moveit-zana` (branch `zana-rework`, nothing committed), copied back on the evening of 12-24; checked there: EditMode with the motion SDK's and Common's
  77, the whole night and the home screen in PlayMode (all 6 in the worktree). The shared files as they were before: `D:\Backups\moveit-before-zana-2026-12-24`.
  **Not on the box yet** (nobody had it that evening): no frame rate, heat or delay on the TV was measured. The first look's APK `Tundu-zana-1.apk` is not to be installed;
  in MuMu it ran night 1 and night 12 for two by itself, looks as in the editor, no errors. (MuMu grants the camera permission by itself: for a run without the camera first `cmd sensor_privacy enable 0 camera`, and PerfLab `camoff=1` before the app starts.) First `unity/captures/zana/box.sh [ip:port]` (7 minutes:
  the title, night 1, night 12, night 12 without the smoothed edges, two players), then `unity/captures/pikturo-box-20261224/frames.sh` for single late frames; the levers if it's too much: MSAA 4, Zana's 24 k triangles, `BoxGraphics` "Fairy" (0.75 of the screen, 60 fps, the full pose model).
  **Not yet**: the user's and a child's play test (does the wand feel like the hand, are signs read when meant and only then, is swishing a sign more fun than the old spells, the nights' pace, is the first screen enough of a how-to), the Albanian of the home
  tile (the bullet above) and the songs' names; **deleting what nothing uses any more waits for the user**: `art/fairy`, `tools/fairy`, `Resources/Chibi/Heroine.fbx` (`ChibiBuildTests` reads it),
  the songs `fairy*.ogg` with their MIDI files and `fairy_songs.py`, the sounds `fairy_*` except `fairy_sparkle`.
  (What the garden before it taught, still true for every hand cursor:)
  **The wand's jumps (2026-11-17 night**, the user: "it jumps a lot during drawing the spell; i need actual improvement on
  hand tracking", The Link as a reference; docs/hardware.md "Zana!'s wand jumps"). Recorded with the user's OK:
  `motion-service-py/sessions/clips/spells-20261117.mjpg` (the user drawing spells at ~3-4 m, the first ~36 s; the box's
  engine on it, the heavy teacher and lab variants in `D:/rknn/bench/spells`). **`tools/motion/wand_replay.py`**
  (rewritten): the game's wand pipeline per game frame against the teacher's path; a jump = a frame's cursor step the
  reference doesn't make, > 40 / 80 / 150 HUD px. The jumps were the pose model's wrist and elbow (hand in front of the
  body, forearm at the TV, blur), mostly one-frame errors the model is sure of, made worse by the wand's point: the wrist
  pushed 0.3 of the forearm out adds a third of the elbow's error. **The Link's hand model (Holistic's `hand_recrop` +
  `hand_landmark_full`, copied to `D:/rknn/work/hand`) can't read a hand at 3-4 m in evening light** (a 30-40 px blur:
  its hand flag ~0 on every hand checked); the mirrored crop averaged in (twice the NPU) or alternated, median of three, a
  prediction gate, a Kalman filter, the palm's average point, a stronger filter: no better. **Now**: the wand follows the
  wrist itself (`FairyGame.ReadBody`), the zone and raise heights moved by the tip's median offset while drawing
  (`Wand`: Inward 0.36, Bottom -0.82, Top 0.83, RaiseOn 0.33, RaiseOff 0.15), the cursor's One Euro 1 / 4 / 4 (speed
  estimated at 4 Hz, was 2) and a camera frame behind (Margin 1, was 0.5; +17 ms, about what the filter saves). On the
  spell clip with full: jumps > 40 px 58 → 15 a minute, error median 50 → 43 px; the routine clip (punches): 280 → 117,
  > 150 px 12.6 → 3.0. The heavy teacher makes none: the rest is the model's own noise. fake_sender's `wand_hand` puts the
  wrist on the target with the new zone. The other hand cursors moved the same night (next paragraph). **Not yet**: the
  user's feel of the steadier wand.
  **The other hand cursors (2026-11-17 night**, the user: "yes, do them"; docs/hardware.md "The other hand cursors").
  **`tools/motion/hand_replay.py`** mirrors Pikturo!'s brush (paper), Lunapark!'s hands (Godit!'s framing) and
  `BodyHands` on the same two clips against the teacher. The wrist alone jumps least but reaches 0.15 torso lengths less
  (p99 from the shoulder 1.11-1.16 against the tip's 1.27-1.33: Pikturo!'s far pots and brushes, 1.1-1.2 out, at the
  limit) and sits off the hand in the picture (Lunapark!'s hammer). Now **`Body.HandPoint(track, shoulder, wrist, 0.1)`**:
  the raw wrist carried on out along the arm from the smooth shoulder, as if the arm were a tenth longer (no elbow at all;
  `Body.HandTip` removed), in `PaintGame.HandHud`, `ArcadeStage` and `BodyHands` (`armExtension` 0.1, was
  `handExtension` 0.3 along the forearm). Jumps > 40 px a minute with full, tip → now (wrist): Pikturo!'s brush spells
  14.7 → 9.8 (4.9), routine 70 → 56 (43); Lunapark! 10.4 → 6.7 (5.9), 47 → 33 (28); BodyHands 14.4 → 9.1, 77 → 67; lite
  likewise; reach p99 1.22-1.28; Lunapark!'s hands as close to the hand's middle as before (42 / 39 px against 41 / 39),
  Pikturo!'s brush ~4 % of a torso further from it while painting in front. **Kept**: Zana!'s wand (the wrist: its zone
  moved, drawing needs no far reach); **Vishu!'s cursor** (its own tip on OutfitTracker's fitted pose, which already
  takes the elbow's glitches out: the longer arm cut its jumps only 9 % with full and would put it 5-7 % of a torso off the
  hand; `DressBench`'s new `Cursor` test); Lunapark!'s hand filter, which works in HUD px and so hardly filters (in torso
  lengths: routine 33 → 25 jumps, spells 6.7 → 8.1, more lag; the booths' speeds were tuned on these hands). The
  visibility fade, a median of three on the forearm and the smooth track's forearm changed little. fake_sender aims
  through it (`ARM_LONGER` 1.1 in `zone_hand`, `easel_hand`, `arcade_path`; `dress_hand` keeps Vishu!'s 1.15),
  `paint_sim.py` mirrors it. The box runs this build (2026-11-17 ~22:28; Pikturo! and Lunapark! load with no errors;
  the one before, the wand's, is `builds/android/Tundu-2026-11-17-before-hand-point.apk`). **Not yet**: the user's feel in
  Pikturo! and Lunapark!.
  **The waiting screen's frame rate (2026-11-17 late night**, the user: "yes, look into it" after the box's log showed
  Zana! at 22-25 fps; docs/hardware.md "Zana!'s waiting screen"). The log was 7 minutes of the waiting screen at 84 °C. Its
  menu (~40 IMGUI draws a frame, many rounded boxes) and the gate's prompt were IMGUI beside the batched rest of the HUD:
  6-9 ms of each of the main and render threads. Now `FairyMenu.Draw(..., IPaint)` (the HUD's batch, or `FairyMenu.Imgui`
  as before: PerfLab `menubatch=0`), the two-player cards too, and `PlayerGate.Waiting` (the prompt's lines, colour,
  chevrons; `DrawWaiting` draws it with IMGUI as before) drawn as batched lines (IMGUI without the camera service and for
  the chevrons). Hot box as it runs, alternating: 28.0-28.9 fps against 26.1-26.3 (no HUD at all 29.2), render 16.5 → 10.3
  ms, main 22 → 18 ms. On the way **`HudBatch`'s words now match IMGUI's** (colours converted to linear as IMGUI does for
  labels: they were paler; advances spread to `GUIStyle.CalcSize`'s width: they were ~10 % narrower): Gara!'s and Zana!'s
  batched words look like IMGUI's again. PlayMode `FairyGameTests` 6 and `KartGameTests` 3 pass (their screenshots
  compared before and after); the other games' tests not rerun (shared code touched: `PlayerGate` (`Waiting`,
  `DrawPrompt`; `DrawWaiting` draws as before), `HudBatch`'s words). The box runs this build (2026-11-17 ~23:20; the one
  before is `builds/android/Tundu-2026-11-17-before-zana-menu.apk`). **Not yet**: Gara!'s waiting menu (IMGUI too, not
  measured); the hint's arrows (↑ ↓ ← →) come out smaller in the batch than IMGUI's.
- **Sporte! (game 8: the 100 metres and football; beach volleyball until 2026-11-07, now Volejboll!; 2026-10-21/22).** History: on 2026-10-21 the user asked
  for copies of "the 2 most popular Xbox Kinect games" and got Aventura! (5 Kinect Adventures activities) and Sporte! (8
  Kinect Sports events), all built from code primitives. Their verdict on 2026-10-22: **"very low quality ... they look
  like AI games and not games ready to be polished"**; keep only football, running and volleyball, remove the rest, then
  polish those three. Aventura!, boxing, hurdles, long jump, javelin and discus are gone (code, tests, scenes, music,
  sounds, fake_sender scripts; a copy in `D:\Backups\moveit-removed-2026-10-22`). **What made them look AI-made**:
  stick-figure capsule people, pale hazy light, crowds of random-coloured cubes, untextured flat venues, grey debug-box
  HUDs, static cameras. **The rebuild** (the lesson: real art direction and real assets, even made as code):
  - **Athletes** (`art/sports/athlete.py`, `athlete_anim.py`, `build.py`; Blender 5.1 **headless**:
    `blender --background --factory-startup --python art/sports/build.py -- --anim --ao --export`, ~10 s): one stylised
    toy athlete (~4.8 heads, Wii Sports Resort-like) built from smooth lofted pieces (each garment its own shell with a
    hem), bean eyes, 8 hairstyles, a 25-bone rig, **33 clips** keyed as code (Idle, Ready, Run, Sprint, Walk, Shuffle,
    Cheer, FistPump, Sad, HandsOnHead, Clap, Wave, HighFive, Airplane, Kick/Pass L/R, KeeperReady, Dive L/R, JumpCatch,
    Marks, SetPosition, Dip, Bump, Set, Spike, Serve, Dig, Block; poses solved with IK so planted feet stay planted).
    Colours are not in the model: uv1.x = region (skin, shirt, shorts, hair, eyes ...), uv1.y = baked AO; `Tundu/Athlete`
    colours regions per character (`AthleteLook`: `Wear.Football/Track/Beach`, team colours, gloves, headband). Faces are
    bones (Eyes / EyesShut / Mouth / MouthOpen / MouthSad scaled to show or hide), so clips carry expressions and the game
    blinks. Generated `Scripts/Athletes/AthleteData.cs` (regions, pieces, clip lengths, loops, **contact times**, ground
    speeds). `Athlete` (runtime): merges the chosen pieces into one skinned mesh (one draw call, cached per piece set),
    Playables cross-fades, `PlayThen`, head look-at, two-bone IK hands (`Reach`: the keeper's gloves follow the player's
    hands), `ShowFace`, `Flash`, dithered `Fade`. Previews: `art/sports/previews/` (gitignored like the runner's).
  - **Venues** (`art/sports/venues.py`, `venue_kit.py`, `venues_build.py -- football track beach [--preview]`): geometry
    written in Unity coordinates, vertex colours stored linear, bevelled boxes: a full football stadium (pitch with mown
    stripes and lines, goals, LED boards, four stands with seats, roofs, floodlights, big screen, dugouts), an athletics
    stadium (oval, the 100 m straight, blocks, finish gantry, photo-finish camera, roofed main stand, end stand + screen,
    grass bank with trees), the beach on the Albanian coast (court, net posts, bleachers, palms, umbrellas, lifeguard tower,
    beach bar, sea with foam, mountains). Each writes `Art/Venues/<Venue>.fbx` + `<Venue>_crowd.txt` (seats). `Venue`
    loads one (materials per object name: Ground/Lines/Structure/Seats/Boards/Screen/Water), `Fans` = the crowd: a quad a
    seat drawn by `Tundu/Crowd` from `crowd_atlas.png` (16 people rendered from the athlete model, clapping and cheering;
    `build.py --crowd`), bobbing, jumping when `Cheer()`; `GoalNet` (net mesh that bulges); `SportsBalls` (football,
    volleyball drawn in code, trails); `Daylight` presets (sky gradient + **clouds now in `Tundu/Sky`**, trilight ambient,
    sun, fog); `ShotCamera` (eased shots and cuts). Textures as code: `tools/sports/textures.py` (grass/track/sand detail,
    `ads.png` strip with the logo, net, screen). Shaders `Tundu/Athlete`, `Tundu/Crowd`, `Tundu/Screen` (scrolling LED),
    `Tundu/Net`.
  - **HUD** (`Common/Activities/SportHud.cs`): rounded gradient panels, outlined text, a TV scoreboard, slam-in banners,
    pills, a meter; `ActivityGame`'s points/medals panel, how-to card, countdown, results and cards restyled with it.
  - **The games**: *Futboll* (`FootballMatch`: 5 rounds, attack then defence; attacks vary: a pass then a first-time shot,
    a free kick over a wall of 4 (rounds 2), a penalty (4); the outcome is known when struck (`Predicted`: goal, saved,
    wide, post, wall); a goal goes slow-motion from beside the goal; defending, the player is the keeper behind whom the
    camera films through the net; gloves follow the hands, a stretch toward the shot dives). *100 metra* (`TrackRace`:
    line-up with names, blocks, set, gun, side tracking camera widening with speed, head-on telephoto at the line, a lean
    in the last 8 m (`DipDetector`: the head dropping toward the hips) gains 0.06 s, reaction time, live order, a record
    line painted across the lane at the best's pace, photo finish). *Volejboll* (the player's athlete and a partner in
    yellow vs two in coral, everyone plays their clip timed to the ball's contact, the partner sets, the player spikes,
    points end in a high five and a close-up; sets now 2.45 m so the toy athletes reach them). The menu: the chosen
    sport's venue fills the screen with its athlete in front (all three venues loaded 3 km apart, a flash on the cut),
    three cards. Strings in `SportsStrings` (many new, **the user should review the Albanian**).
  Tests: EditMode `SportsRulesTests` (incl. the lean), PlayMode `SportsGameTests` (screenshots `sports_choose`,
  `sports_<id>`, `sports_football_shot/keeper`, `sports_sprint_running/finish`, `sports_volley_set/point`,
  `sports_results`). **Not yet**: the user's look at it all, a real camera (thresholds from the scripted player), the APK
  and the box's frame rate (12k crowd quads in the stadium, up to ~9 skinned athletes, real-time shadows: measure, then
  thin the crowd or shadows if needed), fonts (Fredoka/Nunito would lift the HUD a lot: downloading them needs the user's
  OK), the sprint's computer runners on the bend (the race is all on the straight), replays.
  **Far athletes in low detail (2026-11-28, on the box 2026-12-03; the performance pass's last lever, docs/hardware.md
  "Sporte!'s far athletes in low detail")**: `Athlete_Low.fbx` (`art/sports/build.py -- --low --ao --preview --export`:
  `athlete.DETAIL` 0.45 through `lod()` on every ring and segment count; the same rig, pieces, regions and occlusion, no
  clips), a dressed athlete 4.3-5.1 thousand triangles instead of 18.5-24; on the box an athlete beyond `Athlete.LowBeyond`
  (11 m, as `VertexLitBeyond`) draws it as a second skinned renderer on its own bones (merged once per set of pieces, the
  same materials and property block), back to the full one 1.5 m nearer; PerfLab `athletelod=0` never, `=<metres>` from
  there; `Athlete.EveryPlatform` turns the distance switches on in the editor (tests). In the football's opening shot the
  athletes in view draw 61 thousand triangles instead of 141, and at a hot box's clocks (GPU 200 MHz, CPU 1.104 GHz,
  uncapped, on off off on twice) it runs **16.75-16.98 fps instead of 14.97-15.20 (+11.7 %)**; the sprint the same both
  ways: its line-up's runners stand ~7 m away, inside the switch, and as it's raced (the scripted runner over Wi-Fi,
  `liveab.sh`: 18.95-19.05 against 18.90-18.95 fps, +0.4 %) the tracking camera follows the player's runner with the others
  mostly out of the frame (not drawn anyway). Low and full can't be told apart at the TV's pixels
  (the box's screenshots); forced on up close (`athletelod=1`) the low model is a little more angular at the arm and the
  hair's edge. Note: with nobody in front both events wait at their first shot ("Kthehu para kamerës"), and so did the
  performance pass's Sporte! numbers. Tests: EditMode `SportsRulesTests` 6, PlayMode `SportsGameTests` 4 (new
  `FarAthletes_DrawTheLowModel_NearOnesTheFull`: the far athletes draw the low model on their own bones, the near ones the
  full; `sports_football_lod_low.png` / `_full.png`). Scripts: `unity/captures/sports-lod-20261203` (`lodab.sh` the held
  shots, `liveab.sh` + `boxrun.sh` the race: a whole box turn that takes and releases the lock and puts the box back).
- **Chibi characters: the main characters for every game (2026-11-03, user, with a reference sheet of chibi avatar
  parts: "I want the characters to match these main character models I will use in all games, start with tennis").**
  One cute toy body, ~2.3 heads tall (1.52 m at scale 1): a big squarish-round head (superellipsoid) with little ears,
  big black bean eyes with two shines each, a small smile, blush, a small body, mitten hands, big sneakers. Built as
  code in Blender 5.1 **headless** (`art/chibi/`: `kit.py` geometry helpers, regions, rig, weights; `body.py` the body
  and faces; `wardrobe.py` every piece; `chibi.py` build, previews, AO bake, export; `build.py` runs it, ~15 s:
  `blender --background --factory-startup --python art/chibi/build.py -- --ao --preview --export`). **The wardrobe**
  (one piece per slot): hair Spiky, Fluffy, Shaggy, Buns, Short (each also "_Hat" and "_Hood": pressed under a hat or
  the cat hood, `squashed()`, so nothing pokes through), hats Cap, CapBack, CapStar, Bucket, Crown, FrogHat, CatHood,
  ears CatEars, BunnyEars, BearEars, DevilHorns, UnicornHorn, tops Hoodie (hood, pocket, drawstrings), HoodieStar,
  BearHoodie, ZipHoodie, Jacket, TrackJacket, Checkered, Tee, TeeStar, Polo, bottoms Shorts, Pants, Skirt, shoes
  Sneakers, HighTops, accessories Glasses, RoundGlasses, HeartGlasses, Headphones, StarClip, Mask, back AngelWings,
  DevilWings, CatTail, DevilTail, RaccoonTail, BunnyTail (61 pieces). Colours per **region** like Sporte!'s athletes
  (uv1.x = region, per face so borders are crisp; uv1.y = baked AO; Tundu/Athlete's 24-colour table): skin, blush,
  eyes, eye_shine, mouth, tongue, hair(+accent), top / top_accent / top_trim, bottom(+accent), shoes / shoes_accent /
  soles, hat(+accent), ears / ears_inner, acc(+accent), back(+accent). Rig: Hips, Spine, Head, UpperArm/Forearm/Hand,
  Thigh/Shin/Foot per side, and face bones (Eyes, EyesHappy, Mouth, MouthOpen, MouthSad: shown/hidden by scale).
  Previews (`art/chibi/previews/lineup0/1_*.png`, gitignored) show the sheet's four characters (cap kid, cat girl,
  devil girl, headphones kid), the plain one and three more. **Unity**: `Chibi.fbx` in
  `Assets/Games/Common/Characters/Resources/Chibi` (import rules `Editor/ChibiArtImport.cs`, which also makes
  `ChibiMaterial.mat`, Tundu/Athlete two-sided), generated `ChibiData.cs` (regions, pieces, slots), `ChibiLook`
  (pieces + colours, fluent `Paint("top", "#2E6FE8")`, presets `CapKid`, `CatGirl`, `DevilGirl`, `HeadphonesKid`),
  `Chibi` (loads from Resources, merges the look's pieces into one skinned mesh = one draw call, region colours by
  property block; games pose the bones: `AimArm(side, direction)`, `SwingLeg`, `BendLeg` + `LegDrop` (knees, since Volejboll!), `FlyLeg` (a leg in the air, turned out or in, toes pointed: Zana!), `TurnHead`, `HandCenter`, `Shoulder`;
  `SetFace(Smile/Grin/Happy/Sad)`, blinks by itself, `Flash`). Hair strands are 9 rings of 8 since 2026-11-05 (were
  12 of 10): a long hairstyle ~9.8k triangles (was 13.5k), short 4.1k, so a dressed chibi is ~20-27k; four of them in
  Tenis! run on the box (see the Tenis! bullet). **Tenis! is the first game with them**. **Not yet**: the user's look at the kit (style, proportions, which pieces to
  add), the other games (Vishu! could dress a chibi, Sporte!'s athletes, Bowling, Shpata!...), a character creator
  (the player's own look, saved), animation clips (games pose procedurally so far).
  **Making a chibi is cheap since 2026-11-25** (from Shpata!'s overhaul: a new opponent froze its map 0.1-0.7 s on the
  box, Gara!'s race start 1.35-1.42 s). Profiled on the box first (`tools/dev/box-profile.sh`, PerfLab `scene=Sword
  autoplay=1` and `stage=1,2,3` in a fresh process): ~93 % of a new look's build was `IsClosed` (which pieces are closed
  surfaces, worked out with a dictionary entry per vertex and per edge: 1188 of 1283 ms for three champions; IL2CPP's
  `Dictionary` fetches `EqualityComparer<T>.Default` on every lookup), the rest of the merge ~30 ms, copying the whole
  wardrobe per character ~2.5 ms. Now (`Chibi.cs`): which pieces are closed comes from a table the import writes
  (`Resources/Chibi/ChibiClosed.txt`, `ChibiArtImport.WriteClosedTable` whenever a model there is imported, menu *MoveIt →
  Chibi → Write Closed Table*; each line has the piece's vertex and index counts, and a piece that doesn't match is worked
  out at runtime with a warning), each character is a copy of its model's armature alone (`RigOf`: made once per model,
  inactive, DontDestroyOnLoad; no pieces or animator, so nothing of the wardrobe exists even for a frame), the pieces'
  meshes and bones are read from the model asset once (`PieceOf`), and the merge writes arrays of their final sizes; a
  `[Chibi] <look>: N pieces of <model> merged (V vertices) in X ms` line for every new look. **On the box** (64 °C):
  Shpata!'s Mjekërkuqi 711 → 26 ms, Mbretëresha 490 → 29, the Dragon Knight 79 → 23 (`[Sword] <id> built in`; the merge
  ~20 ms of it), an opponent already built 46-83 → 1 ms, every switch's longest frame gap ≤ 50 ms; Superboks!'s stage
  switches (arena and opponent) 433 / 633 / 617 → ≤ 50 ms (merges 20-28 ms); Gara!'s race start 1350 → 600 ms on the dino
  track, its three new drivers 950 → 89 ms with their low-detail copies (merges 11-15 ms, low 4-6 ms); the rest is
  Gara!'s track build (~0.5 s) and a 333 ms gap during the dino track's intro that was there before (not the chibis).
  **Found on the way and kept as it was** (the task was "look exactly the same"): **on the chibis, turning the head,
  the faces and blinking have never worked, in any game.** The old code looked bones up by name among the whole copied
  model, pieces included, the last one winning: the pieces named `Head`, `Eyes`, `EyesHappy`, `Mouth`, `MouthOpen`,
  `MouthSad` come after the armature and won, and went with the pieces at the frame's end. So on a chibi `TurnHead`,
  `SetFace` and the blink do nothing and `HeadPosition` is always its fallback (1.175 m above the feet); on Zana!'s
  Heroine only the three mouths were lost (her head turns, her eyes blink and smile). `Chibi.Model.Shadowed` reproduces that exactly; making them work is a one-line
  change in `FindBones`, but every game's characters would start looking different (faces changing, eyes blinking,
  heads turning as each game's code asks, none of it ever seen): **the user's call**. Shpata!'s fighters opt in since
  2026-11-25 (`Chibi.Create(name, look, parent, expressive: true)`: the six bones found in the armature before the rest
  pose is taken; their faces grin on a wind-up, look sad when cut, cheer when they win, blink; every other game
  unchanged). Tests: EditMode
  `ChibiBuildTests` 3 (the table right for every piece of the three models; every piece alone, all of them in one mesh
  (32-bit indices) and the reference sheet's looks merge value for value as the old way, kept in the test; a character
  is its armature and one mesh, its bones the old way's by path, nothing where the old way had a piece).
- **Placement check (2026-10-21, user: "do I need calibration and validation that the player is in the correct place;
  check how similar systems did it").** Researched: nobody makes players calibrate (OpenNI's early "psi pose" was
  dropped for automatic calibration, like ours); everyone checks the player is in the picture with room and says which
  way to move: Kinect's SDK reported per player the picture edges that cut the body (`Body.ClippedEdges`) and games
  paused with "step back / forward" (6 ft solo, 8 ft for two); Nex Playground asks 1.0-4.0 m from the console, 38-152 cm
  high, a clear 1.8 x 1.8 m, has a Tracking Assistant in Help, warns about backlight / others / mirrors and suggests tape
  on the floor; PS Camera's setup waits for the face in a frame; EyeToy blinks its light when too dark. Before, the gate
  only needed both shoulders visible: a child close to the TV calibrated, then their raised hands left the picture and
  "raise both hands" never fired, with no reason given. Now `MoveSDK/Runtime/PlacementCheck` (engine-free, 9
  `PlacementCheckTests` on a pinhole camera: box 60° / laptop 41° vertical, adult and child): each game says what it
  needs in a `PlayArea` (in torso lengths: the lowest joints that must be in the picture, room to step to each side from
  where the round starts, room above the head, how much bigger the body may look), set with `PlayerGate.Use` in its
  Start (`BodyGestures.Area` belongs to the scene that set it). Measured on the smooth track: head = nose + 0.35 T (or
  shoulders + 0.75 T without the face), the lowest pair's lower joint (one seen with visibility >= 0.3 is enough, none =
  out), sides = Side + 0.5 T, all scaled by Grow; 0.02 picture heights margin, a flagged edge clears with 0.1 T more
  (no flicker). Issues: `StepBack` (head or legs cut, or no room on either side), `MoveLeft` / `MoveRight`,
  `ComeCloser` (torso < 0.075 picture heights: a child beyond ~3.5 m with the box camera; advice only, a guess). A
  blocking issue stops calibration and the hands-up start (`BodyGestures`), gives `GateState.Placing` (pauses like
  calibrating) and the waiting / paused screens say what to do with chevrons toward the side to go; the skeleton mirror
  lights the edges like Kinect's samples. During play `BodyGestures.InPlay` checks the body itself (sides at 0.7 T from
  the torso's middle) and `PlayerGate.DrawEdgeWarning` shows a banner + chevrons after 0.25 s at a side / 0.6 s cut
  (a jump takes the head out briefly); the game keeps going, it pauses only when the player is lost, as before.
  Results screens say where to stand instead of "raise both hands to play again" when hands up can't start there
  (`PlayerGate.PlayAgainText`); the mirror shows the start check's edges while such a screen is up
  (`BodyGestures.PlacementShownFrame`), the in-play ones otherwise. Checked in the editor with `--script place`:
  no calibration while too close, hands up too close or at the side starts nothing, the run starts from the middle,
  the warning shows at the edge (no errors; screenshots looked right). Areas:
  menu hips + 0.7; Vrapo! knees + 0.8 + 0.3 above; Bowling knees + 0.8; Superboks! hips + 0.5 + 0.4 above; Shpata!
  hips + 0.3; Tenis! knees + 0.3 + 0.1 above (since 2026-11-07 its toys run by themselves: room for a swing only). Vishu! and Pikturo! set none: the camera picture
  is their own feedback, and Pikturo works sitting. At 2.2 m an adult's torso is ~0.19 of the picture height with the
  box camera; the laptop's 75° camera needs ~3 m (2.2 m = "step back"). `fake_sender --script place` plays it in
  Vrapo!. **Not yet**: the user's review of the Albanian (`CommonStrings.StepBack`, `MoveLeft`, `MoveRight`,
  `ComeCloser`, `RoomToMove`, `SeeFromHeadTo`), a try with the real camera (MediaPipe's out-of-picture joints, the
  0.35 T head, the far limit), the camera setup screen (P3), a light warning (on the box CameraX keeps 30 fps, so the
  picture's brightness would have to come from the Java side), other people in the picture (one pose only).
- **Camera preview stream (protocol v1.1 addition, docs/protocol.md):** JPEG frames over UDP 127.0.0.1:5006, only
  while a game asks (`CameraFeed.Request()`): PC `video.py` (control port 5007), fake player draws a room + the
  scripted player, Android `VideoStreamer.java` via JNI `setVideo` (encodes on its own thread, never delays the
  pose AI). The Java compiles (checked with javac against the cached dependencies); not yet run on MuMu.
- **Cloud: gift cards, Game Pass, updates (2026-10-10, user: "gift cards that activate game pass for x time, system
  updates of the consoles, push new free and game pass games; don't get hacked, no version mismatches, crashes,
  corruptions, exploits"). Researched and built in a cloud session: design, threat model, setup steps, runbooks and
  sources in `docs/cloud.md`.** Two halves: **updates + game catalog are static manifests signed offline** on the
  laptop (release key, `server/cli/tundu.ts release …`, files on R2 `cdn.tundu.al` named by SHA-256), so a hacked
  server can't push anything; a **small API** (Cloudflare Worker + D1, `server/`, no runtime dependencies,
  `api.tundu.al`) does enrolment, codes → days, check-ins, health events and the admin API. Codes: 16 characters (75
  bits + Luhn mod 32 check, no 0/1/I/O), stored as HMAC(pepper), batches inactive until activated, one-time claim in
  one D1 transaction, retries idempotent by request id, max 10 wrong codes per box per day. Game Pass belongs to the
  box (no accounts): signed token (ECDSA P-256, DER; keys pinned per role in `TrustedKeys.java`) + `PassClock`
  (server time + monotonic clock; the floor never goes back). Box client `Assets/Plugins/Android/MoveItCloud.androidlib`
  (Java, `al.moveit.cloud`): verify, rollout buckets, resumable verified download, PackageInstaller (silent as device
  owner: `provision.ps1 -DeviceOwner`), installs only when no game runs (first minute after the box starts, menu idle
  10 min, night 02-05, or safe mode after 3 starts that never reached the home screen), crash reports from
  ApplicationExitInfo, firmware via `installSystemUpdate` (device owner; exact model + fingerprint). Unity:
  `Games/Common/Cloud` (`TunduCloud.cs` bridge, simulated in the editor: any well-formed code adds 30 days, e.g.
  `TUND-UTES-TKAR-TE2R`; `GameAccess`; `GiftCode`), `Shell/Scripts/GamePassPanel.cs` (code entry with the remote,
  Settings → Game Pass, "GAME PASS" badge on locked tiles, catalog can hide games), BoxBuild: versionCode =
  MAJOR*10000 + MINOR*100 + PATCH, release signing from `TUNDU_KEYSTORE*` environment variables, menu *Build Release
  APK (signed)*. **Since 2026-12-25 Dueli!, Volejboll! and Lunapark! are Game Pass's** (`GameAccess.DefaultTier`), the others free, until the signed catalog says otherwise.
  Not yet: the user's Cloudflare account, keys and keystore (**no production keys exist: `releases/keys.json` is
  empty, so builds trust no manifest or token yet**), a real silent update on a box, QR scanning
  with the camera, the user's decisions (which games in Game Pass, prices, card durations; **cards are sold only
  offline, in shops and in person: no payment system, user's decision 2026-10-10**), the accountant (fiscal
  receipts for cards, VAT on vouchers). `npm audit`: undici advisories in local dev tools only; upgrade wrangler ≥
  4.149 and @cloudflare/vitest-plugin ≥ 1.4.0 after 2026-10-22. **Checked on the laptop 2026-10-12**: server tests
  (49 + 14) and the Java tests (33) pass on Windows, Gradle builds the plugin into the APK, on MuMu the client starts,
  fails DNS for api/cdn.tundu.al quietly and a typed code ends in "Nuk ka internet" (`no_identity` = never enrolled);
  the Game Pass screen (16 fixed code places, ↑ ↓ follow the drawn keypad) is covered by `HomeScreenTests`.
- **Hardware sourcing (2026-10-08): `docs/sourcing.md`**: AliExpress links for the samples (checked from Albania,
  prices in lek), Alibaba batch suppliers (boxes with custom firmware/logo, OEM webcams, packaging), the kit contents,
  customs (€22 duty-free, VAT 20%), CE/AKEP, the step-by-step process, unit cost (RK3566 kit €53–82 landed).
  Retail sample prices went up: the recommended sample set is ~€255, not €150–190.
- Then **P3 production UI** (replace IMGUI with **UI Toolkit**, one USS theme from the brand; first-run setup,
  animated home, how-to-play cards, results, sounds; this also fixes washed-out colors on Android), **P4 game polish**
  (Kenney art on `D:\GameAssets_Kenney`: platformer kit, Cube Pets, Input Prompts), **P5 release engineering**
  (release keystore, OTA updates, git, scripted builds).
- **First box: X98K Pro (2026-10-30)**, an RK3566 TV box (4× Cortex-A55 1.8 GHz, Mali-G52 2EE, 4 GB, Android 11
  userdebug, build X98KPRO_20231007) on the user's Wi-Fi (192.168.1.46 since 2026-11-03; it has also been at
  192.168.1.57 and 192.168.100.103: DHCP). **The camera works** (end of this bullet). A fresh APK (63.9 MB)
  installs and runs on it (Vulkan); the only error is the expected "no camera". Inspected with `provision.ps1 -Inspect`,
  which now runs `tools/provision/inspect-box.sh` (details in docs/box-os.md "Phase 1 checklist" and docs/hardware.md):
  **USB cameras should work** (kernel UVC driver and Android's external camera HAL running; the HAL allows 640x480 and
  1280x720 up to 60 fps; the box declares back/front cameras it doesn't have, so CameraX 1.6.2's check fails, but its
  default retry policy completes init once at least one camera exists: read in its bytecode, not tried), **an NPU**
  (0.8 TOPS; MediaPipe can't reach it and the firmware has no NNAPI driver, so the pose AI now runs on it through
  Rockchip's own runtime, see "NPU pose engine" below; the firmware's driver 0.7.2 and runtime 1.3.0 date from 2022, and
  our bundled runtime 2.3.2 works with that driver, a warning only), **no ALLM**, time zone London.
  **Wide open out of the box**: adb on the network with no authorisation (port 5555), setuid `su` (AOSP: `su 0 cmd`),
  SELinux permissive, unlocked bootloader, a fake Pixel 5 fingerprint, patch 2021-10, vendor OTA updaters
  (ABUpdate/Adups, Rockchip), a vendor app store with system rights; the stock launcher (system uid) keeps HTTPS
  connections to a Cloudflare-hosted server. Not provisioned yet (Tundu installed, not the home screen; the junk is in
  `disable-packages.txt`). **GPU-bound, tuned the same day** (user: "tune the GPU"; full table in docs/hardware.md
  "GPU tuning on the X98K Pro"). The first build gave menu 49 fps, Vrapo!/Shpata!/Fluturo! 23–25, Tenis! 22, Sporte!
  13 (GPU 97–99 % at 700 MHz, CPU light, 0.5 GB, no throttling up to 70 °C). Measured with `PerfLab` (switches pushed
  to the box while a game runs) over four rounds, then: **OpenGL ES 3 first** (Vulkan was slower everywhere, menu 49
  vs 58), **HDR off** in `Mobile_RPAsset`, **`BoxGraphics`** per scene on Android only (3D games: render scale 0.8, no
  post-processing (~13 ms a frame), a steady 30 fps with frame pacing on; menu, Bowling, Pikturo!: scale 1 so URP
  draws straight to the screen, 60 fps; Vishu! scale 1, 30), Sporte!'s clouds from a noise texture (`SkyNoise`, the
  `sin()` noise cost ~14 ms), a lighter SportHud. Then **Sporte!** (user: "fix Sporte!"; measured in its events with
  PerfLab's `activity=`): real-time shadows off there on the box (the cost was every surface sampling the shadow map,
  not the map: shadow distance and casters changed nothing) with blob shadows under the athletes, render scale 0.72,
  `Tundu/Athlete`'s dither as a `_FADE` variant (a `clip` anywhere costs Mali its early depth test), athletes merged
  outermost first with the closed pieces culled (second submesh), `Tundu/Toon`'s `_TOON_SIMPLE` on the venue materials
  (no rim/gloss, sky light per vertex), fewer HUD layers (only the chosen card casts a shadow, no faint rims, fewer
  outline copies). **Result (final check, one build): menu, Bowling, Pikturo! 60; every other game, Sporte!'s menu,
  100 m, football and volleyball included, a steady 30 (0–0.7 % frames late)**, 69 °C, no throttling. The box look
  has no bloom, grading or vignette, and Sporte! no real shadows (flatter; in-shader grading would bring the grading
  back cheaply). **The camera, the same evening** (user: "see if the camera works"): an "HD USB Camera" (USB
  32e4:9230, USB 2.0) plugged in before boot works: Android lists it as external camera 109, CameraX's check fails as
  predicted and its retries finish the init after ~6 s, Tundu opens it, and MediaPipe found the user in a very dark
  room (Settings → Kamera shows the skeleton; → there saves `camera-snapshot.jpg`, exactly what the AI sees). **But the
  pose AI on the GPU is far too slow**: ~10 poses/s (90–113 ms a frame) with nobody in view, full and lite alike (only
  the detector runs), ~11 (86 ms, lite) with a person, ~170 ms from the camera to the game (the laptop ~75); the game
  drawn at 10 fps didn't speed it up (its own GPU work keeps the GPU at ~75 %). **And it costs the games**: Vrapo! fell
  from a steady 30 to 22 fps (46 % of frames late) with the AI running. **Android gets the camera only at 1024x768,
  1280x1024 or 1920x1080, 30 fps**: the camera lists one rate per size (MJPEG 640x480@120, 800x600@60, 1280x720@60,
  the rest @30), and the external camera HAL bounds each size by the first `FpsList` entry at least as tall in
  `/vendor/etc/external_camera_config.xml` (1280x720 gets 1024x768's 30) and drops faster rates
  (`getFrameRateList: failed to get supported frame rates` in logcat), so those sizes vanish. That HAL also only ever
  offers [f/2, f] fps ranges ([15, 30] here), so `CameraSource` keeps the default. The camera's own modes are in
  `/sys/bus/usb/devices/<port>/descriptors` (UVC descriptors). **Low light (2026-10-31)**: the user's evening room
  gave a nearly black picture (Vishu!'s mirror mean 31 of 255) while the camera kept 30 fps; with root,
  `su 0 v4l2-ctl -d /dev/video9 --set-ctrl=gain=100,gamma=160,saturation=100,exposure_auto_priority=0` took it to 107,
  still 30 fps (the camera had gain 0 and exposure priority on). Android's camera API reaches none of these controls
  on this box, so **the camera service sets them itself** (user: "yes, apply them"): `CameraTuner` measures the middle
  of the picture 4x a second and steps a 6-level ladder (gain share 0..1, gamma and saturation x1..1.9 / 1.83 of their
  defaults; level 4 = the evening room's settings) up below mean 90 (2 levels below 55) and down above 170 (210), one
  step per 2 s, exposure priority always off, set again after a camera restart; `CameraControls` reaches the camera's
  V4L2 node directly where the firmware allows the app (`camera_controls.cpp` in `libtundupose.so`), else `su 0
  v4l2-ctl` (this firmware's su lets any app be root), else nothing (logged once). The stats line ends in
  `light <level> (mean <m>, root|direct)`. For families' boxes: the camera supplier's defaults or the ODM opening the
  node to our app (docs/hardware.md "Low light", docs/box-os.md item 13); a Sony STARVIS camera is the hardware fix.
  **Vishu! on the box (2026-10-31, user: "fix Vishu!")**: it ran ~15 fps with the camera picture; the main cause was
  **heat** (after hours of NPU + GPU + camera the SoC sat at 82-83 °C past its 75 °C trip point: GPU 700 → 200-400 MHz,
  CPU 1.8 → 1.4 GHz; then the menu was 38 fps, Vrapo! 25), which also made per-layer tests noisy until the GPU was
  pinned (`su 0 sh -c 'echo userspace > /sys/class/devfreq/fde60000.gpu/governor; echo 200000000 > .../userspace/
  set_freq'`, put back to `simple_ondemand` after). At a pinned 200 MHz: 10.0 fps → **18.6** after: render scale 0.7
  (`BoxGraphics`), Tundu/Outfit without its per-pixel sRGB round trip (atlas and thumbnails imported as data,
  `DressArtImport` v2; `FastSRGBToLinear` out), the mirror's vignette inside the picture's shader (Tundu/Fx
  `_VIGNETTE`, uv1 on the quad) instead of a full-screen IMGUI layer, and the mirror's frame drawn as its 8 edge
  pieces (`FrameEdges`; as one GUI.Box its clear middle was blended over the whole screen: the biggest single cost).
  The main thread (39 ms a frame, 23.5 fps) was fixed the next evening: see "Heat and frame rate" below (the
  "material property-sheet copying" seen then was a symbol mix-up: those libunity symbols were another build's).
  **Next**: a try with a person in good light (tracking
  speed in a game, the lite/full switch), the camera's lost modes (the ODM's HAL config, or our own UVC over USB),
  camera hot-plug (`CameraSource` starts once: a camera plugged in after launch, or unplugged and replugged, is never
  picked up). The laptop can stand in for the camera: `main.py --preview --host <the box's IP>` (MotionSystem listens
  on all interfaces; the box's clock was 6 s behind the laptop's, which turns Tenis!'s lag correction off). Not known
  whether an RK3576 box is on order (`docs/sourcing.md`; delivery takes 2–4 weeks).
- **NPU pose engine (2026-10-30 night, user: "straight to the NPU")**: the pose AI runs on the RK3566's NPU, the GPU
  stays the games'. **Vrapo! back to a steady 30 fps with the camera AI running** (29.9–30.0, 0–0.7 % frames late;
  MediaPipe on the GPU had pulled it to 22) while the AI runs at ~20 poses/s with nobody in view (the person detector,
  ~41 ms a frame). On the box without a game (`pose_npu_test`): a tracked frame (crop + landmark model) **lite 25.5 ms,
  full 34.4 ms**, the detector ~43 ms; with a person in a game: not measured yet (dark room, nobody tracked).
  **Same answers as MediaPipe**: landmarks within 0.13–0.53 px mean of MediaPipe's own on 1000 px pictures (3.5 px
  worst), world joints within 0.1–0.4 cm (`tools/npu/compare.py --box`). How: MediaPipe's own two models (from the
  .task files) converted to RKNN float16 by `tools/npu/convert.py` (Rockchip's RKNN-Toolkit2 2.3.2, Linux only: a venv
  in WSL Ubuntu on `D:\rknn\venv`, TensorFlow 2.14 + LiteRT), run by our C++ engine (`MoveItMotion.androidlib/src/
  main/cpp/pose_npu.cpp`, `libtundupose.so` from `tools/npu/build_native.py`, Rockchip's `librknnrt.so` 2.3.2 next to
  it in `jniLibs`) that does MediaPipe's steps exactly (`tools/npu/blazepose.py` is the Python reference, matching
  MediaPipe to 0.03 px): SSD anchors, weighted NMS, the crop from the detector's two alignment points (rotated, x1.25),
  crops in MediaPipe's pixel convention (no half-pixel shift: that alone was ~2 px off), heatmap refinement, projection,
  world landmarks turned by the crop's rotation, the next crop from landmarks 33/34, and MediaPipe's VIDEO-mode
  smoothing (One Euro 0.05/80 on landmarks scaled by the body, 0.1/40 on world joints, visibility low-pass 0.1, the
  relative velocity filter on the alignment points). Java: `NpuPose` (JNI), `Pose` (one result format for both
  engines), `PoseEngine` tries the NPU first (models in the APK's assets per chip: `pose_detector.rk3566.rknn`,
  `pose_landmarks_<lite|full>.rk3566.rknn`), MediaPipe GPU/CPU otherwise; auto model full → lite past 34 ms while
  tracking; packets say `src: android-rknn-<model>`; the stats line shows the detector and landmark times. **What made
  it fast** (lite tracking 110 → 25.5 ms): the landmark models without MediaPipe's segmentation mask (its 256 x 256
  upsampling was ~55 of ~96 ms on the NPU), the heatmap output channels first (the converter's NHWC transpose ran on the
  CPU, ~10 ms), our crop writing the NPU's own float16 input (RKNN converted uint8 on the CPU, ~7 ms), the crop in
  fixed point on two cores (11 → ~4 ms). The NPU clock (600 MHz, `userspace`; 900 barely helped: memory-bound) and the
  CPU (1.8 GHz) aren't the limit. **Heat**: after ~1.5 h of the camera AI nonstop (nobody in view = the detector every
  frame) plus games, the SoC was at 81–82 °C, past its first passive trip point (75 °C; then 85): GPU 700 → 600 MHz,
  CPU 1.8 → 1.6 GHz; Vrapo! still ~29.9 fps (since 2026-10-31 the detector runs every 150 ms while nobody is in
  view: "Heat and frame rate" below). **Not yet**: a person tracked in a game (speed, feel), the detector's 29.5 MB
  RKNN file (its depth-to-space layers grow into big transposed convolutions; it only runs while nobody is tracked),
  the APK grew 64 → 77 MB. INT8 models: tried 2026-11-01, not accurate enough ("INT8 pose models" below).
- **Heat and frame rate (2026-10-31, user: "fully optimize everything, reduce the heat and increase the fps")**.
  Measured first (simpleperf with the build's symbols: `tools/dev/box-profile.sh`; `top -H`; `tools/dev/box-heat.sh`,
  `box-scenes.sh`), details in docs/hardware.md "Heat and frame rate with the camera on". Changes: the camera picture
  for Vishu!/Pikturo! handed over raw inside the process (`FrameShare` → `frame_share.cpp` → `CameraFeed`
  `[DllImport("tundupose")]`; the JPEG decode was 15 ms of Vishu!'s 39 ms frame, the encode ~9 % of the app's CPU);
  the pose AI reads CameraX's buffer in place (no Bitmap copy); nobody in view for 2 s = the AI looks every 150 ms and
  the analysis thread sleeps between looks (CameraX converts no frames); the NPU keeps the full model only under 24 ms
  a frame (`NPU_SLOW_MS`: lite on the RK3566; full at ~29 ms kept the NPU 64 % busy instead of 34 %, and switching to
  lite cooled the SoC 77 → 75 °C within minutes); IL2CPP "faster runtime" (`BoxBuild`: the size-optimised code ran
  value-type generics through a slow shared path, 17 % of the home screen's main thread); 60 fps scenes drop to 30
  when nobody uses them for 10 s (`BoxGraphics.Idle`: the home screen counts only the remote, since with someone in
  view its main thread needed ~17 ms a frame and it ran 43 fps with 39 % of the frames late; Bowling, Pikturo! and
  the camera test also count a player in view); the home screen's background is the camera's clear colour; Vishu!'s
  label widths cached. PerfLab: `model=auto|full|lite` switches the pose model at runtime
  (`MotionService.setModel`). **Results** (someone on the couch in view): home screen 30.0 fps steady (60 with the
  remote), main thread 16.9 → 12.5 ms, Tundu's CPU 190 → 120 % of a core, the box's 287 → 197 %, GPU 700 → 400 MHz,
  NPU 64 → 34 %, SoC 77 → 75 °C and falling; Vishu! 23.5 → 29.9 fps (main thread 39 → 20 ms); every 3D game a
  steady 30 with the AI tracking someone (0–0.7 % of the frames late), Bowling 56.6 and Pikturo! 58.8 of their 60.
  The 3D games keep the GPU at 700 MHz, 60–76 % busy: the SoC went 75 → 80 °C over a round of the games, and 10 min of
  Tenis! sat at 80–81 °C with the kernel's power allocator capping the GPU (300–600 MHz at ~100 % load) and the CPU
  (1.6 GHz): 28.6–30 fps. A heat valve (3D scenes one render-scale step smaller above 79 °C) was tried and
  removed: the next 10 min sat at 80.5–81.6 °C anyway, the GPU capped lower (200–400 MHz), Tenis! 26.9–29.5 fps
  (someone was playing, so more AI work: not a clean test, but no gain). The power allocator holds the SoC near its
  set point by itself and hands freed GPU power to the CPU. **The rest is
  firmware** (docs/box-os.md item 20): the CPU governor holds 1.8 GHz for any game's frame bursts, the GPU governor
  700 MHz from ~40 % load, a small passive box. **Not yet**: CameraX delivering YUV to the NPU path (its RGBA
  conversion is ~6 % of a core; done 2026-12-03: "The camera frames as YUV"), a longer idle level (screen saver, camera off), the user's feel of the 30 fps home
  screen and of lite. INT8 pose models were the NPU's lever: not accurate enough (below).
- **INT8 pose models (2026-10-31/11-01, from the heat session: "quantize to INT8, adopt only if as accurate as
  float16"): not accurate enough, float16 stays.** INT8 halves the NPU's time on the RK3566 (the box with no app
  running: lite tracking frame 18.7 → 12.1 ms, NPU 12.3 → 7.4; full 26.4 → 15.6; the detector 32.2 → 18.4, NPU
  28.0 → 14.3; files 3.1 → 1.9, 6.8 → 3.8, 29.5 → 15.0 MB) but loses far too much. Calibration: 200 snapshots from
  the box camera (the family's living room in the evening, people sitting and standing; `D:\rknn\calib`, not in git),
  every 4th held out; `tools/npu/calibration.py` turns pictures into what each model sees (the detector's letterboxed
  frame, the landmark model's tracking crop; also mirrored, other light, the crop moved): 453 detector frames, 157 / 155
  crops. Judged on 25 held-out pictures (20 snapshots, MediaPipe's test picture and 4 copies) with **`compare.py
  --crops`**: every runtime's landmark model on exactly the crop the original model sees. (End to end, on a hard
  picture even float16 lands ~10 px from MediaPipe, because a tiny difference moves the next crop; the clean test
  picture stays at 0.2–0.5 px.) On the box, float16: lite 0.30 px mean / 0.25 cm, full 0.24 px / 0.14 cm. INT8 (w8a8,
  RKNN's "normal" ranges): lite 12.5 px / 10.3 cm, full 13.7 px / 10.9 cm (1.4–2.4 px and ~3 cm on the clean picture,
  5–30 px on the living-room ones). The "mmse" and "kl" ranges are worse (they clip the outputs: world joints 16 and
  135 cm off); 16-bit activations (w8a16) don't exist for the RK3566; Rockchip's automatic hybrid (layers that drift
  stay float16) 11.3 px; float16 for the first third of the network and the output heads 4.8 px / 3.5 cm at 16.7 ms,
  the first two thirds 3.2 px / 1.8 cm at 18.1 ms (float16's time). Every layer alone loses little (Rockchip's
  per-layer analysis): the error builds up over the whole backbone. The INT8 **detector** never missed a person
  float16 found, but found people in 17 of 50 held-out frames where float16 found nobody: often the real guitar
  player (sitting, dim), but also ghosts (a guitar and cushions on the empty couch, which the landmark model then
  "tracked": a ghost keeps the AI at 30 fps, the opposite of saving heat); where both found someone, its first crop
  was ~5 % off in position and size and ~9° in turn. With float16 output heads: 11 of 50, the same crop errors. Heat it
  could have saved, estimated from the full → lite switch (NPU 64 → 34 %, SoC 77 → 75 °C), not measured: ~1 °C with
  someone tracked, ~0.5 °C with nobody in view. Kept: the tool chain (`convert.py --quant --calibration`,
  `calibration.py`, `compare.py --crops`, `pose_npu_test --crop`) and the engine's INT8 path (it writes the NPU's 8-bit
  input codes and dequantizes INT8 outputs itself), which `PoseEngine` never gets a model for. What could work later: a
  model trained for 8 bits (quantization-aware), or a chip with 16-bit activations; check with `compare.py --crops`.
- **Stutter (2026-10-31 evening, cloud session; user: "why does my model stutter so much, but something like the link
  app on steam has perfect tracking?")**. The app is The Link (Masonx, Steam 1285430; see "Stutter, part 2" below).
  Findings: the pose AI itself isn't it (the box runs
  MediaPipe's own models, within 0.5 px of MediaPipe); what differs is everything around it. (1) **The skeleton mirror
  (the corner mirror in the menu and games, Settings → Kamera) drew the newest pose as it arrived**:
  `tools/motion/frame_timing_sim.py` on the box's timing gives a 30 Hz staircase at 60 fps (every frame of a move a
  stall or a double step) and ~9 % stalls/jumps at 30 fps from the camera's and the game's clocks beating (~32 % when
  the AI loses the person twice a second). **Fixed**: `Body.Shown`, the smooth joints interpolated on the camera clock
  by `JointTimeline` (`HandInterpolator`'s timing for all joints: half a camera frame behind, gliding up to 80 ms),
  updated by `MotionSystem` every frame; `MotionDebugOverlay` draws it (< 1 % in the sim). The cursors, Shpata!'s
  ghost, `BodyPuppet` and Vishu!'s clothes were already timed this way: their jerks can only come from the poses
  themselves. (2) **Tracking losses** (the landmark model's presence < 0.5): no pose from that frame, the detector
  (~43 ms) on the next, MediaPipe's smoothing starting over (a jump). Never counted: the stats line now ends in
  `gaps: N camera frames skipped, M lost, worst X ms, frame age Y ms (boot|monotonic clock)` (per 5 s), and the camera
  test screen shows "Kuadro pa AI" / "Trupi u humb" (new Albanian: review). The old "camera fps" counted the
  analyser's calls, so it could never show the AI falling behind; "skipped" can. (3) **Lite is noisier than full**
  (`tools/motion/model_jitter.py`, still frames with camera noise: smoothed, lite moves 0.06-0.27 % of a torso per
  frame vs full 0.01-0.07 % in good light, 0.13-0.46 vs 0.06-0.20 dim; real cameras are far noisier) and the box runs
  lite since the heat work. (4) **30 fps**: the HAL drops the camera's 60/120 fps modes (USB camera section); a PC app
  with a 60 fps webcam gets half the step and half the blur. (5) **Capture clock**: `captureWallTime` only tried the
  boot clock; a camera whose timestamp source is UNKNOWN (likely the external camera HAL's) stamps frames on the
  monotonic one (the two differ once the box has slept), and a miss timed every sample by when its analysis started. Now it picks the clock that gives an age under a second and
  logs which. (6) The camera picture (Vishu!, Pikturo!'s camera mode) shows the newest frame each game frame: 3-8 %
  of the frames repeated or skipped at 30 fps in the sim, ~0.8 % if held half a frame behind (not done: it costs
  picture latency; the user's call). Also: the cloud compile check was red since 308bc2b (stand-ins out of date, Fly's
  `#if UNITY_EDITOR` code made its test assemblies fail): fixed. **Not yet**: the user's look on the box (the
  mirror, the new `gaps:` numbers with someone moving in front, in their usual light; then lite vs full with
  PerfLab `model=`), a recording from the camera test screen (OK) to replay, the HAL's `FpsList` for 640x480@60.
- **Stutter, part 2 (2026-11-01, user: "the camera should be more than enough; there shouldn't be any stutter; The Link
  gets a perfect skeleton with a laptop camera")**; details in docs/hardware.md "The camera, and why the skeleton
  shakes". The branch above was merged into main (the user left the decision to this session). **The camera** is an
  ELP-USBFHD01M (OmniVision OV2710, 1/2.7", 3 µm pixels: better than a laptop webcam's sensor). On the box it gives
  1280x720 at 59 fps and 640x480 at ~90 even at night, but **those modes are 1:1 crops of the sensor's middle**
  (1.5x zoom: a standing adult then needs ~3 m to fit head to toe, not ~2.2 m); 1024x768 (what Android gives us, 30
  fps) keeps the full height. Android drops the 60 fps mode although this box's `FpsList` lists 1280x720 at 60
  (probably the camera's 60.0002 against the bound 60.0). **The shake is mostly the picture, not the camera or our
  code**: `tools/npu/shake.py` (same synthetic camera noise on real box snapshots vs MediaPipe's clean photo, tracked
  like the box) gave lite raw steps of 12 % (wrists) / 4–6 % (shoulders, hips) of a torso per frame on the evening
  snapshots (people sitting with a guitar, gain on) against ~1 % on the photo at the same person size; full −30 %; the
  crop also run mirrored and both answers averaged −20–35 % (two model runs a frame); area-averaged crops no gain.
  **The Link** almost certainly runs MediaPipe Pose (its settings: "pose detection confidence and tracking confidence,
  both default 0.5"; CPU only) with a 720p 60 fps webcam in a bright room, draws the skeleton on the very frame it came
  from, and triggers keys from held poses with a 90 % / 30–50 % on/off gap. **First real test** (the merged build on
  the box, 01:28 the same night: the user standing ~2.5–3 m away, head to feet in the picture, light grey tracksuit
  against white walls, tuner level 4, lite; `motion-service-py/sessions/box-2026-11-01/`, gitignored), scored with
  **`tools/motion/shake_report.py`** (the shake = the packets minus their path smoothed both ways, on frames where
  the player holds still): 91.8 s at a steady 30 Hz, the person never lost, 0 camera frames skipped (the `gaps:`
  counters); still shake RMS head 0.8 %, shoulders 0.55 %, hips 0.9 %, elbows 1.5 %, knees 2.1 %, **wrists 4.5 %,
  ankles 3.6 % of a torso** (~12 / ~10 px on a full-height 1080p mirror), a jump over 3 % in ~20 % of their still
  frames; the laptop's recording (MediaPipe full, the user close to its webcam, torso 506 px of its picture against
  175–216 px here) gives wrists 1.7 %, head 0.3 %, shoulders 0.25 %. Frames are ~47 ms old when the AI starts on them
  (the camera HAL's buffers and conversions), ~70 ms when the pose is out. **Full on the box (second test, 02:02)
  shook just as much** (wrists 4.5 %, head 0.7 %) and didn't keep up while tracking (32–41 ms a frame, 24–27
  poses/s, 14–23 camera frames skipped every 5 s, frames ~65 ms old): lite stays, auto. **Holding still for real**
  (a baseline at 02:35, 1024x768, ~26 s still, brighter: tuner level 3) the skeleton barely moves: wrists 0.43 %, head
  0.26 %, shoulders 0.23 %, ankles 0.79 % of a torso (~0.6–2 px on a full-height 1080p mirror), as steady as the
  laptop; the first tests' "still" frames were pauses inside movement. **What's left is in movement**: wrists and
  ankles land > 20 % of a torso off their path in ~2–3 % of the moving frames (probably motion blur at 30 fps with a
  dim room's long exposures). **1280x1024** (PerfLab `camera=1280x1024`: `CameraSource.request`, `MotionService.
  setCameraSize`, an exact-size `ResolutionFilter` because CameraX prefers 4:3): lite kept 30 fps, frames ~7 ms older,
  the AI ~2–3 ms slower, ankles glitched less while moving (> 10 % off the path in 2.2 % of the frames vs 6.8 %),
  wrists the same: not worth ~10 ms more delay, the default stays 1024x768. **A 10 ms exposure** (manual, root
  `v4l2-ctl`; auto was ~30 ms): darker and noisier, still poses shook more, the player was lost twice a minute, and
  the moving jumps didn't drop: motion blur isn't the main cause, auto stays. The camera's auto exposure hardly
  re-adjusts (it keeps a manual value's brightness unless far off: history-dependent). **A one-frame jump gate for
  hands and feet: not adopted** (`tools/motion/jump_gate.py` on the recordings: true one-frame spikes ~0.6–1.3 a
  minute per wrist or ankle, while the gate held back 6–30 real fast moves a minute; the "off the path while moving"
  numbers were mostly real fast movement). So the pose data is clean (steady still, nothing lost, rare spikes): the
  remaining stutter has to be found on the screen. **Found on the screen** (`adb shell screenrecord` of Settings →
  Kamera while the user moved, `tools/motion/screen_judder.py`): that screen gets `BoxGraphics`' default 60 fps with
  someone in view but its IMGUI needs 18–21 ms of the main thread: 34–45 fps, 53–70 % of the frames late, an uneven
  mix of 1- and 2-refresh frames; in the video the fastest joint stalled for a frame in 13.5 % of the moving frames and
  lurched in 13.1 %. The pose data is even, its drawing isn't. **Fixed**: `BoxGraphics` gives `MotionDebug` a steady
  30 (30.0 fps, 0 % late, main ~13 ms; a new recording: 96 % of the pictures exactly two refreshes apart, before 62 %).
  **The skeleton sometimes not drawn at all** (user, 2026-11-01: "the view of the skeleton doesn't render at all
  sometimes, even when I'm in front"): every scene builds its own motion rig, the menu's lives on (DontDestroyOnLoad)
  and later scenes' rigs remove themselves at the end of their first frame; `RecognitionLab` and `MainMenu` took the
  overlay with `FindAnyObjectByType`, which sometimes returned the doomed duplicate, so the real overlay stayed as the
  menu's settings panel had left it: hidden (Settings → Kamera showed nothing; back home the corner mirror stayed
  gone). Both now take `MotionSystem.Instance`'s overlay, and the menu shows it again on every start. Checked on the
  box: Settings → Kamera drew the full-screen skeleton and the home screen's corner mirror came back every time.
  **Not yet**: the user's look at it; its IMGUI cheap enough for a true 60; the home screen at 60 while the remote is
  used ran ~32 fps with 57 % of the frames late (the same kind of judder while navigating); camera
  sharpness 2 → 0, the tuner setting the exposure itself, a
  skeleton drawn over the camera picture of the same frame (The Link's look), the frame age (~46 ms before the AI
  starts; the HAL keeps 4 buffers: `NumVideoBuffers`). The box runs the build from 13:36 on 2026-11-01 (all of the above, the camera test at 30, the
  size switch with its startup fix).
  **Hands circling in front of the body** (the user's recordings at 13:12 / 13:17 box time; `tools/motion/wrist_jumps.py`,
  docs/hardware.md): the one place where the data isn't clean. Holding the TV remote made the right hand jump far more
  (30 vs the left's 4 in 41 s). Without it both hands jump alike, ~30 a minute each in nonstop circles, **~85 % while
  that hand passes in front of the chest** (2.9 % of those frames, 0.5 % beside the body): with the forearm pointing at
  the TV the hand hides it and the model pulls the wrist toward its elbow for 1-7 frames (the forearm in the picture
  about half its length, ~0.8 in 3D). Every frame was analysed, 30 fps, bright enough: the model's limit on that pose,
  not the camera or our pipeline. A gate for exactly that (`--gate`) removed 1-5 of ~25 jumps a hand and held back real
  jabs: no filter fix. **Next**: the same circles with the full model (PerfLab `model=full`, a test only: ~25 poses/s
  here); if it's much better, the fix is making full keep up at 30 fps (or a stronger chip); else record the camera
  pictures with the poses (a build) and try MediaPipe's models on them on the PC.
- **The Link, observed (2026-11-01 evening, user: "I bought The Link, its performance is very good, analyze its code
  for the pose skeleton; I feel we can do better")**; details in docs/hardware.md "What The Link runs". A Nuitka-compiled
  Python 3.11 program (constants encrypted in the file), observed read-only while running: **MediaPipe Holistic** (legacy
  `mp.solutions`, CPU) with the **full** pose model (heavy/lite not loaded) plus hand and face models, confidences 0.5,
  MediaPipe's default smoothing and **no smoothing of its own**, OpenCV DirectShow MJPG **1280x720 at 60 fps** by default
  (640x360 / 424x240 at 30 as a performance fallback), one loop that reads, runs Holistic, draws on that same frame and
  shows it; a thick stick figure (pose points + neck and spine from the shoulders' and hips' middles, wrists as dots, the
  hand model's 21 points). No secret: stock MediaPipe full on a laptop CPU at the camera's rate, drawing locked to the
  picture. On the box full costs 25.5 ms a tracked frame idle (NPU 20.1; lite 20.4 / 15.0), 32–41 ms in a game; its NPU
  time: early 128/64-px layers ~45 %, the heatmap head ~13 %, three CPU-side output reshapes ~1 ms (lite has them too).
  **Correction**: the camera's 640x480 MJPEG mode is a 2x2-binned 1280x960 window (1.13x zoom, up to 120 fps), not a
  1.5x crop (1280x720 and 800x600 are). **Lite vs full on identical box-camera frames** (a 75 s routine recorded with
  the user, `routine-20261101`): in 2D lite is close to full except in fast punches/waves (wrists > 30 % of a torso
  apart in 5–12 % of those frames, < 1 % while calm); **in 3D full is far steadier** (a forearm > 25 % off its length
  in 4.2 % of the frames against lite's 27.9 %); full was right on bent arms and hands near the face, but swapped left
  and right and lost the person for 0.4 s when the user walked up close with the head out of the picture. New tools:
  `tools/motion/box_clip.py` (records the camera's raw MJPEG + capture times on the box with root `v4l2-ctl` while
  Android's settings are in front, light set like `CameraTuner`), `clip_models.py` (MediaPipe lite / full on the clip →
  recordings in the box recorder's format), `model_errors.py` (only the impossible: one-frame spikes, 3D bones changing
  length, lost frames, two models' disagreement), `clip_video.py` (side-by-side H.264 video, each model's skeleton on its
  own frame), `mjpeg_clip.py` (reads a clip). **Full at 30 fps (the same evening, user: "make full fit")**: the
  output reshapes out of the models (`convert.py`: `drop_output_reshapes`), the heatmap read as float16 (only Refine's
  windows converted), and the landmark crop pipelined with the NPU run (`PoseNpu::Prepare` / `RunJob` behind a lock on
  the crop box; `PoseEngine.submit` + its `pose-npu` thread, which sends each pose; the detector stays synchronous):
  full's tracked frame 27.5 → 23.6 ms serial on the idle box, the NPU's part 19.2 ms with the crop beside it; outputs
  bit-for-bit the same; the pipelined order checked on the recorded clip (`pose_npu_test --clip --order
  serial|pipelined|threads`, built for API 30 to decode the clip with AImageDecoder). Auto keeps full while the NPU's
  part stays under 31 ms (`NPU_SLOW_MS`). Built and installed on the box (APK 2026-11-01 20:26, models in
  `motion-service-py/models`, the previous ones in `D:\rknn\models_before_flat`). **Measured in the app** (the user
  playing Vrapo!, box at 78–82 °C, `tools/dev/box-ai.sh`): with full the AI holds 30 poses/s with 0 frames skipped
  (NPU part 21–29 ms), **but the game drops to 25–29 fps (8–32 % late)** against lite's 29.6–29.9: the NPU and the GPU
  share the memory bus (full's landmark model moves 41.5 MB a frame, lite's 26.3), and the game is back at 30 the moment
  nobody is followed; a 400 MHz NPU clock doesn't help. The auto rule (NPU part > 31 ms → lite) would keep full there.
  **Decided (user: "sure")**: the model per scene in `BoxGraphics.For` (`Settings.Model`): lite in Vrapo!, Shpata!,
  Fluturo!, Tenis!, Sporte!; "auto" (= full, lite only if the NPU can't keep up) in the menu, the camera test, Vishu!,
  Pikturo!, Bowling; applied on every scene load (`AndroidMotionService.SetModel`, ~0.6 s to re-open, then the
  detector), PerfLab without `model=` falls back to the scene's. Built and installed 2026-11-01 20:21; the switch
  checked on the box. **Not yet**: those full scenes' frame rate with someone in front (Pikturo! and Bowling aim at
  60). **The picture** (user: "the camera quality looks very bad"): at equal light (manual 33 ms exposure, white
  balance fixed) 1024x768, 1280x1024 and 1920x1080 are equally sharp and noisy, the JPEGs are high quality: it's the
  evening light (full gain, ~28 ms exposure at most for 30 fps; a fixed 33 ms gives 23 fps) and our brightening
  (`CameraTuner` level 5: gamma 190 clips and drops the mid-tone signal-to-noise 41 → 25; level 3 keeps 40). Raw
  captures in `motion-service-py/sessions/clips/fixed` (gitignored).
- **Picture filters for the pose AI (2026-11-09, user: "I need to understand how the AI model works on the box and
  evaluate what others do, e.g. edge detection, filters, post-processing the video, to always get the best results")**.
  Explainer (the pipeline step by step with the box's timings, what the model sees, the test, Kinect / EyeToy / Nex /
  The Link / research, ranked fixes): https://claude.ai/artifact/KGbirikRRZNidbsAnEvzgx. Details and numbers in
  docs/hardware.md "Picture filters for the pose AI". **`tools/motion/filter_bench.py`** ran MediaPipe lite and full on
  the routine clip through 15 filters, on a two-stops-darker copy (`dim`) and with a control (JPEG 95 = the noise floor).
  Findings: in usable light no filter improves the skeleton (switching lite → full does: 3D forearms off 14.7 → 3.6 % of
  frames); edges only = found in 0 of 2,250 frames, grayscale missed the first 8 s, sharpening/edge boosting hurt the
  detector; denoising barely matters. In the dark copy the **person detector** is the weak link (found after 22 s, lost
  33 %); brightening made it worse (36 s); **CLAHE on the detector's input only, while nobody is followed** (`find-clahe4`)
  found the player in 1.2 s, lost 2–6 %, tracking accuracy unchanged, but tripled **ghosts** on the empty couch (the
  guitar: lite already finds it in 73 % of one empty-room clip unfiltered); an **upright check** on tracks (nose above
  the shoulders, shoulders above the hips) removed nearly all ghosts and rejected none of the player's frames. The
  camera tuner metered 97 on the routine while the player was at 50 (the bright tabletop). **Both are now in the NPU
  engine** (user: "yes, add both"; `pose_npu.cpp` `LocalContrast` in `DetectorInput`, `Upright` on a new track's first
  15 runs; the stats line counts "N ghosts"; `TUNDU_NPU_BOOST=0` / `TUNDU_NPU_UPRIGHT=0` turn them off for
  pose_npu_test). On the box with the real engine: the dark clip found in 848 of 900 frames (old 238), the normal clip
  unchanged, empty-room ghosts 15.6 % → 0 %; +4.7 ms CPU per detector run. **The box runs it** (APK of 2026-11-10
  09:50, no errors, the stats line ends in "N ghosts"). **A real dark room** (curtains closed, the camera's own picture
  13 of 255, the tuner at level 5; an 80 s raw clip `sessions/clips/dark-20261110`, the user in view from ~15 s): live
  the app found and tracked the user, 0 ghosts; on the clip the new engine found them in 281 / 421 of 2400 frames
  (lite / full) against the old 31 / 22, from 60.6 s instead of 74.4 s, but still missed their first ~45 s in plain
  view: the grain wins. **Superseded the same day** (next bullet): the detector's input is now area-averaged and
  averaged over frames, and the local contrast is no longer used (on real grain it hurt: it had won on the synthetic
  dim copy only); the upright check stays. **Not yet**: the tuner metering on the player (and a "more light" hint);
  the camera placed at the TV, not low on a table.
- **Tracking that listens to the model (2026-11-10, user: "my current tracking model is not good enough: it doesn't
  stay stable, glitches, doesn't always read inputs, hands don't get tracked correctly; restrictions: bad lighting,
  the box's processing power; fix my model to be production ready"; they pointed at The Link's folder as the bar).**
  Details and tables in docs/hardware.md "Tracking that listens to the model". The models stay MediaPipe's lite and
  full on the NPU; the engine around them changed (`MoveItMotion.androidlib/src/main/cpp/pose_trust.h`, used by
  `pose_npu.cpp`), measured first in **a lab on the recorded box clips** (`tools/npu/tracklab*.py`, WSL + LiteRT: the
  engine in Python, variants, a scorer, contact sheets) against **a teacher**: MediaPipe's *heavy* pose model (from the
  MediaPipe files in The Link's folder, copied to `D:\rknn\work\heavy`; far too slow for the box) run six times a
  frame on nudged and mirrored crops, the median; "bad" = a joint more than a quarter torso from it. Findings: (a)
  **the landmark model's heatmap head, which MediaPipe only uses to nudge positions, is the model's opinion of its own
  answer**: its score under a landmark tells a wrong wrist from a right one with AUC 0.98 (lite), the low-passed
  visibility the games gated on 0.72 (it flagged none of the bad frames); (b) MediaPipe's visibility low pass (alpha
  0.1) made a limb count ~6 frames late when it came back into view; (c) one frame with a pose score under 0.5 ended
  the track (the detector then needed 19 frames in evening light, 12 s in the dark room); (d) the full model reads
  someone walking up close as seen from behind (left and right exchanged) for up to a second; (e) the detector's
  bilinear shrink lets a dark room's grain straight in, and yesterday's local contrast amplifies real grain (0.3 % of
  the dark clip's frames found); (f) decoding from the heatmap's peak, anti-aliased or brightened landmark crops, and a
  hand model (a hand is ~18 px at 3-4 m, a smear when it moves) bring nothing. **The engine now**: (1) a **trust**
  0..1 per landmark from the heatmap's score under its final position (0 under 0.15, 1 from 0.40; a landmark with
  nothing under it moves onto a clear peak elsewhere); (2) **hold**: an unsure sample is pulled toward where the
  landmark was, riding on the torso's own move, before MediaPipe's filters (sure samples pass exactly as before: lag
  unchanged; hidden limbs rest); (3) the **visibility** sent to the games = the model's, low-passed with alpha 0.5,
  capped at 0.25 + 0.75 x trust of that frame (docs/protocol.md): every game's own visibility gate now skips exactly
  the unsure samples, with no game code changed; (4) a **left/right guard** (clearly facing the camera, then within
  0.25 s clearly seen from behind: sides put back, at most 30 frames, only that direction so a flip can't be locked
  in); (5) **coasting**: someone followed for 15+ frames survives 6 low pose scores in a row (the stats line: "N
  dips" next to "lost"); (6) **the detector's eyes** (`DetectorEye`): the picture shrunk by block averaging, the last
  four frames kept, a look at the newest alone or at their average by turns, brightened by a gamma when dark; the
  service's idle looks every 250 ms (was 150) with the three frames before each look watched (`PoseNpu::Watch`,
  `MotionService` `IDLE_WATCH_MS`). **On the box** (the real NPU engine on the clips, `pose_npu_test --clip`, old
  against new, scored against the teacher): routine clip, bad frames a minute per joint: lite wrists 18.3 → 13.5,
  elbows 8.0 → 4.0, shoulders 3.6 → 0.4, hips 4.0 → 0.8; full wrists 15.9 → 4.0, elbows 14.3 → 3.2, shoulders 12.3 →
  3.2, frames without the player 18 → 0; the sent visibility's AUC for bad wrist frames 0.76 → 0.91 (lite); hidden
  ankles' step per frame 3.3 → 1.8 % of a torso (legs behind the user's table); **the dark-room clip: the player in
  281 → 2239 of 2400 frames (lite; 2279 with the idle looks), 421 → 2283 (full), found from the first frame instead
  of after 60 s**; ghost tracks on the empty couch 56 → 8 (lite), 37 → 1 (full), none shown; a detector look 43 → 41
  ms, a tracked frame as before; Tenis!'s swing detector reads the same swings from the new output (101 a minute
  against 104, real / glitch 120 / 7 against 123 / 8). **The C++ is checked against the lab on the PC**:
  `tools/npu/trust_check.sh` replays the lab's raw model answers through `pose_trust.h` (g++ in WSL): positions within
  0.0007 px, everything else equal, the detector's inputs equal to the bit; run it after changing either side, and
  change both together. **What it doesn't change** (said to the user): where the picture has no answer there is none
  (hands at 3-4 m in evening light are the picture's limit: lite still puts a wrist a quarter torso off ~13 times a
  minute in a routine of punches and waves); the levers left are more light and the camera at the TV, the full model
  in every game (needs NPU time: an INT8 model trained for quantization), the camera's 60 fps modes.
- **The engine live in the app, and the camera picture's cost (2026-11-11, the same task; docs/hardware.md under that
  name).** Live with the first build, in the user's dark room: someone who stood up was found within ~10 s and followed
  with full at 30 poses/s, 0 skipped / lost / dips / ghosts; the idle looks 3.7-3.8 a second. Then Vishu! was opened and
  the AI got only 20-22 frames a second (41-45 skipped every 5 s). A profile of the camera thread
  (`box-profile.sh -t pool-5-thread-1`): **76 % in `FrameShare.nativeOffer`**, the camera picture for the game, which
  resampled every pixel on its own even at the camera's own size (Vishu! asks for 1024 px since its rework: ~34 ms a
  frame; at 640 ~14-20 ms, which Lunapark! and Pikturo's camera mode paid), and 18.5 % in my detector shrink of the day
  before. Measured with **`pose_npu_test --selftest`** (new: each routine's ARM code against plain C byte for byte, and
  its CPU time by the thread's own clock, on the hot box with a game running): the arithmetic isn't what costs, **a loop
  that reads several camera rows side by side stalls the in-order A55 on every cache line** (the shrink in plain C
  13.3 → 6 ms just by going one row at a time; with NEON 2.4-2.9). Now (`frame_scale.h`, new; `frame_share.cpp`;
  `DetectorEye::Shrink` in `pose_trust.h`): the picture is a copy (2.2 ms a 1024 x 768 frame) or exactly half, the
  average of each 2 x 2 (1.7-2.0 ms); a blend to any other width (8.5 ms at best) is gone. **The box hands the game the
  camera's own size or half of it, the smallest that is still at least three quarters of the asked width**
  (`SharedSize`; `CameraFeed.RequestWidth`'s doc, docs/protocol.md): Vishu!'s 1024 stays full, the default 640 becomes
  512 x 384. Chosen from **`tools/dev/box-cpu-ab.sh`** (new, + `box_cpu_summary.py`: PerfLab settings A/B with each
  thread's CPU; PerfLab `video=<width>`, new, is `CameraFeed.WidthOverride`): in Lunapark! a 1024 px copy only moved the
  work to Unity's main thread (34.4 fps uncapped at a pinned 300 MHz, main 22.7 ms; the 640 blend 35.4 / 20.0), half
  size gave 39.6 fps, main 16.1 ms, the app 147 % of a core instead of 172, the NPU 15.6 instead of 17.3 ms a pose.
  **After** (the APK of 2026-11-11 21:01, on the box; its `libtundupose.so` is the repository's byte for byte): Vishu!
  with nobody in view, the camera thread 76 → 16 % of a core and 17 → 33-34 frames a second; with the NPU loaded like
  one followed person 30-31 poses/s and 0 frames skipped; on the home screen someone sitting at the picture's edge
  followed at 30 poses/s with 0 lost and 1-13 dips coasted through every 5 s. `trust_check.sh` passes with the new
  shrink. Also: **`CameraFeed.Release` no longer destroys the feed at once** (a scene that asked in the same frame, one
  camera game loaded straight after another as PerfLab's `scene=` does, got a feed that died at the end of the frame:
  Vishu! showed the doll and no picture, and measured a false 28 fps); `pose_npu_test --people 2 --clip` replays a
  recording in the two-player mode (the routine clip: the one person's pose in all 2250 frames). **Seen and left open**
  (told to the user): (1) **Vishu!'s frame rate on a hot box**: 22-24 fps with nobody in view, 15 fps uncapped at a
  pinned 300 MHz with a person's NPU load, against 28 without the camera picture: the reworked mirror's cost (its
  passes, the 3 MB frame copied twice and uploaded), not the tracking; half size would give +19 % for a softer picture.
  (2) **Someone half in view makes the detector flicker**: in Lunapark!'s hall a person sitting at the edge and moving
  was found on the detector's crop and lost on the next frame's 32-37 times every 5 s for half a minute (the hall at
  26.7-28.6 fps), then followed steadily; new tracks get no coasting (they could be ghosts); an idea, not tried: look
  only four times a second while tracks keep ending young. (3) **Who is the player**: the engine follows whoever the
  detector ranks first and now holds on to them through low scores; before, a person the model was unsure of (on the
  couch at the edge) was dropped several times a second and the detector chose again each time, which gave someone
  stepping in front of the TV their chance. The same change keeps a player who dips for a frame from being swapped for
  a bystander. Choosing the player on purpose needs recordings with two people in view: none exist, and **the camera
  wasn't recorded for this without the user's say** (a person sat in view). **Not yet**: the user's play test of all of
  it (standing at TV distance, the dark room, Vishu!'s clothes and Lunapark!'s booths with the AI now getting every
  frame, the 512 px picture's look in Lunapark! and Pikturo's camera mode).
- **Vishu! on a hot box, and the detector's back-off (2026-11-12, the user: "do this task here" for points (1) and (3)
  above; docs/hardware.md "Vishu!'s frame on a hot box" and "The detector's back-off for someone half in view").**
  Profiled first: Vishu!'s main thread spent ~30 % in IMGUI and 18 % copying each 3 MB camera frame twice, its render
  thread ~50 % in the Mali driver's work for IMGUI's ~160 draws a frame; on the hot box (81-84 °C, GPU 200-400 MHz) the
  GPU is ~100 % busy. Now: (1) the HUD's pictures and panels are **one mesh** (`Games/Common/HudBatch`, shader
  `Games/Common/Resources/TunduHudBatch.shader`): `DressGame.OnGUI` runs its HUD code twice on a repaint, pictures into
  the batch (drawn with `Graphics.DrawMeshNow` inside OnGUI), then the words, thumbnails and cursors with IMGUI; it
  matches IMGUI's colours within a level (IMGUI writes an sRGB texture's decoded sample unconverted); ~26 IMGUI draws
  left. (2) The camera picture is **uploaded by Unity's render thread straight from the plugin** (`frame_share.cpp` keeps
  a ring of frames, `tundu_frame_keep/pick/request`, `GL.IssuePluginEvent`; `CameraFeed.ShowNative`, OpenGL ES only, the
  texture has no CPU copy): no copies on the main thread, for every camera game. (3) The mirror's denoise and downsample
  only over the part of the picture on screen (`MirrorLook.NewFrame(..., shown)`). (4) The room's blur and the player
  map are one small texture (Tundu/Mirror reads 2 textures a pixel, not 3; it skips the room's maths under the player
  and with nobody there, and the vignette's roots in the middle). (5) Tundu/Outfit reads the room's light per vertex.
  Switches to compare: PerfLab `feed=copy`, Vishu!'s `hud=imgui|off`, `mirrorcrop=0`, `mirrorprep=0`. Tried and taken
  back (no measurable gain, would only risk the look): the player map at 1/16, cheaper roots in the denoise. **Results
  as it runs on the hot box: 22.7-23.8 → 27.4-28.1 fps with nobody followed (frames late 42-51 % → 11-16 %), 22.6 →
  26.7 with someone followed**; main thread 25 → 16 ms, render 21 → 7 ms, the app's CPU 158 → 125 % of a core; right
  after the final install 29.2 fps. The same look (screenshots compared on the box and in the editor; the play tests
  pass). **The user's call, not changed**: a 512 px picture gives another ~+3 fps there for a softer picture.
  **The detector's back-off** (`pose_npu.cpp` `YoungEnd`/`BackingOff`, `TUNDU_NPU_BACKOFF=0` off): after 3 tracks that
  ended young within 2 s the detector looks 4 times a second while nobody is followed, until a track lives past 15 runs.
  On cropped versions of the routine clip (`tools/motion/clip_crop.py`; `pose_npu_test --people 1 --clip`, new) it
  changes nothing where the player is in view and cut detector runs 8 % with the player mostly out; the live storm it is
  for wasn't reproduced (needs a recording). **Who is the player: waiting for the user's recordings** (two people, the
  brief's first step: someone on the couch at the picture's edge, then a second person stepping in and playing; a player
  with someone walking past; the sitter alone; a child if possible; daylight and evening light; `box_clip.py` with the
  app paused). Research so far: Kinect knew up to six people and fully followed two, games chose one (the closest, or
  whoever waved); Nex Playground asks families to keep non-players out of view, reviewers still see bystanders confuse
  it. On the box's snapshots of 2026-11-01, knees ~0.74 torso lengths below the hips standing and -0.17..+0.06 sitting
  on the couch: a usable "sitter" signal. **Not yet**: the user's look at Vishu! on the box, the recordings.
- **Two players after the tracking rework (2026-11-12, user: "the tracking for the 2 player mode in tennis was terrible;
  [since the rework] it's not working for 2 people at all, very slow, very unresponsive")**; details and tables in
  docs/hardware.md "Two players after the tracking rework". The box's log of their Versus match: both followed all along
  (2/2, 0 lost), but one player's swing detector ignored 14 moves as glitches in ~70 s while 6 swings got through, seen
  ~100 ms late (one player: 82-86). No two-person recording exists, so **two-person clips from the routine**
  (`tools/npu/two_clip.py`: two windows side by side, the right one 37.5 s later; wide, close (each crop holds part of the
  other, as in a match), dark and far), run on the box (`pose_npu_test --people 2 --rate 30 --clip`, a line per person
  with its track) and scored per person against the heavy teacher, with Tenis!'s swing detector on each one's samples
  (`tools/npu/two_score.py`; against the teacher at 30 a second). Found: the rework **tracks two people better** (close
  clip: one track each instead of seven, 2.0 s of pausing gaps instead of 7.3; dark and far: both followed in 1160 frames
  instead of 131) but its **trust's visibility** (quick, capped by the heatmap: the positions are fine) drops in a blur, and
  `SwingDetector` skipped every sample under 0.6 and **dropped a swing under way at the first one**: at 15 poses a second a
  swing has 2-3 fast samples (close clip, strong swings found 74 / 54 % → 54 / 54 %; the trust off 72 / 62 %). And **15
  poses a second** itself (since 2026-11-05) costs a quarter to a third of the strong swings and ~50 ms against one player.
  **Fixed**: (1) `SwingDetector.MinVisibility` 0.6 → 0.45, an unsure sample skipped also mid-swing (close 54 → 67 %, one
  player 76 → 80 %; glitch swings on the routine judged by the full model 6 vs 7 before; the sim unchanged; Volejboll!'s
  hits use it too: its 31 rule tests pass; `swing_replay.py` mirrors it); (2) **the focus**: `PoseNpu::SetFocus(track,
  share)` (weighted turns in `Schedule`), JNI `nativeSetFocus`, `NpuPose`/`PoseEngine`/`MotionService.setFocus`,
  `AndroidMotionService.SetFocus(track, 0.67)` (only changes reach the service; `SetPeople(1)` clears it), and
  `TennisGame.UpdateFocus`: the player the ball is coming to (or who serves) gets two landmark runs in three (~20 poses a
  second, the other ~10), nobody between points and on the waiting screens; close clip, that player: 67 % +66 ms → **76 %
  +33 ms** (3/4 gave 67 %: noise or worse; every frame for both, twice the NPU: 70 % -6 ms); the stats line shows `focus
  <track> 67%`; (3) Tenis!'s two-player match pauses after a player is unseen 0.6 s (`PlayerSlots.Slot.SeenWithin`; was the
  quarter-second `Present`, which two dips at ~10 a second would hit). Test switches `TUNDU_NPU_HOLD/CAP/RESCUE=0` (the
  trust's parts alone), `pose_npu_test --focus-left S`. Volejboll!, Gara! and Lunapark! still split the runs evenly (the
  focus is there for them). **Not yet**: two real people on the box (the user's play test), a two-person recording (needs
  the user's say: people in view), the focus in the other two-player games.
- **Two players on a hot box (2026-11-12/13, user: "the frame rate and processing of movements is very slow on a hot
  box; I need actual optimizations on 2 player mode, both graphical and processing")**; details and tables in
  docs/hardware.md "Two players on a hot box". Measured on a live Tenis! versus match (the laptop playing two scripted
  people over Wi-Fi, `fake_sender --script tennis_duo --alternate --host <box>`; the NPU loaded like two followed people:
  PerfLab `people=2`, `npubench=1`, `npurate=30`; 81-84 °C): 24.8-29.6 fps, main thread 20-26 ms, render 17-21 ms, the
  GPU at 200-300 MHz ~100 % busy; the pose AI kept up (30 runs a second, 0 frames skipped). At a pinned 200 MHz,
  uncapped, the split screen ran 19.6 fps; resolution and the crowd were most of it (0.6 of the screen 26.5, without the
  crowd too 29.9); motion processing under 3 % of the main thread, the scoreboard's IMGUI 9 %. **Changes**: (1) the split
  screen at 0.6 of the screen's resolution as the screen's own (`BoxGraphics.SetSplit` resizes the surface as a versus
  match starts and ends; `Settings.SplitScale` 0.6 in Tenis!, Volejboll! and Gara!; it was URP's render scale with a copy
  on top); (2) Tenis!'s **light crowd** in the split screen (`TennisStadium.LiteCrowd`: the people as one mesh, 2 renderers
  instead of ~25 sections, the heads 6-vertex diamonds (`TennisArt.Diamond`), 30 vertices a spectator instead of 59,
  jumping as one on a cheer; the near end has only that one); (3) the scoreboard's texts without drop shadows on its dark panel, formatted only when
  they change; (4) `useGUILayout = false` in Tenis!, Volejboll!, Gara! and the skeleton mirror. **After**: 27.6-27.8 fps
  at a pinned 200 MHz (+41 %); as it runs (84 °C, the GPU at 200 MHz now 47-92 % busy, the CPU throttled to 1.4 GHz)
  28.7-29.2 fps, 5-9 % of frames late, main 19-21 ms, render 16-17 ms, native memory 277 → 230 MB: the CPU threads are
  the limit now. One 10 s window in six fell to 22-25 fps, before and after (unexplained). **Processing**: 40 landmark
  runs a second (the hitter every frame) cost 1.3-2.5 fps, so the budget stays 30 with the focus at 2/3; left: CameraX's
  YUV → RGBA conversion (11-12 % of a core; gone since 2026-12-03: "The camera frames as YUV"), the NPU thread's ~4 ms of CPU a pose. The box runs this build (2026-11-13
  00:10); the build before both two-player rounds is `builds/android/Tundu-before-2026-11-12-two-players.apk`.
  Volejboll!'s and Gara!'s split screens (the waiting screen with PerfLab `split=1`, pinned 200 MHz, uncapped): 16.6 →
  23.6 fps and ~16.6 → 20-21, still under Tenis!'s.
  **Then their own costs (2026-11-13, user: "yes, do them"; docs/hardware.md "Volejboll!'s and Gara!'s split screens, and
  what a chibi costs")**, measured at the hot box's clocks (GPU pinned 200 MHz, CPU capped 1.416 GHz via
  `scaling_max_freq`) in live versus matches (PerfLab's new `mode=versus`, `track=`). **A chibi's cost is its pixels, not
  its skinning** (lit per vertex +10 %, back faces culled +10 %, no skinning at all +3 %, hidden +33 %): two-sided, and
  Tundu/Athlete's per-pixel light. Gara!'s split screen is CPU-bound (main 32-36 ms: IMGUI a quarter, URP's two cameras 30 %;
  render 30-35 ms: the driver per draw call). Changes: the low-detail chibi lit per vertex (Tundu/Athlete `_VERTEX_LIT`),
  the full one's closed pieces in a culled second submesh (`Chibi.IsClosed`, from the edges), property blocks only on
  change; with the split screen `BoxGraphics.ApplyLite`: the global keyword `TUNDU_LITE` (Tundu/Sky's clouds from two
  octaves, Tundu/Water without foam streaks) and `SportHud.LiteOutlines` (outlined text = one drop shadow); Gara!: a
  low-detail kart (`art/kart/kart.py` `LOW_DETAIL` 0.4: 3,044 triangles instead of 19,690) chosen per camera by a
  `LODGroup` (full from 22 % of the screen's height) and drawn as one combined mesh (`KartModels.LowWhole`), stars and
  gift boxes instanced (`Graphics.RenderMeshInstanced`), no pterodactyls in the split screen, the race HUD's texts cached;
  Volejboll!'s scoreboard cached like Tenis!'s. **After** (live versus, hot clocks, uncapped, new against the old
  behaviour switched back on): Volejboll! 25.6 → 29.8 fps (+16 %), Gara! ~19 → ~24 (+29 %; main 28-32 ms, render 27-31),
  Tenis! 27.5 → 28.4 (+3 %). PlayMode tests of the three pass (14), EditMode 124. The box runs this build (2026-11-13
  12:31); the one before today's work is `builds/android/Tundu-2026-11-13-0010-tennis-split.apk`. **Not yet**: the
  user's play test (the softer split screen, the low karts and vertex-lit chibis at TV distance), URP's offscreen copy
  per split-screen half.
  **Gara!'s round 2 (2026-11-13 afternoon, user: "yes, do Gara!"; docs/hardware.md "Gara!'s split screen, round 2")**,
  measured in live versus races under two conditions: CPU-bound (CPU capped 1.416 GHz, GPU pinned 600 MHz) for CPU
  changes, GPU-bound (CPU free, GPU 200 MHz) for GPU ones; at the hot clocks both limits were within a few percent.
  Profiles: IMGUI draws cost ~0.16 ms each of the render thread. **The race HUD is now one draw call**: its pictures in
  `KartHudAtlas` (one 1024 x 512 texture: item icons, figures, wheel, the track's minimap, dot, block, disc, star) and its
  words as glyphs (`HudBatch.Text`: IMGUI's font through `Font.RequestCharactersInTexture`, rasterised at the size they
  take on the screen, laid out like an IMGUI label; `SportHud.Text(HudBatch, ...)` makes IMGUI's outline copies), drawn by
  `HudBatch` in `KartGame.OnGUI`'s pictures pass (`HudPass`; the calls, popups and hints stay IMGUI); PerfLab
  `hudbatch=0` / `hudtext=0` go back. CPU-bound 25.9 → 28.9 fps (+12 %; pictures render −4 ms main −2, words render
  −2.6 main −2.5); it looks the same (screenshots in the editor and on the box; the ★ is a picture). Also: the world in
  fewer meshes (`KartWorld.MergeScenery`: the scenery per 120 m square instead of static batching, ground chunks 64
  cells, road 150 m; `merge=0` with a scene load; renderers in a camera's view 85-173 → 18-64, fps within the noise),
  `GameAudio`'s volumes read once (they went to Android's preferences every frame: 2 % of the main thread),
  `BoxGraphics.StillVolumes` (no per-frame volume blending for cameras without post-processing; the first scene waits a
  frame for URP's volume manager), PerfLab `census=1` (renderers in each camera's view by kind), `volumes=1`, `clouds=0`;
  `box-profile.sh` takes the busiest thread of a name. Tried and taken back: the full kart as one skinned mesh (no gain),
  the sky's clouds baked into a texture (no gain), a cheaper split-screen sky and the computer drivers held still as baked
  meshes (+6-9 % GPU-bound but their re-bakes cost the CPU as much; neither paid reliably for the look). GPU-bound
  findings: the drivers cost a fixed amount each (hidden +11-20 %, 2.5x their triangles: nothing), the sky +13-15 % when
  off (three of four sessions), 0.5 resolution +9 %, ground/road/scenery 3-4 % each. **As it runs** at the end (84-85
  °C, CPU 1.1 GHz, GPU 200-400 MHz): Tenis! 27.9-28.1 fps, Volejboll! 27.7-28.0, Gara! 23.9-25.1 (both limits again on a
  box that hot); the final build after a rest (82-84 °C, CPU 1.1-1.4 GHz): Tenis! 29.1-29.4, Volejboll! 28.9-29.6,
  Gara! 25.0-26.8 (main 26-28 ms; without the NPU's two-person load 28.9-29.4, main 18: tracking two people is a big
  share of a hot box's CPU). Left as the user's choices (each costs some look): split 0.5 instead of 0.6, the computer
  drivers held still, a plain sky in the split screen. The box runs this build (2026-11-13 20:27). **Not yet**: the
  user's look at Gara!'s HUD on the box and a play test.
- **A performance pass across every game (2026-11-26/27, the user: "performance across all games on the actual box is
  not good. squeeze as much as can without breaking anything")**; details, tables and what each change measured in
  docs/hardware.md "The performance pass across the games". **How a hot box limits a game**: the kernel's power
  allocator shares **905 mW between the CPU and the GPU** (above 75 °C), the CPU's 1.6/1.8 GHz steps cost ~1.5x a cycle's
  energy of 1.1 GHz (OPP voltages), so CPU work saved anywhere becomes GPU clock; at 80-83 °C every 3D game's GPU sat at
  200-300 MHz and most screens ran 28-29.7 fps with ~10 % of frames late. Worst: Sporte!'s football 22.3 fps (GPU: ~74 ms
  a frame at 200 MHz, the eleven athletes ~25 ms, the sky ~7, the crowd ~6.5), Vishu!'s judges 24.5 (two URP cameras),
  Gara!'s waiting menu 25.0 (IMGUI a third of the main thread). **Changes**: the skeleton mirror as one mesh
  (`MotionDebugOverlay` + `Resources/MoveItOverlayQuads.shader`, PerfLab `mirrorbatch=0`: ~34 IMGUI draws a frame
  whenever someone is tracked; the home screen with a player CPU-bound 35.8 → 41-42.5 fps, render thread -4 ms); no IMGUI
  layout pass in the home screen, Lunapark!, Pikturo!, Bowling, Sporte!, the camera test (`useGUILayout = false`); the home
  screen's status line once a second (`AndroidDevice.IsOnline` asked Android's connectivity service every frame: cached
  a second); `Debug.Log` without stack traces in the player (Log only); IL2CPP's C++ compiled `-O2` instead of Unity's
  `-Os` (`BoxBuild` `--compiler-flags=-O2`, checked in the build graph; libil2cpp 73.4 → 77.1 MB; effect within the runs'
  noise, kept); Tundu/Toon's `_TOON_SIMPLE` lit per vertex where there are no real-time shadows (`TOON_VERTEX_LIGHT`:
  Sporte!, Tenis!, Volejboll!, Gara!; flat faces: pixel-identical on the box); the crowd's quads shrunk to where the
  people are (`Tundu/Crowd` `_ClapBox`/`_CheerBox`, `Fans.BoxesFor`: Sporte!'s atlas, also Volejboll!'s, Gara!'s,
  Superboks!'s crowds; Shpata!'s chibi crowds stay whole); Sporte!'s athletes beyond 11 m lit per vertex on the box
  (`Athlete.VertexLitBeyond`, PerfLab `athletelit=pixel`); a 60 fps screen that can't keep 60 runs at an even 30
  (`BoxGraphics.Struggling`, 60 retried after 20-160 s, never while PerfLab sets `fps=`: `FpsSetElsewhere`); Gara!'s,
  Tenis!'s and Volejboll!'s waiting menus in a HUD batch (Gara!: `KartMenu.IPaint`, `MenuPaint`, `RoundRect`; the other two:
  `Games/Common/HudPaint.cs`, `HudPaint` + `HudShapes`, `TennisMenu`/`VolleyMenu.Draw(..., HudPaint)`; the titles and the
  hint line stay IMGUI: the batch's glyphs left a gap after Gara!'s G at 104 px and drew the hint's arrows ↑ ↓ ← → half
  the size; PerfLab `hudbatch=0`; the panels now the race HUD's designed navy, not IMGUI's pale one); Vishu!'s judges'
  camera without per-frame volume blending. Tried and taken back: Sporte!'s two-octave sky (0.5 ms of the sky's 7).
  **Result** (old against new at a hot box's clocks, GPU 200 MHz and CPU 1.104 GHz, uncapped, old, new, old, new; each
  build's runs within 0.6 fps): Sporte!'s football and sprint +3 %, Superboks!'s map +3 %, Tenis!'s and Volejboll!'s
  waiting screens +4 % (render thread -3.3 / -3.5 ms), Gara!'s +2 % (render -4.9 ms), Zana! +1 %, Vrapo!, Vishu! and
  Pikturo! unchanged (no GPU-side change reached them: the GPU is the limit on every screen there); CPU-bound the home
  screen 36.8 → 43.2 fps with nobody in view (main thread -4.8 ms), with someone in view 35.8 → 41-42.5 (the mirror);
  the 60 fps screens that can't keep 60 now run an even 30 (Pikturo! with the painter on the hot box). As it runs the
  tables showed nothing reliable (the gotcha on comparing builds). The box runs build 5 (2026-11-27 17:10,
  `builds/android/Tundu-2026-11-27-perf-build5.apk`; before the pass: `Tundu-2026-11-26-before-perf.apk`). The touched
  games' tests: EditMode 306/306, PlayMode 50/50, their screenshots the same as at the pass's start but for timing. The
  sRGB switch around `HudBatch`'s draw (`GammaBlend`) was checked at the hot clocks: no frame rate, ~1 ms of the render
  thread (the Mali driver doesn't split the render pass). Since then: Sporte!'s far athletes in low detail (its bullet:
  the football +11.7 % at the hot clocks), the camera frames as YUV (the next bullet: CameraX's conversion thread 15 % ->
  2.6 % of a core). **Not yet**: the home screen's 52 tile texts, the firmware's CPU governor (box-os.md item 20), the user's look at the three sports menus' darker panels.
- **The camera frames as YUV (2026-11-28 / 12-03; the performance session's task: "CameraX converts every camera frame
  to RGBA for the pose engine ... take YUV_420_888 instead and have native code read it ... keep the answers the
  same").** Details and tables in docs/hardware.md "The camera frames as YUV". CameraX hands over the camera's own
  YUV_420_888 planes (`CameraSource.frames`, `CameraFrame`) and the native code converts only the pixels it reads, each
  exactly as CameraX did (`src/main/cpp/yuv_rgb.h`: libyuv's Android420ToABGR with its JPEG constants; NEON rows for
  NV12, NV21, I420; `yuv_jni.h` checks the planes): the landmark crop band by band (each of its two threads converts
  the camera rows its next 8 output rows read into its own picture, `CropScratch`, then the unchanged warp: as fast as
  from RGBA; converting the crop's whole area first had cost +2.2 ms a frame, and a NEON warp was 40 % slower than the
  plain C), the detector's rows (`DetectorEye::Shrink`), the game's picture only while a game shows it
  (`frame_share.cpp`, `frame_scale.h`), CameraTuner's samples, a Bitmap where one is needed (`FrameShare.toBitmap`).
  **The same answers**: `pose_npu_test --selftest` (all 16.7 M Y, U, V against libyuv's NEON steps; the rows, the
  pictures, the detector's looks and eight landmark crops from YUV against RGBA, byte for byte), `--clip --yuv` against
  `--yuvrgba` (the same poses on every frame of five runs: the routine with lite and with full pipelined, the dark room
  with the idle looks, two players, Pikturo!'s clip), and live the app checks the first frame of each camera layout
  against CameraX's own conversion (`MotionService.checkConversion`; a difference = RGBA frames for good): the box's
  camera is NV12, all 3,145,728 bytes equal. **On the box** (hot clocks, one APK, PerfLab `yuv=0` / `yuv=1`): CameraX's
  thread 15 % -> 2.6 % of a core in every scene, the whole app 8-17 % of a core lighter, the home screen +4.8 % frames,
  Vishu! +1.5 %, Vrapo! and Pikturo! the same; the camera thread as before where it crops, busier where a game shows the
  camera picture (Vishu! +1.9 %, Pikturo!'s half-size picture +7 %: every pixel converted before its 2 x 2 average;
  2026-12-04 each row's colours summed in pairs in registers instead of written out and read back: 2.68 -> 1.97 ms a
  frame against 1.13 from RGBA, ~2 % of a core less, not measured in the app; two camera rows side by side in one loop
  were slower on the A55: 2.85 ms). YUV
  is the default (`MotionService.YUV_BY_DEFAULT`; PerfLab `yuv=0` = CameraX's RGBA as before). The box runs its own
  build 5 (the A/B's APK, YUV switched by PerfLab only: `builds/android/Tundu-2026-12-03-yuv.apk`). **Not yet**: a
  build with YUV as the default on the box, a person tracked live with YUV frames (nobody was in view).
- **Where the box's power goes (2026-11-28 / 12-04, the user after the pass: "4% is nothing, think of other
  strategies")**; details and tables in docs/hardware.md "Where the box's power goes". Measured with scripts that run
  on the box as root (`unity/captures/thermal-20261128`: `thermx.sh` switches the CPU's top clock and the power
  allocator's weights on a schedule, `resheat.sh` PerfLab files; both sample temperature and clocks every second and
  survive adb drops; `analyse.py`, `capab_analyse.py`). **The box falls off a cliff at ~82-83 °C**: below it the
  allocator leaves the GPU ~500-700 MHz and Vrapo! at its 30 fps cap has ~4 % of frames late, as on a cool box; above it
  the GPU gets ~290 MHz and ~20 % come late. **Moving power between the CPU and the GPU doesn't help**: uncapped, a CPU
  cap (1.4 / 1.1 GHz) or the GPU weighted 4x gave the GPU its clock back but Unity's main thread slowed with the CPU's
  clock (18 → 23-34 ms) and frames came later; at the 30 fps cap a 1.416 GHz cap kept the SoC 2.2 °C cooler with the GPU
  at a full 700 MHz but 6.1 % late against 3.7 % (worth it only near the cliff in long sessions: box-os.md item 20 now
  asks for that, and first for a heatsink and a 1-hour test under 80 °C). **A lower resolution helps Vrapo! little**
  (0.6 against 0.8 at the cliff: 12 % late against 22 %; its valley is lit at the vertices). Vrapo!'s main thread is
  mostly URP's own work and the scenery's draws (`builds/profiles/runner_main.txt`). **So the lever is the heat**: a
  heatsink or a fan (a desk fan in front of the box would show it), the firmware's thermal policy, or a stronger chip;
  the app's cuts move the cliff a degree or so. In the code: `BoxGraphics.DynamicResolution` (the screen's resolution
  stepping down 0.05 at a time while the GPU makes frames late, back up after 20 s on time; **off in every scene**,
  `Settings.MinScale` 0; PerfLab `dynmin=0.55` on, `dynres=0` off; the [Perf] line ends in `res <factor>`) and
  `BoxPower.java` + PerfLab `cpumax=`, `wcpu=`, `wgpu=`, `power=box|off` (root, the dev box only; nothing is set unless
  PerfLab asks; both in the 2026-12-04 build, neither tried on the box: the heat scripts set the clocks themselves).
  Superseded by the next bullet: the user rules out a fan and a custom case.
- **Fixed clocks, the heat budget and rest mode (2026-12-04, the user: "i want to hold costs low, dont want custom mold,
  dont want outside usb fan, only the outside camera ... graphics should be simple and stylized ... prevent reaching 80
  degrees"; then "do the fixed clocks measurement first ... do all steps you think are needed")**; details and tables in
  docs/hardware.md "Fixed clocks and the heat they hold". Everything committed first (b712207, not pushed). Measured with
  root scripts on the box (`unity/captures/heatfix-20261204`: `heatfix.sh` 22-25 min windows, `analyse.py` the end
  temperature each heads for; `gamefit.sh` + `analyse_games.py` every game ~70 s under caps; `target.sh` the allocator's
  trips lowered). **Heat model** (±3 °C): T ≈ 56 °C (Android alone in that room) + 22 °C per W of the kernel-modelled
  CPU+GPU power + 5 °C while the camera streams + ~5 °C per 100 % NPU. **The floor**: 1.7 CPU cores are busy before a game
  draws anything (Android's composition, the camera HAL/cameraserver/USB, the AI's CPU side, Unity), so with the camera
  and the AI the box sits at ~72 °C; each ms of main + render a frame adds 0.16 °C, each % of GPU busy at 600 MHz 0.09.
  **Under the caps CPU ≤ 1.416 GHz, GPU ≤ 600 MHz every game keeps 30 fps** (0-1.4 % late; Sporte!'s football 9 %,
  Gara!'s waiting screen 3.4 %) **but heads for 76.7-86.4 °C**: under 78 only Shpata!'s lake and clouds, Lunapark!'s
  hall and Godit!, Bowling, the home screen; over by 3-8 °C Zana!'s late waves, Vishu!'s judges, Gara!, Vrapo!, Sporte!'s
  football. **The allocator's target at 78 °C** (trips 68 / 78 instead of 75 / 85, writable with root) **held the SoC at
  ≤ 78.1 °C under Vrapo!, which then ran 19-20 fps** (CPU ~0.75 GHz, GPU ~275 MHz); the lake right after was trimmed
  for 20 min (28.5 → 29.6 fps): the kernel's integral winds up (`integral_cutoff` 0). **So: the firmware's policy (box-os
  item 20 rewritten: target 78, caps 1.416 / 0.6, integral_cutoff, the GPU governor, the stock case's best cooling, the
  camera's 640 x 480) keeps the box under 80; each game must fit its budget (≤ 78 °C: e.g. main + render ≤ 20 ms with the
  GPU ≤ ~27 % at 600 MHz) or it stutters on a warm box.** **Rest mode, built**: the home screen (`Settings.RestFps` 10)
  with nobody in view and no key for 30 s drops to 10 fps, after 3 min the music fades and Android's audio output stops
  (`GameAudio.Rest`, `AudioSettings.Mobile.StopAudioOutput`); a key or a person brings it back at once (checked on the
  box): the idle home screen heads for 67.6 °C instead of 77.7; with the camera off too 59.9 (not built: a person
  stepping in wouldn't wake it). PerfLab `rest=0`, `restaudio=0`, `gpumax=<MHz>`, `camoff=1` (new). The box runs this
  build (`builds/android/Tundu-2026-12-04-rest.apk`; the one before: `builds/android/Tundu-box-before-2026-12-04.apk`).
  **Not yet**: cutting the other over-budget games to their budget, the matches of Tenis!/Volejboll!/Gara! (need
  players), a warm room, rest for the games' waiting screens (the policy by default and Vrapo!: next bullet).
- **The heat policy set by the app, and Vrapo! to its budget (2026-12-04 evening, the user: "yes [the product's policy on
  the dev box]. also rework the running game to match the limitations. the box maker asks a lot of money, so i need a
  workaround for your findings")**; details in docs/hardware.md "Vrapo! to its heat budget, and the heat policy set by the
  app". **The policy without the box maker**: the stock firmware's `su` is open to apps, so the app sets it itself on
  every start (`BoxGraphics.Power.Product` via `BoxPower.java`: CPU top 1.416 GHz, GPU top 600 MHz, the allocator's
  switch-on 68 °C, target 78 °C, `integral_cutoff` 3 °C; `PowerFor` returns it for every scene; logcat `MoveItMotion:
  Power policy: 1416000/600000000/1024/1024/68000/78000/3000`, which Android's log throttling sometimes drops; PerfLab
  `power=box|product|off`, `cpumax=`, `gpumax=`, `wcpu=`, `wgpu=`, `tripon=`, `target=`, `icut=` in °C). box-os.md item 20
  now says the app does (a) and (b) itself and (c) is moot under the 600 MHz cap. **Vrapo!'s lean valley**
  (`RunnerWorld.Layout.Lean`, the default; `Layout.Full` = the console polish's, PerfLab `valley=full`): about half the
  plants a tile (15 % bigger), half the kinds (each kind in view is a draw call), the lighter versions sooner (14 / 20 /
  30 m), drawn 38 / 52 / 85 m ahead into a deeper haze (`FogEnd` 0.7), the far clumps every other tile to 120 m, fewer
  clouds, the far floor a coarse one-part mesh, the eggs instanced (`RunnerWorld.Instance`). Measured with the run moving
  and a body in view (the scripted runner over Wi-Fi), by turns: **lean ~3 °C cooler than full** (heads for 80.3-81.1
  against 83.0-83.9 °C at the caps; main 19.5-20.2 / render 13.7-14.5 ms against 22.6-24.3 / 17.5-18.5, GPU 40 % against
  58 %), still ~2.5 °C over 78 at full clocks by the afternoon's model. **As a family's box runs it** (the app's own policy, the
  evening): **lean held 30 fps for 26 minutes at 77.6 °C (max 78.8) with the clocks never trimmed; the polish's valley fell
  to 23-27 fps (21-50 % of frames late) as the allocator held 78.0 °C with the CPU at ~1 GHz and the GPU at ~400 MHz**;
  Shpata!'s lake straight after kept 30 fps (the afternoon's run without the integral cutoff: 28.5). Also: PerfLab's autoplay in Vrapo! now runs with nobody in
  front (it paused at "Kthehu para kamerës": every autoplay measurement of it before was of a valley standing still); the
  lean run's main thread (`builds/profiles/runner_lean_main.txt`): URP drawing ~6.4 ms, the HUD ~4.5 (`HudBatch.AddTexts`
  ~2.3: `GUIStyle.CalcSize` for every changed line, `Font.RequestCharactersInTexture` for every line every frame: a
  shared fix for every batched HUD, not done), culling ~2.6, scripts ~5. The box runs this build
  (`builds/android/Tundu-2026-12-04-lean.apk`). **Not yet**: the user's look at the lean valley on the TV, the HUD text
  fix, the other over-budget games (Zana!'s late waves, Vishu!'s judges, Gara!, Sporte!'s football).
- **The other over-budget games to their budget (2026-12-04/05 night, the user: "yes" to "rework the other over-budget games
  the same way, Gara! first?")**; details and tables in docs/hardware.md "The other over-budget games to their budget".
  Measured part by part under the caps (`unity/captures/heatfix-20261204`: `start_parts4.sh`, `start_parts5.sh`,
  `start_kartparts.sh`; `gamefit.sh` now sets the box's trips again after each scene load: the app sets the product's
  policy as it starts, which had trimmed the first run's later windows). **Gara!**: PerfLab `autoplay=1` (races back to
  back on the players' autopilot, `KartRace.Autopilot`; nothing saved); the karts and drivers were ~3 °C of a race, the
  props ~2, the sky ~1.8; now the **lean world** (`KartWorld.Layout.Lean`, PerfLab `world=full`, `reach=`, `fogend=`: fewer,
  bigger roadside props, small ones merged into 80 m areas on layer 9 drawn within 300 m, the haze to 0.75, far clip 700 m),
  the **baked sky**, karts lit per vertex (`kartlit=pixel`; no measurable gain, kept): the race 80.6-82.2 → 79.3-80.0 °C by
  the model (GPU 55-61 → 42-43 %), the waiting screen 83.3 → 81.7. **The baked sky** (shared: `SkyBake`, `Tundu/Sky`
  `_SKY_BAKED`, `Resources/TunduSkyBake.shader`, `Shaders/TunduSkyCommon.hlsl`; PerfLab `skybake=0`): whenever a game sets
  its daylight (Gara!, Sporte!, Volejboll!; each sets its own copy of the sky material now) the sky is drawn once into a
  1024 px stereographic map and read from it; the clouds hold still; PlayMode `TheSky_BakedOnce_LooksAsWorkedOutEveryPixel`
  (0.04-0.06 levels apart without clouds); Gara!'s GPU 54 → 43 %. **Zana!** (82.0 °C at wave 12: its garden ~3 °C, the HUD
  ~2): the things the playing camera sees merged once into a still mesh per material (`GardenWorld.Settle`: 399 of 537,
  6 meshes; PerfLab `propmerge=0`), expected ~1.7 °C. **Sporte!'s football** (85.4 °C: GPU-bound, 0.6 of the screen took ~6
  °C off, the athletes ~3.3): 0.64 of the screen (`BoxGraphics` "Sports", 0.72 before; `res=0.72`), every athlete lit per
  vertex and low from 8 m (`athletelit=far`, `athletelod=11` as before), expected ~4-5 °C. **Vishu!'s judges** (81.6 °C) left:
  they show ~20 s a show. **Rest for the games' quiet screens** (`BoxGraphics.MayRest`, 10 fps after 30 s with nobody and
  no key: Gara!, Zana!, Vrapo!, Vishu!'s doll, Sporte!'s menu and results; box only; measure such screens with `rest=0`).
  **The batched HUDs' words** cheaper (`HudBatch`: widths per digit-shape, one font request per size and style, one glyph
  lookup). Tests: EditMode 146/146 (Common, Gara!, Zana!, Sporte!, Vrapo!, Vishu!, Motion), PlayMode 16/16 (Gara! 4 with
  the new sky test, Zana! 6, Sporte! 4, Vrapo! 2). The box dropped off the network at ~00:40 and came back after the user
  switched it on the next morning (it had rebooted). **Round 3** (`round3/`): the football 85.3-86.0 → 78.8 °C by the model
  (GPU 65 → 37 %, frames late 8-15 % → 0.1-0.2 %); Zana!'s merge took ~2.5 ms off the render thread and ~1.7 off the main,
  inside wave 12's run-to-run spread. **Under the app's own policy on a warm box** (`start_product4.sh`, `product4/`, 15 min
  each): the football 30 fps at a flat ~74.5 °C, Zana! 29.7-30 fps heading for ~77.7, Gara! 29.1-29.4 heading for ~78.4,
  the clocks never trimmed: Gara! sits at the policy's edge like lean Vrapo!. The box runs the round-3 build
  (`builds/android/Tundu-2026-12-05-round3.apk`). **Not yet**: the user's look at the lean Gara!, the 0.64 football and the
  baked skies on the TV.
  **Gara!'s second round (2026-12-05, the user: "yes, do Gara!")**: the computer's drivers drawn still while their karts
  are small (`KartView.UseStill`: baked once in the driving pose, in the kart's low LOD; PerfLab `kartstill=0`), the
  player's driver in low detail while racing (`playerdriver=full` as before), no hints in self-driving races and the hints
  batched. The waiting screen 81.9 → 80.3 °C by the model; the race barely moved (its drivers' cost was the player's own,
  ~0.3 °C). **Under the policy in the warmer afternoon both lean Vrapo! (29.2-29.5 fps) and Gara! (28.0-28.3 fps, CPU ~1.1
  GHz, GPU ~400 MHz) sat on the 78 °C target and were trimmed**; untrimmed in the cooler evening and morning. They're within
  ~1-2 °C of the budget, not under it with room to spare. Levers left (each changes the look or the policy): Gara! at 0.6 of
  the screen (-1.1 °C), simpler road and ground (~1 each), the policy's target a degree higher. A fresh boot compiles apps in
  the background for hours (dex2oat; Google Play's updates?): it disturbed several measuring windows; families' boxes may
  want the store's auto-updates off (`disable-packages.txt`). The box runs `builds/android/Tundu-2026-12-05-kart2.apk`.
- **Git: on GitHub since 2026-10-10** (https://github.com/PlotterOtterGames/moveit, branch main, first commit
  be51fc6, the user asked for it). Commit and push only when the user asks.

## Repository map (`D:\Projects\moveit`)
| Path | What |
|---|---|
| `motion-service-py/` | PC camera service: `main.py` (OpenCV + MediaPipe 1.0.1, `--model auto`, sends protocol v1.1), `video.py` (camera preview stream on request), `fake_sender.py` (scripted test player: `basic`, `bowl`, `slash` (fast swipes, for the hand cursors), `idle`, `dropout`, `jumps`, `runner`, `paint` (Pikturo! the easy way: the right hand holds on the blue pot, then rises, stops, paints a circle, stops, drops; rises elsewhere, paints a line down, drops), `paint2` (two hands: the left hand raised to the chest is the switch), `paint_page` (rubs to and fro across the dino page's volcano, 24 px over its edges), `sword` (Shpata!, 2026-11-24: 22 s cycles from the sword held ready: slashes from both sides, the shield over the head, a chop, the shield in front, leans, a two-handed chop, a jump, a duck, both arms up; every wind-up slow or upward, every way back slow), `sword_duo` (two people by turns cutting and holding the shield that stops it; `--alternate`), `fly`, `turns`, `dress`, `runway`, `turn` (Vishu!: the whole body turns and spins in 3D), `tennis` (Tenis!: one racket swing every 3.4 s, serve / forehand / backhand / lob / slice), `tennis_move` (steps to both sides, toward and away from the camera: a segment's `near` = metres toward the camera, the picture has perspective; since 2026-11-07 none may move the players: they run by themselves), `place` (Vrapo!: too close, too near a side, a run drifting to the edge); draws a fake camera picture when asked), `replay.py`, `models/*.task`. Venv in `.venv` (Python 3.12). `box` (Superboks!: a boxer's moves in a loop: jabs
left and right, a held guard, a step left, an uppercut, a body punch, a duck, a hook, a step right, a flurry, both
arms up); `brawl`, `fly`, `turns` (Fluturo!'s, unused since 2026-11-18); `tennis_duo` (two people side by side: both calibrate and raise their hands, player 1 steps,
player 2 steps, player 1 flicks up and serves, player 2 swings; `--alternate` = one person per packet with track ids,
like the box sharing its NPU); `volley` (Volejboll!: hands up, then 10 s cycles of the bump (hands together low), the set
(both hands up), a one-arm spike and both hands up again 7.6-8.9 s (the block); the first cycle serves); `volley_duo` (two people, the same moves in 6 s cycles, player 2
3 s later; `--alternate` like the box); `kart` (Gara!: both hands on an invisible wheel in 8 s cycles: turning left and right, a hard right turn held (a drift), both hands up, a jump); `kart_duo` (two people, player 2 half a cycle later; `--alternate`); `arcade_whack` (strikes along the cabinet's row since 2026-11-22), `arcade_slice`, `arcade_wall` (a Y held), `arcade_catch` (steps), `arcade_flap`, `arcade_hoops` (Koshi!'s set shots, one a second) (Lunapark!'s booths) and `arcade_duo` (two people striking along their rows; `--alternate`; since 2026-11-09 two-person scripts draw both people in the fake camera picture); `explore` (Yjet!: runs on the spot, jumps, the arms out as the jetpack's wings, leaning, up, down), `space` (Yjet!: the arms out as wings: over to the right, to the left, up, down, hanging; 15 s cycles) and `space_duo` (two planes leaning opposite ways; `--alternate`); `zana` (Zana!: the right hand stays up and swishes the six signs, then the left, both arms up) and `zana_duo` (two players; `--alternate`); `tennis_flick` (Tenis! with small forearm flicks only, ~15 cm in 0.22 s: a serve of two
flicks, forehand and backhand flicks, a small flick straight up last in each cycle (nothing: no miss)); `--glitches N`
(any one-player script: the box's pose-model glitches N times a second: a wrist flipped 15-50 cm away for 1-2 frames or
pulled onto its elbow for 1-3, visibility 0.7-0.85) |
| `docs/protocol.md` | **Motion Protocol v1.1**: UDP JSON to 127.0.0.1:5005; 17 COCO joints `k` (+ optional world joints `wk`, `cam`, `model`) |
| `unity/MoveItGames/` | Unity **6000.3.9f1** project (URP), **active platform: Android**. Editor at `D:\Unity\6000.3.9f1` |
| `Assets/MoveSDK/Runtime` | Motion SDK: `CameraFeed` (camera picture for AR modes, on request; on the box raw frames from libtundupose, else JPEG over UDP; `RequestWidth` is a wish: the box hands over the camera's own size or half of it, 640 → 512 x 384 of its 1024 px camera; `Release` lets the feed go on its next frame, so a scene asking in the same frame keeps it; with OpenGL ES the render thread uploads the chosen frame from the plugin, `ShowNative`, the texture has no CPU copy: read it on the GPU; `CopyFrames` = PerfLab's `feed=copy`, the old two copies), `MotionSystem` (UDP receiver, feeds every packet in order), `BodyTracker` (smooth + fast low-lag tracks with body-relative One Euro filters, velocity, world joints, 1.5 s dropout continuity), `BodyGestures` (lanes with look-ahead, jump at take-off incl. from a knee dip, crouch at onset, hands up), `BodyHands` (hand cursors in a body-relative zone), `PlacementCheck` (is the player where the game's `PlayArea` needs them: step back / move left / move right / come closer), `HandInterpolator` (the one cursor engine: camera clock, interpolation or a least-squares fit, glide), `JointTimeline` (the same timing for a whole body: `Body.Shown`, what the skeleton mirror draws), `CursorRope` (string stabilizer), `UnderhandThrowDetector` (bowling, world depth + backswing), `PunchDetector` (punches in any direction, 3D with world joints, tested on simulated arms), `BodyInput` (body + keyboard merged), `PlayerSlots` (two players: who is player 1 / 2, each one's calibration, steps, raised hands, placement; 2026-11-05), `Android/AndroidMotionService.cs` (starts the Java service, camera permission, status, `SetPeople`: up to two people and the NPU's shared budget) |
| `Assets/Plugins/Android/MoveItMotion.androidlib` | **Java camera AI plugin**: CameraX 1.6.2, the pose AI **synchronous** on the CameraX analysis thread: **Rockchip NPU first** (`NpuPose` → `src/main/cpp/pose_npu.cpp` in `jniLibs/arm64-v8a/libtundupose.so`, Rockchip's `librknnrt.so` 2.3.2 beside it), else MediaPipe tasks-vision 1.0.0 in VIDEO mode, GPU→CPU fallback; auto full→lite, `Pose` = one result format, sends protocol packets to localhost, on-demand camera snapshot; nobody in view for 2 s = the AI looks every 250 ms (the three frames before each look go into the detector's running average) and the thread sleeps in between; on the NPU frames are read straight from CameraX's buffer; since 2026-12-03 they are the camera's own YUV_420_888 (`CameraFrame`; `src/main/cpp/yuv_rgb.h` converts only the pixels a reader needs, exactly as CameraX converted whole frames; `yuv_jni.h` checks the planes; the first frame of each camera layout compared with CameraX's conversion in the log, `MotionService.checkConversion`; PerfLab `yuv=0` = CameraX's RGBA as before); **`src/main/cpp/pose_trust.h`** (2026-11-10, no NPU in it, also compiled on the PC by `tools/npu/trust_check.sh`) is what the engine does beyond MediaPipe: each landmark's trust from the model's heatmap, unsure samples held on the body, the quick visibility capped by the trust, the left/right guard, `DetectorEye` (the detector's averaged, brightened input), and `pose_npu.cpp` keeps a followed person through a few low pose scores; the camera picture for the game goes through `FrameShare` (`src/main/cpp/frame_share.cpp`: raw RGBA in the process, the last few frames kept in a ring, the chosen one uploaded into the game's texture by Unity's render thread (`tundu_frame_pick`, `tundu_frame_request`, `GL.IssuePluginEvent`; linked with GLESv3; 2026-11-12) or copied (`tundu_frame_copy`, the fallback); `frame_scale.h`: the camera's own size as a copy or exactly half as 2 x 2 averages, ~2 ms a frame on the camera thread, `SharedSize` picks which for the width a game asks: never a per-pixel resample again), the JPEG `VideoStreamer` only as the fallback; `src/main/cpp/srgb_write.cpp` (2026-11-21): render events that switch the screen's sRGB encode off around `HudBatch`'s draw and back (GL_EXT_sRGB_write_control; Unity's GL.sRGBWrite does nothing on OpenGL ES); `CameraTuner` + `CameraControls` brighten the USB camera in a dim room through its own UVC controls (V4L2 node or root). Models (`.task`, `.rknn`) copied in at build time from `motion-service-py/models` (gitignored there); `libtundupose.so` is committed (rebuild with `tools/npu/build_native.py` after changing the C++) |
| `tools/npu/` | **The NPU pose path as code**: `convert.py` (MediaPipe's models → RKNN float16 per chip, in WSL: the detector's sparse weights densified, the landmark models without the segmentation mask and with the heatmap channels first; `--quant` INT8 with `--calibration`, not accurate enough on the RK3566), `calibration.py` (INT8 calibration pictures: what each model sees, from camera pictures), `blazepose.py` (MediaPipe's pose steps in Python, the reference for the C++), `mp_reference.py` (MediaPipe's own answers, PC venv), `compare.py` (TFLite / RKNN simulator / box dumps vs MediaPipe, px and cm; `--crops`: each model alone on the same crops, against the original model), `shake.py` (how much the landmarks shake on real pictures given camera noise: lite / full, mirrored-crop averaging, area-averaged crops), `build_native.py` (NDK build of `libtundupose.so` and `out/pose_npu_test`, the shell test for the box: pictures, `--clip` a recording frame by frame, `--people 2 --clip` the same in the two-player mode with a line per frame (`--people 1 --clip`: the one-player engine with that account: `d` detector, `b` the back-off), `--selftest` the camera thread's picture code (the game's picture, the detector's shrink; since 2026-12-03 the YUV readers and the landmark crop from YUV against from RGBA): its ARM code against plain C byte for byte and each one's CPU time on the box; `--yuv` / `--yuvrgba` with `--clip`: each frame as the camera's NV12, read as YUV or converted the CameraX way first: the same poses). **The tracking lab** (2026-11-10, WSL + LiteRT, on box clips): `tracklab.py` (the box's engine in Python: `run <clip> --model lite|full|heavy --variant trust|stock|teacher`, results as .npz, `--dump` for the C++ check), `tracklab_trust.py` (the lab twin of `pose_trust.h`: change both together), `tracklab_variants.py` (the teacher: the heavy model on six crops a frame), `tracklab_score.py` (a run or the box's `.jsonl` against the teacher: distance, bad frames a minute, shake, lag, hidden limbs' steps, how well the visibility tells bad frames), `tracklab_view.py` (contact sheets with the skeletons drawn; `apart`: where two runs differ most), `mpfilters.py` (MediaPipe's filters in Python), `detector_dump.py` + `trust_check.cpp` + `trust_check.sh` (the C++ replayed on the PC against the lab, number for number). **Two players** (2026-11-12): `two_clip.py` (two people from a one-person clip: two windows side by side, one later; wide, close, shrunk), `two_score.py` (a `--people 2 --clip` run person by person against the teacher, with Tenis!'s swing detector on each one's samples: strong swings found, how late; `--single` for a one-person run). `zoomlab.py` (2026-11-21: the landmark model on a zoomed crop of the upper body against the engine's crop, scored against the teacher: hands worse, the model needs the whole body); `handlab.py` (2026-11-21: Holistic's hand tracking (hand ROI from a pose run, re-crop, hand landmark model) on a clip: the hand flag, landmarks; models in `D:/rknn/work/hand`); `pose_npu_test --bench <model.rknn>... [--loops N]` times any RKNN model on the box (the hand models: `D:/rknn/work/hand/rknn`) |
| `Assets/Plugins/Android/AndroidManifest.xml` | Registers the app as the box's **HOME launcher** (`singleTask`); entry point = Activity; asks the TV for game mode (`preferMinimalPostProcessing`) |
| `Assets/Games/Common` | Shared game code: `GameHud` (IMGUI helpers, temporary), `CommonStrings` (Albanian/English, persisted), `PlayerGate`, `RemoteInput` (TV remote mapping), `AndroidDevice` (volume, Wi-Fi screen), `Brand` (reads `Assets/Resources/brand.json`), `RecognitionLab` (camera test screen), `DevCapture`, `BoxRuntime` (60 fps, no sleep), `HudBatch` (an IMGUI HUD's pictures and panels as one mesh, drawn inside OnGUI before the words as IMGUI would, its colours and translucent pieces showing on the box as in the editor (drawn there with the screen's sRGB encode switched off by the camera plugin's render events, `HudBatch.GammaBlend`, else its colours taken to linear: `HudBatch.SrgbScreen`; `HudBatch.Tint` for an IMGUI picture beside it, 2026-11-21): shader `Resources/TunduHudBatch.shader`; Vishu! since 2026-11-12; since 2026-11-13 words too, `Text`: IMGUI's font's glyphs in the same mesh, `SportHud.Text(HudBatch, ...)` with the outlines: Gara!'s race HUD), `HudPaint` (2026-11-27: a menu's boxes, rounde; since 2026-12-25 `GamePause`, `GameNavigation` (the common keys, the Home button, the way home), `BuildKind` (admin or family) |
boxes, words and pictures either with IMGUI or into a `HudBatch` over `HudShapes`, a disc and a white block made in code,
for screens without a sheet of their own: Tenis!'s and Volejboll!'s waiting menus), `BoxGraphics` (render scale, post-processing and target fps per scene on Android players: the box settings measured on the X98K Pro; a 60 fps scene nobody uses for 10 s runs at 30, `BoxGraphics.Idle`: the home screen counts only the remote, Bowling/Pikturo! also a player in view; the camera test a steady 30 since 2026-11-01: at 60 its IMGUI made the skeleton judder; `Settings.ScreenScale`: the scale as the screen's own resolution, scaled up by the TV's display hardware instead of URP's texture + copy: every scene below 1 since 2026-11-06; the split screen's `SplitScale` the same way since 2026-11-13, applied by `SetSplit`), `PerfLog` (a `[Perf]` line every 10 s in every scene: fps against the target and the share of frames shown late, worst frame, share over 20 / 34 ms, main thread / present wait / render thread ms from frame timing stats (switched on by BoxBuild; GPU ms aren't reliable on the X98K Pro), GC, memory), `PerfLab` (players only: render settings switched on the box from a pushed file: HDR, scale, shadows, shadow distance/resolution, casters off by name (`nocast`), post, bloom/vignette/grade, sky, fps, hide renderers by name/kind, disable scripts by class (a game's HUD), load a scene, start an activity game's event (`activity=sprint|football|volley`), the pose model (`model=`), the camera frame size the AI gets (`camera=1280x1024`), the camera's frames (`yuv=0`: CameraX's RGBA, as before 2026-12-03), the width of the camera picture a game shows instead of the game's own (`video=1024|640|512`: `CameraFeed.WidthOverride`), since 2026-11-13 `mode=versus|together|solo` (Tenis!, Volejboll!, Gara!: the visit's mode, never saved), `track=0-2` (Gara!), `lite=0|1` (`BoxGraphics.ApplyLite`), `chibilit=pixel|vertex`, `chibicull=off|all`, `kart=full|low`, `ptero=1`, `chibi=full|low`, Gara!'s `hudbatch=0`, `hudtext=0`, `merge=0` (with a scene load), `census=1` (every 10 s, per camera, the renderers in its view by kind), `volumes=1`, `clouds=0`, since 2026-11-26
`mirrorbatch=0` (the skeleton mirror drawn with IMGUI piece by piece, as before) and Sporte!'s `athletelit=pixel`, since
2026-11-28 Sporte!'s `athletelod=0` (the full model at every distance) or `athletelod=<metres>` (the low model from there);
`fps=` also keeps `BoxGraphics`' idle and struggling fallbacks off; lines tagged in `[Perf]`), `SkyNoise` (the noise texture Tundu/Sky's clouds read), `PartMesh` (primitives merged into one vertex-coloured mesh: Superboks!'s stages, Tenis!), `Activities/` (`ActivityGame`: a game of short activities with medals; `SportHud`: the broadcast-style HUD pieces), `BodyPuppet` + `ToyPoses` (the player's body in metres, keys standing in for it), `GameFx`, `ArtShapes` |
| `Assets/Games/Tennis` | Tenis! (`TennisMode` Solo / Versus = singles, Together = doubles; `CourtPlayer.Controller` = the player slot whose swings each toy plays): rules without the engine (`TennisMatch`: four `CourtPlayer`s, in singles two of them off the court (`Active`), that run to the ball by themselves (`PlanHuman`, `Reaches`, `SetHomes`), who plays each ball (doubles: the net player's volleys, the back player after the bounce), serve, rally, the near-enough swing window, timing → aim, swings up lob, held backswings (`SwingResult.Held`), mistimed = weaker, the computer (its attack on weak balls), practice, `Award` (tests); `TennisScore`; `TennisBall`: `Court` (singles and doubles lines), `BallPhysics` (exact steps, prediction, `Aim`); `TennisLevel` (`TennisDifficulty`, `TennisFormat`, one strength per opponent and round, the fourteen players and seven pairs); `TennisTournament` (eight in a bracket, three rounds); `SwingDetector` (`Quick` = Tenis!'s way); `HandSide`: which side the racket hand is held on), drawing (`TennisGame`: flow (menu, intro, play, bracket, results), swings from the camera, the camera views (`CameraViews`), calls, scoreboard, `Continue` (tests); `TennisMenu` (the waiting screen's choices); `TennisBracketView`; `TennisFx` (sun shadows as one mesh, particles, the ball's glow); `TennisPlayerView`; `TennisLooks` (14 opponents); `TennisStadium` (Wii's grass court: a worn grass grid, the fixed shadows; `LiteCrowd`: the split screen's crowd as one mesh); `TennisArt` (shadow atlas, grass detail, the cup, `Diamond`: the light crowd's heads)), `TennisStrings` |
| `Assets/Games/Volley` | Volejboll! (2026-11-07): rules without the engine (`VolleyMatch`: four `VolleyPlayer`s that run to the ball, the three touches, the moves' windows and priorities, the camera's lag (`See`, `SawUntil`), the defence (`Coming`: block or receive as the other side hits, `ChoiceAt`, the block, tips over it), the computer (its attack mix, `PlanCpuAttack`), practice (`PracticeContact`, `PracticeAttack`), `Award` (tests); `VolleyMoves` (the camera's moves: bump, set, hit); `VolleyScore`; `VolleyLevel` (`VolleyMode`, `VolleyDifficulty`, `VolleyFormat`, the seven pairs); `VolleyTournament`), drawing (2026-12-25: `VolleyGame` the flow; `VolleyKit` what the scene gives; `VolleyFigure`, `VolleyPlayerView`, `VolleyArms`, `VolleyLooks`: the people; `VolleyStage`, `VolleyBall`, `VolleyFx`, `VolleyCamera`, `VolleySounds`; `VolleyMenu`, `VolleyHud` + generated `VolleySheet`; `VolleyPilot` plays by itself; `Shaders/Volley*`; scene by `Editor/VolleySceneBuilder.cs`, art import `Editor/VolleyArtImport.cs`). Tests: `Tests/Editor` (`VolleySim`: simulated players with the camera's lag who read the hitter; the rules, the moves on simulated arms, the tournament), `Tests/PlayMode` (`VolleyGameTests`, port 5022; `VolleyPicturesTests`) |
| `art/volley/`, `tools/volley/` | Volejboll!'s look (2026-12-25): **`players.blend`** (the people, the user's to change by hand: `README.md`; `players.py` made it), `beach.py` the beach with its light, `kit.py` the tools both use; `tools/volley`: the faces (`faces.py`), the light ball (`light.py`), sand and sea (`sand.py`), the ball (`ball.py`), the screen's sheet (`hud.py`) |
| `Assets/Games/Kart` | Gara! (2026-11-08): rules without the engine (`KartTrack`: a closed centreline, curvature, hills, features: ramps, pads, gift boxes, stars; `KartTracks`: the three tracks; `KartRace`: six karts in track coordinates, smart steering, drifts, ramps and tricks with the camera's lag, items, bumps, laps, places, the computer and its rubber band, `NobodyDriving`; `KartLevel` (`KartMode`, `KartDifficulty`, `KartFormat`, the ten drivers); `KartCup`; `KartMoves`: the invisible wheel, the lean, jumps and the wheel lifted, hands up), drawing (`KartGame`: flow, menu, two players, chase cameras, HUD with the turning wheel and the minimap, engines; `KartMenu`; `KartWorld` (+ `KartWorldArt`): the track built from code with art/kart's and Vrapo!'s props; `KartView` (+ `KartModels`): a kart and its chibi; `KartFx`; `KartArt`: icons, the wheel, the move figures, pad arrows, the minimap; `KartHudAtlas`: the race HUD's pictures in one texture for `HudBatch`; `KartLooks`; `KartStrings`). `Art/`: `Kart.fbx`, `KartProps.fbx`, `tundu_palette.png` (import rules `Assets/Editor/KartArtImport.cs`). Tests: `Tests/Editor` (`KartSim`: simulated drivers with the camera's lag), `Tests/PlayMode` (`KartGameTests`, port 5023) |
| `art/kart/` | Gara!'s art as code (Blender 5.1, headless): `kart.py` (the kart's body, wheel and steering wheel, colour regions, AO, previews, export; each also at `LOW_DETAIL` 0.4 as `KartBodyLow` / `KartWheelLow` / `KartSteeringLow`, previews `kart_low_*.png`), `props.py` (the scenery in Tundu's palette: trees, houses, lighthouse, castle, umbrellas, tyres, the gantry, gift boxes, grandstands), `build.py` (`-- --ao --preview --export`; `-- --props --preview --export`). Previews in `art/kart/previews/` (gitignored like the others) |
| `Assets/Games/Arcade` | Lunapark! (the ride, 2026-12-25, see its bullet): rules without the engine (`RideTrack`: the way, the cameras; `RideRules`: every number; `RideCourse`: what stands where; `RideRun`: what each rider gets; `RideReader`, `RidePilot`, generated `RideShapes`, `RideProgress`), drawing (`RideGame`: title, ride, home; `RideKit`, `RideWorld`: the fair a stretch at a time, the hours; `RideShow`: what comes up on the way; `RideRider` with Dino, `RideArms`, `RideFx`, `RideHud` + generated `RideSheet`, `RideSounds`; `Shaders/Ride*`). Scene and art import: `Editor/RideSceneBuilder.cs`. Tests: `Tests/Editor/RideTests`, `Tests/PlayMode` (port 5024) |
| `Assets/Games/Fairy` | Zana! (made anew 2026-12-24): rules without the engine (`NightRules`: every number and each wave's plan, `Help` after a lost night; `Night`: the shadows, the kids, the great one, the clock, the firefly, `News`; `SignReader`: the hand's way read as a sign while it moves; `Wand`: which hand, where on the screen, both arms up; `NightPilot`: simulated players, also PerfLab's autoplay; `ZanaProgress`), drawing (`ZanaGame` + `ZanaGame.Cast`: the states, wands, everybody on the stage; `ZanaStage`: the rendered garden's pictures, the hour, the camera; `ZanaFolk`: kids, the mischief with its runes, animals; `ZanaFairy`: Zana posed by code; `ZanaFx`, `ZanaPaint` (pictures and ribbons of light as one mesh), `ZanaHud`, `SignShapes`, generated `ZanaSheet`, `ZanaKit`: what the scene gives), shaders `Shaders/ZanaPlate`, `ZanaToy`, `ZanaWing`, `ZanaInk`. Scene by `Editor/ZanaSceneBuilder.cs`, art import `Editor/ZanaArtImport.cs`. Tests: `Tests/Editor` (rules, signs of simulated hands, the wand), `Tests/PlayMode` (`ZanaGameTests`, port 5029) |
| `art/zana/`, `tools/zana/` | Zana!'s look (`art/zana/README.md`): **`zana.blend`** and **`folk.blend`** (the character; the kids, animals and the wood's mischief with its runes: the user's to change by hand; `zana.py`, `folk.py`, `foes.py`, `shapes.py` made them), the magic wood (`garden.py`), the star wand (`wand.py`, `wands.py`), pictures for covers (`pictures.py` -> `brand/zana`); `tools/zana`: the screen's sheet (`hud.py` -> `zana_ui.png`, `ZanaSheet.cs`), her wings (`wings.py`), the wood's glow and beams (`plates.py`), the light on everybody (`light.py`), the covers' light and name (`poster.py`) |
| `tools/motion/wand_bench/`, `sign_bench/` | Zana!'s wand and signs on recordings of the user (the game's own C#; csv files from `paint_bench/prep.py`): how far the wand is behind the hand, its jumps; which signs are read (`draw.py` draws them) |
| `Assets/Games/Space` | Yjet! (the voyage, 2026-12-25, see its bullet): rules without the engine (`Galaxy`: the systems and planets; `Worlds`: the 13 kinds; `Ground`: a planet's heights; `Growth`: what stands where; `Voyage`: planet, space, launch, found; `Astronaut`: on foot, in the air, `Flyer`: his jetpack; `BodyReader`, `WingReader`: the camera's body; `Pilot`: plays by himself; `GalaxyProgress`), drawing (`VoyageGame`, `SmallWorld` + `PlanetBall`: a planet and what grows on it, `AstronautView`, `VoyageCamera`, `GalaxyMap`, `SpaceSky`, `SpaceFx`, `SpaceHud` + generated `SpaceSheet`, `SpaceSounds`, `SpaceArt`: what the scene gives; `Shaders/Yjet*`). Scene by `Editor/SpaceSceneBuilder.cs`, art import `Editor/SpaceArtImport.cs`. Tests: `Tests/Editor`, `Tests/PlayMode` (port 5028) |
| `art/space/` | Yjet!'s eight models and the launch star as **`yjet.blend`** (the user's to change by hand: `README.md`; `things.py`, `kit.py` made it), `export.py` (each also in its other planets' colours; `run.sh --export`, `--preview [names]`) |
| `tools/space/` | Yjet!'s planets and pictures as code: `heights.py` (the planets' maps, 3D noise), `cubes.py` (them on a cube's faces, the ground's heights), `dabs.py` (the ground's brush dabs, the sea's glints), `lettering.py` + `hud.py` (the name, the little people -> `SpaceSheet.cs`, the light's shapes; `--preview`); `art.py` is only a library now (Superboks!'s and Zana!'s sheets use its `cell`, `pack`); sounds: `tools/music/yjet_sfx.py` |
| `art/ride/`, `tools/ride/` | Lunapark!'s ride (`art/ride/README.md`): **`ride.blend`** (the models, the user's to change by hand), the way (`track.py`), the land and what stands on it (`world_plan.py`, `scenery.py`), the fair as the game draws it (`world.py`), what moves and what lies far off (`togame.py`), the boards' shapes (`shapes.py`); `tools/ride/hud.py` the screen's sheet. (`art/arcade`, `tools/arcade`: the old booths' art, used by nothing now) |
| `Assets/Games/Sports` | Sporte! (`SportsGame`, an `ActivityGame`: the menu with the venues): `TrackActivity` + `TrackRules` (`TrackRace`), `FootballActivity` + `FootballRules` (`FootballMatch`), `SportsMotion` (`RunDetector`, `ArmFlick`, `KickDetector`, `DipDetector`), `SportsKit` (`SportsBalls`, `ShotCamera`, `Daylight`), `Athletes/` (`Athlete`: on the box lit per vertex and drawn with the low-detail model beyond 11 m, `VertexLitBeyond`, `LowBeyond`, `EveryPlatform` for tests; `AthleteLook`, generated `AthleteData`), `Venues/` (`SportsArt`, `Venue`, `Fans`, `GoalNet`), `SportsStrings`. `Art/`: `Athlete.fbx`, `Athlete_Low.fbx` (the low-detail athlete: no clips, skinned to each athlete's own bones), `Venues/*.fbx` + seats, `crowd_atlas.png`, `Textures/`; import rules `Assets/Editor/SportsArtImport.cs` |
| `art/sports/` | Sporte!'s art as code (Blender 5.1, headless): `athlete.py` (the athlete's pieces, rig, AO, previews; `DETAIL` and `lod()`: every ring and segment count, `LOW_DETAIL` 0.45), `athlete_anim.py` (33 clips, IK pose solver, contact sheets), `crowd.py` (the crowd atlas), `build.py` (`--anim --ao --export --crowd --preview --clips --save`; `-- --low --ao --preview --export` the low-detail athlete: `Athlete_Low.fbx`, `athlete_low.json` its triangles and vertices a piece, `previews/lineup_low_*.png` beside `lineup_*.png`), `venue_kit.py` + `venues.py` + `venues_build.py` (the three venues; the beach's net is Volejboll!'s children's net, `NET_H` 1.5 m: rebuild with `venues_build.py -- beach`) |
| `tools/sports/textures.py` | Sporte!'s textures (PIL): ground details, the ad strip with the logo, the net, the big screen |
| `Assets/Games/Runner`, `Bowling` | Vrapo! (rebuilt 2026-12-23, see its bullet): rules without the engine (`RunnerReader`: the camera's body as jumps, ducks, lanes; `RunnerRules`: every number; `RunnerSizes`: the models' measures, generated; `RunnerTrack`: the course; `RunnerPilot`: plays by itself), drawing (`RunnerGame`, `RunnerInput`, `RunnerPlayer`, `RunnerCamera`, `RunnerWorld`, `RunnerFx`, `RunnerHud` + generated `RunnerSheet`; `Shaders/Vrapo*`; `Tundu/Hero` draws Dino in Vishu! and Gara!), tests `Tests/Editor` (`RunnerTrackTests`, `RunnerReaderTests`), `RunnerGameTests` (port 5032); Bowling (1–4 players, `BowlingScore` with tests) |
| `Assets/Games/Dress` | Vishu! (dress-up mirror + fashion show): rules without the engine (`DressCatalog`: items, colours, themes; `DressLook`; `OutfitPose`: a body's joints, turn, head, the swinging things; `OutfitBody`: the 24 bones the clothes hang on; `OutfitTracker`: the joints fitted on both sides of the picture's moment, side swaps put back; `ShowRules`; `DollPoses`; `PoseTimeline` unused), drawing (`Wardrobe`: the garments' meshes and pictures; `OutfitRenderer`: who wears it and the clothes, back to front; `WardrobeThumbs`: the buttons' pictures; `MirrorLook`: the camera picture's grain and the light on the player; `DressFx`; `DressJudges`; `OutfitArt`: the HUD's sheets), `DressGame` + `DressGameHud`, `DressStrings`; `Art/` from art/dress and tools/dress; shaders `Common/Shaders/TunduDress*`, `TunduMirrorPrep`; import rules `Assets/Editor/DressArtImport.cs`. Tests: `Tests/Editor`, `Tests/PlayMode` (`DressGameTests`) |
| `art/dress/` | Vishu!'s wardrobe (2026-12-23): **`wardrobe.blend`** (every garment, the doll: the user's to change by hand, `README.md`), the scripts that made it, `export.py` + `pack.py` (light baked, meshes for the game), `ties.py` (how things hang on the body, the twin of `OutfitBody.cs`), `room.py` (the boutique and the stage), `look.sh` (a quick picture of a garment), `run.sh` (`--export` what changed, `--remake <items> --again` single garments anew from the scripts) |
| `tools/dress/` | Vishu!'s screen as code: `hud_art.py` (both sheets, the particles; `--preview`, `--only <cells>`), `ui_art.py` (the white icons), `draw.py` + `style.py` (drawing tools, also used by tools/sword, tools/paint, tools/space). The drawn clothes of before 2026-12-23 are in `D:\Backups\vishu-2d-2026-12-23` |
| `Assets/Games/Paint` | Pikturo! (reworked 2026-11-10, brush strokes and the studio 2026-11-20): rules without the engine (`PaintPen`: when a hand paints, the easy way (`UpdateEasy`: arrived = stopped or turned; brush strokes use it too) and two hands (`UpdateSwitch`), `LeavingSince` (the way out), `PaintWay`; `StrokeRecorder`: a hand's strokes cut at rests, the live line healing behind the hand; `StrokeShaper`: a finished stroke cleaned and snapped (line, arc, circle, ellipse, polygon, polyline, curve; `tools/motion/stroke_shaper.py` is its Python reference); `PageRegions`: a colouring page's areas from its lines, what is coloured, finished; `RegionLock`: the area a brush stays in), drawing (`PaintGame`: the frame (a hand's place on the screen), the layout in torso lengths, the three ways, brush strokes (`ApplyStrokes`, `FinishStroke`, `UpdateStrokes`: live, settling, painted in), sheets, camera mode, the bucket, photos, the room's quads; `PaintGameHud`: the studio's HUD in one `HudBatch` draw (caddy, palette, shelf, cursors, how-to painter, Bravo); `PaintRibbon` (+ `RibbonMesh`): a stroke as a textured ribbon, per-point areas on pages; `PaintCanvas`: premultiplied RenderTexture, wet paint, live strokes (`ShowLive`, `Commit`), undo, stamps clipped to an area, `FillRegion` over or behind; `PaintBrush`: tools along smoothed strokes, staying inside the lines (the free way; brush strokes' stamps); `PaintArt`: brush atlas drawn in code; `PaintStrings`), shaders `Shaders/TunduBrush` (stamps: paint, erase, behind; the area clip), `Shaders/TunduPaintStroke` (ribbons as an art brush: head, repeated body, tail; the same passes and clip). `Art/` from tools/paint/art.py (`paint_strokes.png`, `paper.png`, `board.png`, `studio.png`, `paint_ui.png` + `.json`; import rules `Editor/PaintArtImport.cs`). Pages in `Assets/Resources/Paint/Pages` (alpha-only import: `Editor/PaintPageImport.cs`). Tests: `Tests/Editor` (`PaintPenTests`, `PageRegionsTests`, `PaintCanvasTests`), `Tests/PlayMode` (`PaintGameTests`, port 5012) |
| `tools/logic-tests/` | .NET 8 + NUnit 3 project that links the engine-free game rules and their EditMode tests from the Unity project and compiles them against `UnityShim/` (cloud sessions: `dotnet test tools/logic-tests`). On the laptop (no .NET SDK): `quick/run.sh [filter] -- <sources>` compiles the given rules + tests with the Unity editor's own runtime and Roslyn and runs them in seconds (Tenis!'s 57 rule tests: see the script's header) |
| `tools/motion/clip_replay.py`, `tools/motion/dress_bench/DressBench.cs` | A box clip (camera frames + a model's poses) streamed into the editor as if the box ran it (picture +45 ms, pose +70 ms, frames only while a game asks); Vishu!'s clothes-fitting measured on a recording with the box's timing (shake, distance from the body, lag per joint; `DRESS_BENCH_RUNS=old,new:2[:moving=..:glitch=..]`; run with the quick runner, command in its header; its `Cursor` test compares Vishu!'s cursor points on the fitted pose) |
| `tools/compile-check/unity_csc.sh` | Compile-checks asmdef folders on the laptop without the editor: Unity's own Roslyn against its UnityEngine modules and `Library/ScriptAssemblies` (`-d "UNITY_EDITOR"` for the editor's view) |
| `tools/motion/paint_body.py` | Pikturo!'s brush on a box recording against the heavy teacher, each game frame classed by the hand in front of the body (torso or head) or beside it (2026-11-21): lost share, jumps a minute, error, false rests (a stroke cut where the hand didn't rest); `--vis found,keep` replays HandPresence's thresholds. `python tools/motion/paint_body.py D:/rknn/bench/routine-20261101.heavy.teacher.npz D:/rknn/bench/box/routine-20261101.full-new.jsonl` |
| `tools/motion/hand_replay.py` | Every other hand cursor on a box recording against the heavy teacher (2026-11-17 night; imports wand_replay.py): Pikturo!'s brush on the paper, Lunapark!'s hands (`arcadeu`: their filter in torso lengths), `BodyHands`, Zana!'s wand, each with hand points `tip`, `wrist`, `stip`, `ftip`, `mtip`, `armK` (Body.HandPoint with K), `/nofade`, `/sfade`: jumps a minute, error, distance from the hand's middle, the teacher's floor. `python tools/motion/hand_replay.py D:/rknn/bench/routine-20261101.heavy.teacher.npz D:/rknn/bench/box/routine-20261101.full-new.jsonl --points tip,wrist,arm0.1` |
| `tools/motion/wand_replay.py` | Zana!'s wand on a box recording against the heavy teacher (rewritten 2026-11-17 night): the game's wand pipeline per game frame (the hand point, the zone, the raise rule, the visibility gate, HandInterpolator on the camera clock) and variants (`now`, `before`, `wrist only`, `now+tip`, `now+filter1/4/2`, `now+margin0.5`, `now+palm`, `now+vis0.3`), scored as jumps a minute (a frame's cursor step the teacher's path doesn't make, > 40 / 80 / 150 HUD px), error and lag. `python tools/motion/wand_replay.py D:/rknn/bench/spells/spells-20261117.heavy.teacher.npz D:/rknn/bench/spells/box/outspells/spells-20261117.full.jsonl --variants all` |
| `tools/motion/filter_bench.py` | Do picture filters help the pose AI? `dim` (a two-stops-darker copy of a clip, grain calibrated on the box camera's still clips), `run` (MediaPipe lite/full through gamma, auto levels, CLAHE, blur, bilateral, median, temporal denoise, sharpen, edges, edge boost, gray, the mirrored twin, `find-<filter>` = the filter only while nobody is followed (the detector's frames), `lowdet` = detection threshold 0.3, `control` = JPEG 95), `score` (lost %, time to find, spikes, 3D forearm, error vs a both-ways-smoothed reference, also on the frames the unfiltered run found) |
| `tools/tennis/wii_ball.py`, `docs/wii-tennis.md` | Tenis!'s ball after Wii Sports' (2026-12-06): `wii` (Wii's own step on its rally shots), `shots` (the new flight against the old: launch, apex, where the other player meets it, by pace), `calibrate` (fits `TennisMatch.LaunchSpeed`). A mirror of `BallPhysics`: keep them in step. The doc: what Wii's code does and what Tenis! took |
| `tools/motion/swing_replay.py` | The swing detector of Volejboll! and Shpata! (Tenis!'s without its `Quick` way: for that use `tennis_bench`), an exact Python mirror of `SwingDetector.cs` (and of the one before 2026-11-06): `recordings` (swings a minute, glitches ignored, `--list`), `agree <a> <b>` (two models' recordings of the same frames: real swings against glitches), `sim` (simulated flicks, swings and the box's glitches). Keep it in step with the C# when changing either |
| `tools/compile-check/` | `check.py`: compiles every asmdef except MoveIt.Editor as its own .NET project (same sources, defines, references) against Unity's UnityEngine reference assemblies (NuGet `UnityEngine.Modules` 2021.3) and `Stubs/` (Input System, test runner), for the Android player and the editor. Names Unity 6 added are listed in `UNITY6_ONLY` |
| `tools/motion/box_clip.py`, `clip_models.py`, `model_errors.py`, `clip_video.py`, `mjpeg_clip.py`, `clip_crop.py` | Model A/B on identical pictures (`clip_crop.py`: a clip cropped to a window, e.g. the player half out of the picture): record the box camera's raw MJPEG frames with capture times (root `v4l2-ctl`, the app paused), run MediaPipe lite / full on them into recordings the scorers below read, count only impossible events (one-frame spikes, 3D bones changing length, lost frames, disagreement), and a side-by-side video of each model's skeleton on its own frame |
| `tools/motion/frame_timing_sim.py`, `model_jitter.py`, `shake_report.py`, `jump_gate.py`, `screen_judder.py`, `wrist_jumps.py` | How evenly a joint or the camera picture moves on the TV with the box's timing (newest pose vs the camera-clock timeline; camera, NPU, KEEP_ONLY_LATEST, game frames), how much MediaPipe's lite and full models shake on still frames with camera noise (needs MediaPipe + a photo), how much a real recording's skeleton shakes while the player holds still (per joint, % of the torso; the box's recordings are in `/sdcard/Android/data/al.tundu.games/files/sessions`), a one-frame jump gate replayed on recordings (not adopted), and how evenly the skeleton moves on the TV (an `adb shell screenrecord` video: frame spacing, joints stalling or lurching), and where the wrists jump in a recording (in front of the torso or beside it, how short the forearm looks; `--gate` replays an elbow-collapse gate, not adopted) |
| `tools/motion/cursor_sim.py` | Hand-cursor and Pikturo-pen simulator (mirrors OneEuroFilter, BodyTracker, BodyHands, HandInterpolator, the game loop; MediaPipe's own landmark filter, the laptop's recorded frame timing, noise measured from a real session by speed and visibility, each game's screen mapping): stutter, shake, lag, overshoot, swipe speed, when the brush goes down. `--recording <file> [--palm] [--tune]` scores the cursors on a real session against the path its samples make when smoothed both ways in time; the score under-weighs lag, and **the user's feel outranks both** (2026-10-20: the best-scoring brush felt worse and was reverted). Run it before changing cursor or pen numbers |
| `Assets/Games/Boxing` | Superboks! (2026-11-18, replaced Fluturo!; overhauled 2026-11-19 evening): rules without the engine (`Campaign`: the four stages and 12 opponents, `Attack`, `Guard`, `OpponentProfile`; `BoxingLevel`: every number of a fight from the difficulty and the fight's place in the climb; `Bout`: one fight (rounds, physical punches (`Meets`, `Escape`), the defence judged at the impact with the camera's lag, the cover, the dodge's stagger and counter, dizzy, knockdowns and the count, TKO, the decision, the super, fireballs, stars; test hooks) and `Bout.Brain.cs` (the opponent: openings seen through its reaction time, choices sharpened by `Smart`, the aim's commit, defending and countering, the robot's beat, the shadow's learning); `BoutMoves`: the camera's moves (punches and their kinds, the guard, leans, ducks, both arms up); `BoxingProgress`: stars, belts, gloves, outfits, saved as text "b2"), drawing (`BoxingGame` + `BoxingGameHud`: flow (map, intro, fight, results), the camera's `Shot`s, input (camera, keys, remote; PerfLab `autoplay=1`, `stage=0-3`: the hero fights by itself, nothing saved), the HUD in one `HudBatch` draw; `BoxerView`: a chibi boxer posed by code, gloves, the hero's cape, see-through (`SeeThrough`), `Posed`; `RefereeView`; `Portraits`: each boxer's face in a texture; `BoxingWorld`: a stage's pieces of `Arena.fbx`, its light (`BoxingLooks.Theme`), the crowd on its seats (`BoxingArt`); `BoxingFx`: particles, glows, the comic bursts; `BoxingLooks`: the hero's outfits, gloves, the opponents' looks, the referee, the stages' light; `BoxingStrings`). `Art/`: `Arena.fbx` + `arena_seats_*.txt` from art/boxing/arena.py, `Boxing.fbx` (gloves, belt), `boxing_ui.png` + `.json` from tools/boxing/art.py (import rules `Assets/Editor/BoxingArtImport.cs`), shaders `Shaders/TunduArena`, `TunduArenaGlow`, `TunduAthleteGhost` (the see-through hero), `TunduPortrait`. Tests: `Tests/Editor` (`BoutSim`: simulated players with the camera's lag who read the tells; `BoutTests`, `BoutMovesTests` on simulated bodies with glitches, `BoxingProgressTests`), `Tests/PlayMode` (`BoxingGameTests`, port 5031). The first-person version is in `builds/android/Tundu-2026-11-19-before-boxing-overhaul.apk` (its code not in git: the work since 095e6fa isn't committed); Fluturo! is in git history up to 095e6fa and in `D:\Backups\fluturo-city-2026-11-18` |
| `Assets/Games/Ring` | Boks! (2026-12-14, the core; the punch's feel 2026-12-16; the full game 2026-12-25): rules without the engine (`RingRules`: every number, Wii's punch table, the guards' places, the slow moments; `RingFighter`: `FighterInput`, `Glove`, `Fighter` (a person's is `Free`; where hits throw its head, body and gloves); `RingFight`: the bout: `Throw` = Wii's gloves (the computer), `Punch` / `Press` = a person's free hands, blocks, hits, counters, `TimeScale`, stagger, knockdowns, the count, rounds, judges; `RingCpu`: the computer (Wii's moods, guards, turns); `RingRoster`: the ladder's twelve, a line each, and the simulated people; `RingProgress`: stars, belts, the next one; `RingSeries`: two people's bouts one after another, and `RingLessons`: which move the small person shows; `RingReader`: the camera's body as gloves, lean, duck and punches), drawing (`RingGame`: the house: title, the two before a bout, the bout, the winner; what each punch sets off; `RingPlayer`: one person's camera or keys; `RingView`: a camera behind each; `RingStage`: where the rules' places are drawn, `RingArt`; `RingBoxer`: a boxer's poses, face, legs, fall; `RingFigure`: it on the chip, three meshes and eleven matrices; `RingLooks`: whose colours; `RingArena`; `RingHud` + generated `RingSheet`; `RingFeel`: the feel's numbers; `RingFx`: bursts, trails, sweat, rings, shadows, confetti, screen lines in two dynamic meshes; `RingSounds`: punches, bell, crowd; shaders `Shaders/RingBody`, `RingPlace`, `RingShade`, `RingDepth`, `RingFx`). `Art/` from art/boks and tools/boks (import rules `Editor/RingArtImport.cs`: the places cut into what a camera sees, small corners). Scene built by `Editor/RingSceneBuilder.cs`. Tests: `Tests/Editor` (`RingFightTests` (Wii's rules), `RingFreeHandsTests`, `RingCpuTests` with `RingSim`, `RingReaderTests`, `RingFeelTests`, `RingLadderTests`), `Tests/PlayMode` (`RingGameTests`, port 5041; `RingLadderPlayTests`, port 5047: the ladder, two people by camera; `RingPicturesTests`: every screen) |
| `art/boks/`, `tools/boks/` | Boks!'s look (2026-12-25, `art/boks/README.md`): **`boxers.blend`** (the fourteen boxers, the user's to change by hand), `export.py`, `portraits.py`, the three places (`places.py`, `scenes.py`, their light `bake.py`; `run.sh`); the screen's sheet and the name (`tools/boks/hud.py --write`), the faces (`faces.py`) |
| `art/ring/`, `tools/ring/` | Boks!'s Wii-like look before that, used by nothing now but `art/ring/common.py` (deleting the rest waits for the user) (2026-12-17): `art/ring` (Blender headless: `common.py` pieces and the previews' light-ball material, `boxers.py` the boxers, hair, gloves, portraits, `arena.py` the ring, hall, people, lamps; `run.sh --boxers --arena --portraits --preview --export`), `tools/ring` (`light.py`, `faces.py`, `hud.py`: the light ball, the faces, the screen's sheet and `RingSheet.cs`; `--preview` into `tools/ring/out`) |
| `art/blade/`, `tools/blade/` | Dueli!'s look (the field, 2026-12-25): **`people.blend`** (the people and the wooden sword, the user's to change by hand: `README.md`; `people.py` made it), the cherry field with its light (`field.py`, `pk.py`), things to cut (`things.py`), `looks/` the three pictures it was chosen from; the light ball, faces, sky, the screen's sheet (`light.py`, `faces.py`, `sky.py`, `hud.py`) |
| `Assets/Games/Blade` | Dueli! (2026-12-16 the core, 2026-12-22 the full game, 2026-12-23 two games, 2026-12-25 the cherry field and its rules: see its bullet): rules without the engine (`BladeRules`: every number, Wii's marked; `BladeDuel`: the duel; `BladeSlice`: the cutting; `BladeCpu` + `BladeRoster`: the computer from Wii's records; `BladePerson`: simulated people; `BladeReader`: the camera's body as a guard and cuts; `BladeProgress`), drawing (`BladeGame` the house and its modes `BladeMenuMode`, `BladeDuelMode`, `BladeCutMode`; `BladeFigure` + `BladeActor` + `BladeLooks`: the people; `BladeStage`, `BladeShots`, `BladeFx`, `BladeHud` + generated `BladeSheet`, `BladeSounds`, `BladeSlicer`). Scene by `Editor/BladeSceneBuilder.cs`, art import `Editor/BladeArtImport.cs`. Tests: `Tests/Editor`, `Tests/PlayMode` (port 5045) |
| `art/boxing/` | Superboks!'s art as code (Blender 5.1, headless): `boxing.py` (a glove, a belt; regions like the chibis, baked AO: `Boxing.fbx`), `arena.py` (the four arenas in Vrapo!'s vertex-coloured kit: each stage's ring, set, far scenery, sky dome, light beams; the crowd's seats; `arena.json` = each piece's triangles), `build.py` (`-- --kit --ao --export`; `-- --arena --ao --preview --export`, ~3 s without previews; previews in `art/boxing/previews/`, gitignored) |
| `tools/boxing/` | `art.py` (Superboks!'s HUD sheet as code: `boxing_ui.png` + `.json`: the comic bursts POW / BAM / WHAM / BOOM / K.O.! / VS in our own lettering, panels, icons, the move figures, the stage icons; `--preview`), `shots.py` (where the boxers and the referee land on the screen in a candidate camera shot: place shots by numbers, then look) |
| `Assets/Games/Sword` | Shpata! (overhauled 2026-11-24): rules without the engine (`SwordCampaign`: the four places and 12 opponents, `Cut`, `Guard`, `OpponentProfile`; `SwordLevel`: every number of a duel from the difficulty and the duel's place in the climb; `Duel`: one duel (the platform's tug-of-war, cuts on their way, the defence judged at the impact with the camera's lag, blocks, dodges, clashes, the cover and dizzy, ring-outs, rounds, sudden death, the super, the magic ball; test hooks) and `Duel.Brain.cs` (the opponent: what it sees through its reaction time, the cut for the opening, defending and striking back, the drummer's beat, the shadow's learning); `DuelMoves`: the camera's moves; `SwordProgress`: stars, pennants, swords, outfits), drawing (`SwordGame` + `SwordGame.Camera.cs` + `SwordGameHud`: flow (map, intro, duel, results), two players (split screen, together), input (camera, keys, remote; PerfLab `autoplay=1`, `stage=0-3`, `mode=`), the camera's shots, the HUD in one `HudBatch` draw; `FighterView`: a chibi knight posed by code with its sword, shield and cape; `SwordWorld` (+ `SwordArt`): a place's pieces of `Places.fbx`, its light, the crowd, the planks falling, splashes; `SwordFx`; `SwordPortraits`; `SwordLooks`: the hero's outfits, swords, shields, the opponents' looks, the places' light; `SwordStrings`). `Art/`: `Places.fbx` + `place_seats_*.txt` (art/sword/places.py), `SwordKit.fbx` (art/sword/swords.py), `sword_ui.png` + `.json` (tools/sword/art.py); import rules `Assets/Editor/SwordArtImport.cs`; shader `Shaders/TunduPlace`. Tests: `Tests/Editor` (`DuelSim`: simulated players with the camera's lag; `DuelTests`, `DuelMovesTests`, `SwordProgressTests`), `Tests/PlayMode` (`SwordGameTests`, port 5013) |
| `art/sword/` | Shpata!'s art as code (Blender 5.1, headless): `swords.py` (the swords, the staff, the shields: regions like the chibis, baked AO -> `SwordKit.fbx`), `places.py` (the four places in the vertex-coloured kit -> `Places.fbx`, `places.json`, the crowd's seats; `DUEL_CAM` = the game's duel camera for the previews), `build.py` (`-- --kit --ao --export`, `-- --arena --ao --preview --export`, ~7 s; previews in `art/sword/previews/`, gitignored) |
| `tools/sword/art.py` | Shpata!'s HUD sheet as code (`sword_ui.png` + `.json`, Superboks!'s `tools/boxing/art.py` as a library: the comic bursts, panels, icons, the eight move figures, the places' icons, pennants; `--preview`) |
| `Assets/Games/Iks` | Iks! (2026-12-25, see its bullet): rules without the engine (`IksBody`: a body as capsules, ways to stand; `IksPage`: the marks and `PageMaker`; `IksRun`: the run, what the photo says; `PoseTrack`: the body at a picture's own moment; `IksPilot`: simulated players), drawing (`IksGame` + `.Scene`, `IksMirror` the camera picture and the photos, `IksPlayer`, `IksMarks` the brush's way, `IksInk`, `IksPrint`, `IksHud`, generated `IksSheet`; shaders `Shaders/Iks*`). Scene by `Editor/IksSceneBuilder.cs`, art import `Editor/IksArtImport.cs`. Tests: `Tests/Editor`, `Tests/PlayMode` (`TestCamera`: simulated people before a drawn camera with the box's delays) |
| `art/iks/`, `tools/iks/` | Iks!'s look as code: the photo booth (Blender, Cycles: `run.sh`, `README.md`), the wet paint (`ink.py`), the screen's sheet (`hud.py`) |
| `art/paint/`, `tools/paint/` | Pikturo!'s look (2026-12-24, `art/paint/README.md`): **`pal.blend`** the living paintbrush (the user's to change by hand; `pal.py`, `build.py` made it), `studio.py` the room, `things.py` the tools and pots, `pictures.py` the marketing pictures (`brand/pikturo`; `run.sh --make, --export, --room, --things, --pictures`); `tools/paint/hud_art.py` the screen's sheet, the name's strokes and the character's light (`--mock` lays the whole screen out), `poster.py` the name on the posters, `art.py` the brush strokes' texture and the paper's grain, `pages.py` the colouring pages |
| `tools/motion/tennis_bench/` | Tenis! from a hand to the ball with the game's own C# (2026-12-25): `bench.sh loop` (simulated arms, one and two players), `real` (the user's recorded strikes), `calls` (where balls called out land, points, pace), `false.sh` (false swings against the heavy teacher) |
| `tools/motion/paint_bench/` | Pikturo!'s brush on recordings of the user drawing against the heavy teacher (the game's own C#: `bench.sh`, 13 s; `prep.py` makes the inputs, `D:/rknn/bench/paint/csv`): lag, evenness, false rests, how far the strokes lie from the hand's way |
| `tools/motion/stroke_shaper.py` | Brush strokes on a real recording (2026-11-20): a recording or `--script <fake_sender script>` through paint_sim's pipeline, the painted frames cut into strokes at rests, each shaped exactly as `StrokeShaper.cs` does (its Python reference: keep the two in step), drawn beside the raw paint (`--sheet N` panels, `--pen easy|switch`). `motion-service-py/.venv/Scripts/python tools/motion/stroke_shaper.py motion-service-py/sessions/paint.jsonl --pen switch --sheet 20` |
| `tools/paint/pages.py` | Colouring pages as code (OpenCV, figures outlined by morphology, a figure hides the lines behind it), 1408 x 1056 (4:3, the paper's shape): dino, house, fish, butterfly, rocket, cake. `--preview` writes each page and the areas the game will find on it (`<name>_areas.png`: every area in its own colour, the ones too small to count red) to `tools/paint/out/`: check that no outline leaks |
| `tools/motion/paint_sim.py` | What would this player's hands have painted? A recording (or `--script paint|paint2|paint_page [--glitches N]`: a fake_sender script) through a mirror of Pikturo's brush pipeline and pen rules (`--pen easy|switch|always`, `--map easel|zone`), drawn as a picture (`--sheet N`: N-second panels): painted, the way in (grey), paint wiped as the hand left (orange). Keep its `EasyPen` and `leaving_since` in step with `PaintPen.cs`. Look at its pictures before changing the pen's numbers |
| `docs/sourcing.md` | Where to buy every part (links), batch suppliers, Albanian import and CE, the ordering process |
| `docs/cloud.md` | **Gift cards, Game Pass, app/firmware updates, new games**: recommendation, threat model, formats, release steps, setup, runbooks, costs, sources |
| `server/` | Tundu cloud: Cloudflare Worker + D1 (`src/`, `migrations/`, `wrangler.jsonc`), the CLI `node cli/tundu.ts help` (keys, cards, devices, stats, releases, a pretend box `devbox`), tests (`npm run test:all`: typecheck, 49 Worker tests in workerd, 14 CLI tests), shared test vectors `test/vectors` (codes, signed docs, rollout) checked by Java and C# too. Node ≥ 22.18 runs the TypeScript CLI directly |
| `releases/` | Public keys the app pins (`keys.json` → generated `TrustedKeys.java`), signed channel manifests (git history = release log), staged APK/firmware lists. Written only by the CLI |
| `Assets/Plugins/Android/MoveItCloud.androidlib` | **Box cloud client** (Java, no dependencies): `TunduCloud` (Unity API + jobs), `CloudState` (all rules, pure), `SignedDoc`, `PassClock`, `PassToken`, `ChannelManifest`, `GiftCode`, `Downloader`, `CloudApi`, `Installer` (+ receivers), `UpdateJobService`, `DeviceOwner`/`AdminReceiver`, `FirmwareUpdater`, `CrashReports`, generated `TrustedKeys` |
| `Assets/Games/Common/Cloud` | Unity side: `TunduCloud.cs` (JNI bridge, editor simulation), `GameAccess` (catalog rules, tested), `GiftCode` (tested against the server vectors). UI: `Shell/Scripts/GamePassPanel.cs` |
| `tools/cloud-java-tests/` | `run.py`: compiles MoveItCloud against Android API 36 (Robolectric's android-all jar from Maven Central, ~200 MB cached) with warnings as errors and runs its 33 JUnit tests |
| `Assets/Shell` | The box's home screen and boot (2026-12-25, see its bullet): `Scripts/MainMenu` (the flow, the pill, the signs), `HomeStage`, `HomeGames` (the row, the shelf, who is admin), `HomeIntro` (the boot), `SettingsCard`, `GamePassPanel`, `ShelfPanel`, `HomePaint` (drawing), generated `HomeSheet`, `HomePictures`; `Shaders/Home*`; `Art/`, `Resources/Home` from art/home and tools/home. Hidden Android settings: 7× OK on "Pajisja". Scene by `Editor/HomeSceneBuilder.cs`. Tests `Tests/PlayMode/HomeScreenTests` Round every game: `SystemScreen` (pause, camera, curtain), `FirstStart`, `PhotosPanel`, `SystemKit` (their sheet and letters); tests `SystemScreenTests` |
| `art/home/`, `tools/home/` | The home screen's pictures (Blender: a world, a card and a moving character a game; `pack.py`), its typeface, names, sheet and the shelf's pictures; `art/home/looks` the three ideas it was chosen from |
| `Assets/Editor/MoveItSceneBuilder.cs` | **Scenes are generated by code**: menu *MoveIt → Build All Scenes* (Menu, Runner, Dress, Bowling, Paint, Sword, Boxing, Tennis, Volley, Kart, Arcade, Space, Fairy, Sports, MotionDebug). Re-running overwrites them |
| `Assets/Editor/BoxBuild.cs` | *MoveIt → Box → Build Android APK* → `builds/android/<brand name>.apk` (~54 MB). Applies branding, IL2CPP ARM64, min API 28, TV banner and icon, copies models, sets GRADLE_USER_HOME=D:\.gradle in-process, caps Gradle heap at 2 GB |
| `Assets/Resources/brand.json` | **The brand's single source**: name, app id, taglines, palette (primary/secondary/accent/grape/leaf/background/surface/text/textMuted, 4 player colors), fonts. Read by `Brand.cs`, `BoxBuild.cs`, the scripts in `tools/` |
| `tools/branding/` | `logo.py` (the logo as geometry → SVG + anti-aliased PNG), `make_branding.py` (logo files in `brand/logo/`, icon/banner/logo/mark in `Assets/Branding/`, boot animation + boot logo BMP + GIF preview in `out/`), `brand_board.py` (the review page). Run with the motion-service venv |
| `brand/logo/` | Logo masters: on-dark, on-light, white, night, mark, icon (SVG + 2048 px PNG) |
| `art/chibi/` | **The chibi characters as code** (Blender 5.1, headless): `kit.py` (geometry: tubes, rings, slabs, the head's surface; regions; rig; skin weights; `DETAIL` / `lod()`), `body.py` (body, faces), `wardrobe.py` (every piece, `LOOKS` for previews; Yjet!'s astronaut: `SpaceSuit`, `SpacePants`, `SpaceBoots`, `Jetpack`; Zana!'s fairies: `Hair_Long`, `Hair_Pony`, `FairyTop`, `PetalSkirt`, `FairyBoots`, `Tiara`; Superboks!: `HeroSuit`, `Trunks`, `HeroMask`, `Headgear`, `Headband`, `RobotHead`, `Antennae`), `chibi.py` (build, AO bake, previews, export), `build.py` (`-- --ao --preview --export`, then the same with `--low` for `Chibi_Low.fbx`: run both after changing a piece) |
| `Assets/Games/Common/Characters` | `Chibi` (the runtime: a copy of the model's armature per character, the look's pieces merged into one skinned mesh (once per set of pieces), region colours, posing helpers, faces; the full model's closed pieces in a back-face-culled second submesh, the low model lit per vertex; PerfLab `chibilit=` / `chibicull=`), `ChibiLook` (pieces + colours, presets), generated `ChibiData.cs`; `Resources/Chibi/Chibi.fbx` + `ChibiMaterial.mat`, `ChibiClosed.txt` (which pieces are closed, written by `Editor/ChibiArtImport.cs` at import: don't edit); tests `Tests/Editor/ChibiBuildTests.cs` |
| `art/` | **Blender art as code** (Blender 5.1): `tools/tundu_art.py` (palette + UVs-to-palette-cell, ellipsoid/cone/part helpers, preview renders), `runner/dino.py` (shape), `runner/dino_rig.py` (bones, envelope weights, clips, FBX export), `runner/world.py` (props, one FBX each), `runner/runner.blend` (saved result). Previews render to `runner/previews/` (gitignored) |
| `music/` | `README.md` (how the user changes music), `midi/*.mid` (editable sources; compose.py never overwrites them without `--force`) |
| `tools/music/` | `midi.py` (SMF read/write), `synth.py` (Wii-style instruments, GM program map, drums, reverb), `render.py` (MIDI → seamless-loop OGG via ffmpeg), `compose.py` (the songs as code), `sfx.py` (sound effects), `ring_sfx.py` + `ring_songs.py` (Boks!'s own), `blade_sfx.py` + `blade_songs.py` (Dueli!'s) |
| `Assets/Resources/Music`, `Sfx` | Drop-in audio loaded by name by `Games/Common/GameAudio.cs`; import rules in `Assets/Editor/AudioImport.cs` (music streams, SFX mono) |
| `Assets/Games/Common/Shaders/` | `TunduToon` (toon + curved world, used by all runner art and ground; options for merged-part characters: vertex colours, gloss, emission, flash; `_TOON_SIMPLE` material keyword for big flat surfaces: no rim or gloss, sky light per vertex: Sporte!'s venues), `TunduCity` (Fluturo!'s city: texture array, vertex-colour walls, reflective glass, fog, curved world), `TunduSky` (gradient skybox; clouds from `SkyNoise`'s texture; the global `TUNDU_LITE` (split screens) two octaves, also in `TunduWater`: no foam streaks), `TunduFx` (particles, blob shadow), `TunduAthlete` (Sporte!'s athletes and the chibis: `_FADE` variant for the dither, `_Cull` per material, `_VERTEX_LIT` the light per vertex), `TunduCrowd` (shadow per fan, at the vertices) |
| `Assets/Games/Runner/Art/` | `Dino.fbx`, `Vrapo.fbx`, `vrapo_ui.png`, `vrapo_light.png`, `vrapo_ground.png` (art/vrapo, tools/vrapo), Gara!'s old props + `tundu_palette.png`, generated `Dino.controller`. Import rules in `Assets/Editor/RunnerArtImport.cs` (point-filtered palette, no imported materials, clips named/looped) |
| `art/vrapo/` (2026-12-23), `tools/vrapo/`, `tools/motion/runner_bench/` | Vrapo!'s models as **`vrapo.blend`** (the user's to change by hand: `README.md`; `dino.py`, `rig.py`, `pieces.py`, `plants.py` made it), the valley composed in `valley.py`, the light baked by `bake.py`, `export.py` (`run.sh --export`, `--preview`); the screen's sheet and lettering (`hud.py`, `logo.py`), the ground's picture (`ground.py`), the light ball (`light.py`); the jump reader measured on recordings and simulated bodies (`bench.sh`) |
| `art/runner/`, `tools/runner/` | The old Vrapo!s' art as code, unused by the game now; `kit.py` is art/boxing's and others' vertex-coloured kit, `world.py`/`sky.py` made Gara!'s dino props |
| `tools/motion-java-tests/` | `run.sh`: the camera's coming and going (`CameraPresence.java`) checked without Android, seconds |
| `tools/provision/provision.ps1` | Turns a stock Android box into a MoveIt box over adb (`-Inspect`, `-BootAnimation`, `-Undo`). `-Inspect` also runs `inspect-box.sh` on the box: identity, security (adb, SELinux, su), CPU/GPU/NPU, display and ALLM, USB camera support (UVC driver, camera HALs, fps limits), temperatures, input devices, every network connection with the app that owns it. Vendor junk per model in `disable-packages.txt` |
| `tools/dev/run-on-mumu.ps1` | Installs the APK into MuMu (adb 127.0.0.1:16384) with camera permission, starts it, shows logs |
| `docs/box-os.md` | How Android is hidden (layers 1–4) and the checklist to send the box maker (ODM) |

## How to run and verify
- **PC camera service:** `cd motion-service-py && .venv/Scripts/python main.py --preview`. Without a camera:
  `.venv/Scripts/python fake_sender.py --script basic`.
- **Unity tests** (via the unityMCP tools, or Unity from the command line when the editor isn't open): 2026-11-28
  (Sporte!'s low-detail far athletes; the editor closed): EditMode `MoveIt.Games.Sports.Tests` 6/6 in batch mode, PlayMode
  `MoveIt.Games.Sports.PlayTests` 4/4 (new `FarAthletes_DrawTheLowModel_NearOnesTheFull`); shared code touched: the scene
  builder's Sporte! section, `SportsArtImport` (the low model's import rules); not rerun after the other sessions' later
  changes. 2026-11-27 (the
  performance pass; the editor closed): EditMode of the touched games (Common, Motion, Gara!, Tenis!, Volejboll!,
  Sporte!, Vishu!, Lunapark!, Pikturo!, Bowling) 306/306 in batch mode; PlayMode of Gara!, Tenis!, Volejboll!, Sporte!,
  Vishu!, Superboks!, Pikturo!, Lunapark!, the home screen and the gesture pipeline 50/50, in two runs
  (`unity/captures/perf-20261126/tests_play2.sh`: a PlayMode run started from a session dies with it, results and all,
  so split long runs); their screenshots against the pass's start (`tools/dev/compare_shots.py`): the same but for
  timing and saved progress. 2026-11-25
  evening (the chibis' cheap build: `Chibi.cs`, `ChibiArtImport.cs`, `ChibiClosed.txt`; the editor closed): the whole
  EditMode suite in batch mode 420 passed, 6 explicit skipped, 1 failed (the new `ChibiBuildTests`' character test,
  which found the old head and face lookup; fixed), then `MoveIt.Games.Common.Tests` 10/10; PlayMode of Superboks!,
  Tenis!, Shpata!, Gara! and Volejboll! 22/22 before the change and 22/22 after (without `-batchmode`), the screenshots
  compared (`tools/dev/compare_shots.py <before> <after> <out> [prefixes]`: Tenis!'s 23 racket close-ups
  pixel for pixel the same, the rest differing only by timing, random opponents and another session's Shpata! and
  material changes made meanwhile). 2026-11-25 (Shpata!'s overhaul; the editor closed): EditMode `MoveIt.Games.Sword.Tests` 34/34 in batch mode, PlayMode `SwordGameTests` 5/5 (without `-batchmode`, twice: before and after the camera, glows and HUD fixes); shared code touched: `BoxGraphics` ("Sword"), `MainMenu`'s Shpata! tile line, the scene builder's Shpata! scene, art/chibi's wardrobe (new pieces only) and `ChibiData`, sfx.py (four sounds), compose.py (`sword_songs`), fake_sender's sword scripts; the other games' tests not rerun. 2026-11-22
  (Lunapark!'s 3D rework; the editor closed): the quick runner's arcade rules 32/32 (the teapot pose in
  `WallRulesTests`), PlayMode `ArcadeGameTests` 9/9 (without `-batchmode`, ~6 min); shared code touched:
  `MoveItSceneBuilder`'s Lunapark! scene, `ArcadeArtImport`, sfx.py (two sounds), fake_sender's arcade
  scripts; the other games' tests not rerun. 2026-11-21
  (the HUD's colours in `HudBatch`; the editor closed): PlayMode `BoxingGameTests` 3, `DressGameTests` 5,
  `FairyGameTests` 6, `KartGameTests` 3, `RunnerGameTests` 2, `SpaceGameTests` 5 pass (24/24; the old Yjet!'s first run failed 2,
  the editor's saved progress having its current system complete), Pikturo!'s 7 run by
  another session with the change; their screenshots now show the batched HUDs' pictures lighter (as on the TV); shared
  code touched: `HudBatch` and its shader (every batched HUD), `PaintGameHud`, `DressGame`'s IMGUI cursors and bars,
  Zana!'s sparkles and sheet (`star_white`); the other games' tests not rerun. The same evening (the batch blended in
  gamma on the box: `HudBatch.GammaBlend`, the camera plugin's `srgb_write.cpp`): the same 24 pass again (Yjet!'s with the
  saved progress set aside, then put back); the editor's drawing is unchanged (the switch runs on Android players only);
  checked on the box with screenshots in both blends (`unity/captures/hudtint/gamma_*`). 2026-11-20
  (Pikturo!'s brush strokes and studio; the editor closed): EditMode `MoveIt.Games.Paint.Tests` 48/48 in batch mode,
  PlayMode `PaintGameTests` 6/6; shared code touched: the scene builder's Pikturo! scene, sfx.py (two new sounds);
  the other games' tests not rerun. 2026-11-19
  evening (Superboks!'s overhaul; the editor closed): the quick runner's boxing rules 32/32 (the balance included), PlayMode
  `BoxingGameTests` 3/3 (without `-batchmode`); shared code touched: `Chibi` (`HeadPosition`, `ApplyNow`, the pieces
  switched off at once in `Build`), art/chibi's wardrobe (`RefShirt`, the referee's look), the scene builder's boxing scene;
  the other games' tests not rerun (the chibi change is safe: the pieces were destroyed at the frame's end anyway). 2026-11-19
  afternoon (Superboks!'s AI opponent, physical punches, first person): EditMode `MoveIt.Games.Boxing.Tests` and
  `MoveIt.Games.Common.Tests` 41/41 in batch mode, PlayMode `BoxingGameTests` 3 + `HomeScreenTests` 4/4; shared code
  touched: `Chibi.VertexLit`, `BoxGraphics` (Boxing 0.75). 2026-11-19
  (Superboks! replaced Fluturo!; the editor closed): EditMode `MoveIt.Games.Boxing.Tests`, `MoveIt.Games.Kart.Tests`,
  `MoveIt.Motion.EditTests`, `MoveIt.Games.Common.Tests` 98/98 in batch mode, PlayMode `BoxingGameTests` 3 and
  `HomeScreenTests` (the tile renamed) 4/4; Fluturo!'s tests (`FlyRunTests`, `FlyProgressTests`, `FlyRouteTests`,
  `FlyGameTests`) are gone with it; shared code touched: `Chibi` (ReachArm, Hand, TurnSpine, TurnHips,
  OverrideMaterials), `ChibiLook`, art/chibi's wardrobe (new pieces), `PunchDetector` (`PunchInfo.Direction`,
  `Straightened`, `Extension`), `ArtShapes.Star` (from Fluturo!, Gara! uses it), `MainMenu`'s tile, `BoxGraphics`,
  the scene builder, sfx.py, compose.py, fake_sender.py; the other games' tests not rerun. 2026-11-17
  late night (`Body.HandPoint` for Pikturo!, Lunapark! and BodyHands; the editor closed): EditMode
  `MoveIt.Motion.EditTests`, `MoveIt.Games.Paint.Tests`, `MoveIt.Games.Arcade.Tests` 98/98 in batch mode (new
  `HandPoint_CarriesTheWristOnAlongTheArm_...`), PlayMode `ArcadeGameTests` 9 (Godit! 6 moles, Fruta! 28 sliced, Muri! 6
  of 6 perfect, Kap! 6, Zogu! 46 flaps, Topi! 11 touches, two players 100 / 40), `PaintGameTests` 5 (2 strokes),
  `GesturePipelineTests` 6 (the slash through BodyHands): 20/20; shared code touched: `Body` (HandTip → HandPoint),
  `BodyHands`, fake_sender's `zone_hand` / `easel_hand` / `arcade_path`; Vishu!, Zana! and the other games not rerun.
  2026-11-17 night (Zana!'s wand on the wrist; the editor closed): quick runner `WandTests` 4/4 and `SpellReaderTests` 7/7, PlayMode
  `FairyGameTests` 6/6 (every scripted stroke read as its spell with fake_sender's new `wand_hand`); only Zana!'s `Wand`,
  `FairyGame.ReadBody` and fake_sender's wand mapping touched. 2026-11-17
  evening (Zana!'s spells drawn in the air; the editor closed): EditMode `MoveIt.Games.Fairy.Tests` 33/33 in batch mode,
  PlayMode `FairyGameTests` 6/6; shared code touched: `BoxGraphics` (Fairy's model), fake_sender's fairy labels; the other
  games' tests not rerun. 2026-11-17
  (Zana!'s new look; the editor closed): PlayMode `FairyGameTests` 5/5 (`-assemblyNames MoveIt.Games.Fairy.PlayTests`,
  without `-batchmode`; screenshots `fairy_*.png`), no rules changed; shared code touched: none (only Zana!'s files, its
  art scripts and the scene builder's Zana! section). 2026-11-16
  evening (Zana!: only spells purify, the wand a free cursor, the fairy her own; the editor closed): EditMode
  `MoveIt.Games.Fairy.Tests` 28/28 in batch mode, PlayMode `FairyGameTests` 5/5 (see the Zana! bullet); only Zana!'s
  files, tools/fairy/art.py and fake_sender's fairy scripts touched; the other games' tests not rerun. 2026-11-16
  (Zana! became the garden defence; the editor closed, Unity from the command line): EditMode Zana!'s 25 + 5 explicit
  diagnostics in batch mode, PlayMode `FairyGameTests` 4/4 (see the Zana! bullet); after the stage was rescaled the
  quick runner's 18 garden tests and the 4 play tests again; shared code touched: `Chibi.FlyLeg`, `BoxGraphics` (Fairy:
  `liteSky`, the light sky for one scene), Tundu/Realm's `_VERTEX_LIT`, art/fairy's props (`FairyTree`), fake_sender's
  fairy scripts; the other games' tests not rerun. 2026-11-15
  (Zana!, game 13; the editor closed): EditMode `MoveIt.Games.Fairy.Tests` 25/25 in batch mode (19 + the 6 explicit
  diagnostics, which the command line runs too), PlayMode `FairyGameTests` (port 5029) see the Zana! bullet; shared code
  touched: art/chibi's wardrobe (new pieces only; `ChibiLook.Pieces` keeps the hair as it is under a Tiara), `MainMenu`'s
  tiles, `BoxGraphics`' table, the scene builder, the palette's spare cells, `synth.py`'s plucked strings (an odd sample
  count crashed the decimation), sfx.py, compose.py, fake_sender.py; the other games' tests not rerun. 2026-11-13
  afternoon (Gara! round 2: the HUD batch with words, the merged world; shared `HudBatch`, `SportHud`, `GameAudio`,
  `BoxGraphics`, `PerfLab`): in the open editor PlayMode `KartGameTests` 3, `DressGameTests` 5, `TennisGameTests` 7,
  `VolleyGameTests` 4 pass (19/19; `kart_versus.png` shows the batched HUD), EditMode Gara!'s 28 pass; the other games'
  tests not rerun. 2026-11-13 midday
  (Volejboll!'s and Gara!'s split screens, the chibis' materials): in the open editor PlayMode `TennisGameTests` 7,
  `VolleyGameTests` 4, `KartGameTests` 3 pass (the instanced stars and boxes and the per-camera karts seen in
  `kart_countdown.png` / `kart_racing.png`), EditMode Tenis!'s, Volejboll!'s and Gara!'s 124 pass; the other games with
  chibis (none outside these three yet) and Sporte! (Tundu/Athlete's new variant, SportHud's outline switch, off in the
  editor) not rerun. 2026-11-12/13
  (two players: the swing detector, the NPU focus, the hot box's split screen), in the open editor: PlayMode
  `TennisGameTests` 7/7, `VolleyGameTests` 4/4, `KartGameTests` 3/3 (`tennis_versus.png` shows the light crowd); EditMode
  Tenis!'s, Volejboll!'s and the motion SDK's assemblies pass (`PunchDetectorTests.Sweep` was failed once by the MCP
  bridge's own error log mid-run and passed alone); quick rule tests Tenis! 65, Volejboll! 31; the other games' tests not
  rerun (shared code touched: `BoxGraphics`, `AndroidMotionService.SetFocus`, `PlayerSlots.SeenWithin`,
  `MotionDebugOverlay`'s `useGUILayout`). 2026-11-12
  (Vishu! on a hot box): the Dress assemblies only, in the open editor: EditMode 25/25, PlayMode `DressGameTests` 5/5
  (their screenshots compared with the run before the mirror's changes: the same look); `MoveIt.Motion`,
  `MoveIt.Games.Common` and `MoveIt.Games.Dress` compile-checked for the player and the editor
  (`tools/compile-check/unity_csc.sh`); the other games' tests not rerun (shared code touched: `CameraFeed`, `PerfLab`,
  the Tundu/Outfit and Tundu/Mirror shaders are Vishu!'s only). 2026-11-11
  (Pikturo!'s rework): the Paint assemblies only, from the command line (`-assemblyNames "MoveIt.Games.Paint.Tests"`
  in batch mode, `"MoveIt.Games.Paint.PlayTests"` without it): EditMode 34/34, PlayMode 5/5 (see the Pikturo! rework
  bullet); the other games' tests not rerun (shared code touched: `RemoteInput.ConfirmHeld` added, fake_sender's
  `hand_path` got a mapping argument). 2026-11-09
  (Lunapark!, game 11): EditMode 295/298 in batch mode (2 explicit diagnostics skipped; Lunapark!'s 25 among them); the
  one failure was Gara!'s `Balance_ByDifficulty` hitting its 180 s timeout (213 s) while another session's
  `filter_bench.py` ran four workers: alone with the quick runner it passes in 69 s with the 2026-11-08 numbers.
  PlayMode: the 9 `ArcadeGameTests` (port 5024, video 5026/5027; see the Lunapark! bullet) and `HomeScreenTests`. Quick
  rule tests: `A=unity/MoveItGames/Assets/Games/Arcade; tools/logic-tests/quick/run.sh --
  $A/Scripts/{ArcadeBody,WhackRules,SliceRules,WallRules,CatchRules,FlapRules,KeepUpRules,ArcadeProgress}.cs
  $A/Tests/Editor/*.cs` (25 tests, ~30 s).
  2026-11-08 night
  (Gara!, game 10): EditMode 267/269 (the whole suite in batch mode, ~3 min, 2 explicit diagnostics skipped; Gara!'s 28
  among them: `KartTrackTests` 4, `KartRaceTests` 15 incl. `Balance_ByDifficulty` (~1 min), `KartMovesTests` 6,
  `KartCupTests` 2), PlayMode the 3 `KartGameTests` (port 5023: see the Gara! bullet) and `HomeScreenTests` (ten tiles).
  Quick rule tests: `K=unity/MoveItGames/Assets/Games/Kart; tools/logic-tests/quick/run.sh Kart --
  $K/Scripts/Kart{Track,Tracks,Level,Race,Cup,Moves}.cs unity/MoveItGames/Assets/MoveSDK/Runtime/OneEuroFilter.cs
  $K/Tests/Editor/*.cs` (28 tests, ~40 s; the balance differs a little from Unity's run: the races are chaotic and the
  runtimes' floats differ). The other games' PlayMode tests not rerun (shared code touched: `BoxGraphics`' scene table,
  `MainMenu`'s tiles, the scene builder, spare cells of the shared palette, additions to sfx.py, compose.py and
  fake_sender.py).
  2026-11-08 evening (Volejboll!'s defence: block or receive at the hit): EditMode 239/241 (2 explicit diagnostics skipped; the 31
  volleyball tests among them), PlayMode: the 4 `VolleyGameTests` (practice with `--script volley`: a serve, then by turns
  a computer smash blocked by both hands up (the point, the body serves again) and a free ball received, set and spiked:
  4 blocks and 3 exchanges in 100 s, `volley_block.png` (the BLLOKO / PRIT panel, the "!"), `volley_blocked.png`;
  together and versus with `--script volley_duo --alternate`; the tournament, `volley_menu.png` with the four moves).
  Earlier the same day (the receive rule): Sporte!'s 3 and `HomeScreenTests` passed (not rerun: nothing they use changed).
  Quick rule tests: `V=unity/MoveItGames/Assets/Games/Volley; tools/logic-tests/quick/run.sh Volley --
  unity/MoveItGames/Assets/Games/Tennis/Scripts/SwingDetector.cs $V/Scripts/Volley{Moves,Level,Match,Score,Tournament}.cs
  $V/Tests/Editor/*.cs` (31 tests, ~12 s). Before: PlayMode 22 (`GesturePipelineTests` ×6 using fake_sender, `HomeScreenTests`
  (also Settings → Game Pass: keypad ↑ ↓, a code typed on a USB keyboard redeemed by the editor simulation,
  `gamepass*.png`), `PaintGameTests` ×3: paper mode, camera mode, all tools + photo; screenshots in
  `unity/captures/paint_*.png`; `SwordGameTests`: the duel with the scripted player: a swing off the guard, shield
  blocks from all three sides each followed by a counterattack that lands, an unblocked blow costs a heart,
  `sword_*.png`; `FlyGameTests`: fake_sender --script fly, port 5014: exactly 6 punches with the right hands, each
  smashes a robot, the body steers, the boss comes, `fly_*.png`; --script turns: stepping right then left at a
  crossroads the test puts ahead turns right then left, `fly_turn.png`; --script brawl: a whole first district played
  by the body, `fly_rush.png`, `fly_clash.png`; `DressGameTests` ×5, ports 5015 (motion) and 5018/5019 (video):
  --script dress: the hands dress the player, the clothes follow, `dress_mirror.png`, `dress_arms_up.png`; --script
  runway: a whole fashion show, `dress_runway*.png`, `dress_judges.png`, `dress_results.png`; the doll and the magic
  effects, `dress_doll.png`, `dress_magic_*.png`; every item on the doll, `dress_items_0..5.png`; --script turn: the outfit drawn at every angle of a full spin,
  `dress_turn_*.png`; `TennisGameTests`, port 5021: --script tennis in practice (doubles: four players), the computer
  timing its feeds to the scripted swings: the body serves, then each swing hits the feed back as it comes near, on
  whichever side (forehands, backhands, a lob, a slice), `tennis_serve.png`, `tennis_coming.png`, `tennis_hit.png`;
  --script tennis_move: sideways steps move the pair far out on both sides, steps toward the camera and away don't move
  them, `tennis_step_right.png`; the computer's racket at 60 fps through every kind of swing never jumps
  (max step per frame < 0.3 m), the player's live racket only as fast as the hand (capped), close-ups `racket_*.png`,
  `racket_live_*.png`), EditMode 156 + 2 explicit
  diagnostics
  (`PlacementCheckTests` 9 (a pinhole camera: right distance, too close, unseen knees, growing at the net, sides, no
  flicker on a border, far = advice, the in-play margin, no face), `BowlingScoreTests` 10, `PaintCanvasTests` 11, `HandCursorTests` 6 (incl. the fit and the rope), `SwordMovesTests` 5, `GiftCodeTests` 3,
  `GameAccessTests` 4, `PunchDetectorTests` 9 (forgiving punches, incl. the MediaPipe-like camera), `FlyRunTests` 32 (the endless run),
  `FlyProgressTests` 8, `FlyRouteTests` 8, `DressRulesTests` 18 (incl. the turn: sheets never fold and cover the silhouette, yaw from world joints and the
  picture, a turned dress keeps its width, hats and glasses stay on a turned face, upright from behind),
  `DressArtTests` 3, `TennisScoreTests` 4, `TennisBallTests` 4, `SwingDetectorTests` 7 (simulated arms through the low-lag
  filter), `TennisMatchTests` 20 (doubles: the body moves both players sideways only, forward and back is the game's, the assist
  glides to near balls only (too far = `TooFar`), a swing hits when the ball is near enough whichever way and side, no
  swing = the ball goes by, far too early / late misses while a little off still hits, an air swing then one on time
  hits, when the swing comes aims the ball, hand speed = power, up / down = spin, lag taken out, the point waits for
  the camera, the net players volley what passes within reach, a volley let through is the back player's, serves, shots
  in, practice feeds, the balance table)). 2026-11-07 evening (Tenis! round 7: swings up = topspin, the computer's sure
  first five returns): 209/211 EditMode, the 7 Tenis! PlayMode tests pass, quick rule tests 64. 2026-11-07 afternoon (Tenis! round 6: singles, swings up lob, held
  backswings, mistimed = weaker, the strung racket): 208/210 EditMode (2 explicit skipped), the 7 Tenis! PlayMode tests
  pass, quick rule tests 63. 2026-11-07 (Tenis! round 5: the toys run by themselves, difficulties,
  tournaments, the camera views, the shadows and effects): 206/208 EditMode (2 explicit diagnostics skipped; new
  `TennisTournamentTests` 4, `ThePlayersToys_RunToTheBall_ByThemselves`, `ShortOrDeep_TheBackPlayerGetsThereInTime`,
  `TheDifficulty_DecidesWhetherEveryBallCanBeReached`, `Balance_ByDifficulty` (the ladder's balance replaced), the
  two-player tests for self-running toys), the 7 Tenis! PlayMode tests pass (new `Menu_ATournament_TheBracket_TheCup`:
  the menu, a whole tournament won through `TennisMatch.Award`, `tennis_menu.png`, `tennis_view_high.png`,
  `tennis_bracket.png`, `tennis_champion.png`; `Steps_DontMoveThePlayers_TheyRunToTheBallThemselves` replaced the
  steering test, `tennis_auto_run.png`; the small-flicks test's practice beat now follows the sideways stroke flicks: synced
  to the serve it could be 0.6 s off and miss every feed); the other games' PlayMode tests not rerun (only Tenis!, the
  shared Tundu/Toon shader's new `_WORLD_DETAIL` option and `PartMesh.Add` with per-vertex colours changed). Quick rule
  tests: `tools/logic-tests/quick/run.sh -- <Tenis! rules + tests, now with TennisTournament.cs>` 61 pass.
  2026-11-06 evening (Tenis! round 4: the glitch-proof detector, gentle flicks,
  the reach): 202/204 EditMode (2 explicit diagnostics skipped; Unity in batch mode), the 6 Tenis! PlayMode tests pass
  (new: `Practice_SmallFlicks_HitTheFeeds_GlitchesAreIgnored`; the racket test now also reaches into balls, its
  per-frame limit scaled with the racket's length); the other games' PlayMode tests not rerun (only Tenis! changed).
  2026-11-06 (Tenis! round 3: pace, sideways swings, strokes): 196/198
  EditMode (2 explicit diagnostics skipped; new: `TheRally_StartsSlow_AndGetsQuickerEveryHit`,
  `ASwingUpOrDown_MissesAtOnce_...`, `ABackswing_OnlyGetsReady_...`, `TheToys_SwingWithThePlayer`,
  `APacedBall_FliesTheSameArc_...`, the detector's free-hand and backswing tests), the 5 Tenis! PlayMode tests pass
  (practice: 12 rally hits, the straight-up swing missed 3 of 3; the racket test drives the player's strokes now: no
  step over 0.31 m a frame); the other games' PlayMode tests not rerun. 2026-11-05 (Tenis! doubles): 172/174 EditMode (2 explicit diagnostics
  skipped), the 3 Tenis! PlayMode tests pass (practice: 20 hits from the scripted swings, none missed); the other
  games' PlayMode tests not rerun. 2026-11-03 (Tenis! racket rework): 170/172 EditMode (2 explicit diagnostics skipped), the 3 Tenis! PlayMode tests pass (practice: 19 rally balls in a row hit back by the scripted hand, none missed; the other games' PlayMode tests not rerun). 2026-10-31 (heat and frame rate on the box): 26/26 PlayMode, 163/165 EditMode (`DressArtTests` now expects the outfit atlas imported as data). 2026-10-22 (Sporte! rebuilt): 26/26 PlayMode, 163/165 EditMode (2 explicit diagnostics skipped). 2026-10-21 (placement check): 22/22 PlayMode,
  156/156 EditMode. 2026-10-21 (Tenis! singles with body movement):
  21/21 PlayMode, 147/147 EditMode; after the racket rework the 3 Tenis! PlayMode and 30 Tenis! EditMode tests pass. 2026-10-20 (Pikturo back at the 10-19 brush): 19/19 PlayMode, 117/117 EditMode (`Fly_PunchesSmashRobots_TheBodySteers` failed once after a 718 ms editor hitch at its start, then passed alone)
  (`IdleFidgeting_TriggersNothing` still fails now and then: one false bowling throw, once in a full run that day, passed alone). `SwordGameTests` uses port 5013. Run them once at the start of
  a session. `PaintGameTests` use ports 5012 (motion) and 5016/5017 (video), so a running `main.py` doesn't interfere.
  Without the editor open: `Unity.exe -projectPath … -runTests -testPlatform EditMode|PlayMode -testResults <xml>`
  (scenes: `-batchmode -executeMethod MoveIt.EditorTools.MoveItSceneBuilder.BuildAll -quit`). EditMode works with
  `-batchmode`; **PlayMode hangs in `-batchmode`** (screenshots wait for end of frame, the home screen test too):
  run it without `-batchmode` (an editor window opens and closes by itself).
- **Motion tuning:** change filter or gesture numbers only with evidence. The PlayMode tests guard the obvious
  cases; for lag numbers, simulate realistic motions (knee-dip jumps, 0.3–0.6 s sidesteps, 5–7 m/s swipes) with
  camera-like noise (0.003 normalized) against the exact C# rules. For cursors, a real session beats the sim:
  record with `main.py --record` (from the repo root: `motion-service-py/.venv/Scripts/python motion-service-py/main.py
  --preview --record motion-service-py/sessions/<name>.jsonl`) and score with `cursor_sim.py --recording`.
- **Blender art:** start Blender 5.1 (`C:\Program Files\Blender Foundation\Blender 5.1\blender.exe`); its MCP
  extension (lab.blender.org "mcp") auto-starts the bridge on port 9876, then `execute_blender_code` works. Run e.g.
  `importlib.reload(dino); dino.build(); dino_rig.rig(); dino_rig.animate(); dino_rig.export()` and
  `world.build_all(); world.export_all()` (add `D:\Projects\moveit\art\tools` and `art\runner` to `sys.path`), save
  `art/runner/runner.blend`, then in Unity refresh and *MoveIt → Build Runner Scene*. Check props with
  `world.game_view()`: a render from the exact game camera on a 3-lane road (it showed the 6 m boulder lying across
  all lanes; now props are fitted to their lane with `fit()`). The MCP's background mode
  (`*_for_cli`) needs `BLENDER_PATH` in the MCP server config (not set).
- **Android:** build in Unity (*MoveIt → Box → Build Android APK*), then
  `powershell -ExecutionPolicy Bypass -File tools/dev/run-on-mumu.ps1`. Read the motion logs with
  `adb -s 127.0.0.1:16384 logcat MoveItMotion:V *:S` (a stats line every 5 s). adb is at
  `D:\Unity\6000.3.9f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`.
  Drive the app with `adb shell input keyevent 20/22/66/4` (down/right/enter/back), leaving ~1.5 s between keys.
  Start the emulator without its window: `"D:\Program Files\Netease\MuMuPlayer\nx_main\MuMuManager.exe" control -v 0
  launch` (`shutdown` to stop it: with Unity + IntelliJ open there isn't memory for MuMu and a Gradle build at once).
  MuMu sometimes shows its own ad over Android (close its ×). In MuMu the first key after the app starts is lost
  (probably Android's touch mode; check on the box). Screenshots: `adb shell screencap -p /sdcard/s.png` + `adb pull`
  (PowerShell's `>` corrupts binary output). `adb shell input text CODE` types into the Game Pass screen.
- **The real box (X98K Pro, since 2026-10-30):** on the user's Wi-Fi at `192.168.1.46` (since 2026-11-03; before at
  `192.168.1.57` and `192.168.100.103`: its address changes, ask the user): `adb connect 192.168.1.46:5555`
  (this firmware never asks to authorise the laptop). Install and start: `run-on-mumu.ps1 -Device 192.168.1.46:5555`. **Unity's Android build restarts the adb server**, which drops network
  devices: connect again after every build. Batch build without the editor open (~3 min with a warm Library):
  `Unity.exe -batchmode -projectPath unity/MoveItGames -buildTarget Android -executeMethod
  MoveIt.EditorTools.BoxBuild.BuildApk -quit -logFile <log>`, scenes first with `MoveItSceneBuilder.BuildAll`. Frame
  rate: `adb logcat -s Unity | grep "\[Perf\]"` (`PerfLog`, every 10 s); temperatures and clocks:
  `/sys/class/thermal/thermal_zone0|1/temp` (SoC, GPU), `/sys/class/devfreq/fde60000.gpu/{cur_freq,load}`. From Git
  Bash: `export MSYS_NO_PATHCONV=1` first (it turns `/data/local/tmp` into a Windows path; then give adb.exe local files
  as `D:/...`, not `/d/...`: `adb install -r /d/...apk` fails and the old build stays), screenshots with
  `adb exec-out screencap -p > file.png`. PerfLab's `scene=` doesn't reload the scene that is open: `scene=Menu` first. **Trying render settings on the box** (`PerfLab`): write the file with the
  box's own shell, e.g. `adb shell "printf 'tag=t1\nscene=Runner\nshadows=0\n' >
  /sdcard/Android/data/al.tundu.games/files/perflab.txt"` (`adb push` can't write into the app's folder on Android
  11), then read the `[Perf] Runner [t1]` lines (the second one is steadier); delete the file to go back. Load scenes
  with `scene=`, not with remote keys: key presses get ahead of the game when frames stall and the script ends up in
  the wrong game. Don't switch post-processing effects mid-scene on OpenGL ES (colour grading without bloom ran at
  18 fps in Vrapo!). The camera AI's own numbers: `adb logcat -s MoveItMotion` (a stats line every 5 s: camera and AI
  fps, ms, NPU/GPU, the NPU's detector and landmark times, the frame size, "(idle)" while nobody is in view, then
  `gaps:` camera frames the AI never saw, times it lost the person, the slowest frame, how old frames are when their
  analysis starts and the camera's clock).
  **Measuring tools** (Git Bash, `tools/dev/`): `box-ai.sh [-s scene] [-m model] <seconds>` (the camera AI's stats
  lines, the game's `[Perf]` lines and the heat every ~10 s, together; needs someone in front of the camera),
  `box-scenes.sh Menu Runner Dress ...` (a line per scene: fps, frames
  late, main/render thread ms, Tundu's CPU, GPU clock and load, NPU load, temperature), `box-heat.sh <label> <minutes>
  [scene]` (the same every ~20 s, for heat), `box-profile.sh -t UnityMain <name>` (simpleperf with symbols: where a
  thread's time goes, C# methods by name; symbols from the last build in `Library/Bee`, so profile that APK; `-t
  pool-5-thread-1` is the camera thread, `-d` the box's address), `box-cpu-ab.sh <out_dir> "name|PerfLab settings" ...`
  (2026-11-11: an A/B with each thread's CPU share from /proc beside the frame rate and the AI's rates: which thread a
  change moves work to; uncapped with a tracked person's NPU load and the GPU pinned at 300 MHz by default, `-g 0 -x ''`
  = the box as it runs; leaves the box on the home screen). Unity in
  batch mode (tests too, not only builds) restarts adb mid-measurement. Tundu is a home app: `am force-stop` brings it
  straight back.
- **The NPU pose path** (`tools/npu/`, see the status bullet): converting needs Rockchip's RKNN-Toolkit2 2.3.2 (Linux
  x86-64 only), installed in WSL Ubuntu as a venv on D: (`D:\rknn\venv`, with TensorFlow 2.14 CPU, onnx 1.16.1,
  LiteRT, headless OpenCV; C: is too full for it): `wsl -d Ubuntu -- bash -lc ". /mnt/d/rknn/venv/bin/activate && cd
  /mnt/d/Projects/moveit && python tools/npu/convert.py"` writes `motion-service-py/models/*.rk3566.rknn` (BoxBuild
  copies them into the APK). After changing the C++: `motion-service-py/.venv/Scripts/python tools/npu/build_native.py`
  (Unity's NDK r27c), then rebuild the APK. On the box without the app: push `tools/npu/out/pose_npu_test`,
  `librknnrt.so`, the `.rknn` files and raw RGBA pictures (`<name>.<W>x<H>.rgba`) to `/data/local/tmp/npu`, run
  `LD_LIBRARY_PATH=. ./pose_npu_test pose_detector.rk3566.rknn pose_landmarks_lite.rk3566.rknn lite out <pictures>
  [--loops N] [--frames 2] [--perf]` (timings, the last frame's breakdown, `--perf` RKNN's per-layer table), pull
  `out/*.json` and compare with MediaPipe: `mp_reference.py` (PC venv) then `compare.py --box <dir>` (WSL).
  `TUNDU_NPU_INPUT=uint8` makes the engine use RKNN's uint8 input instead of writing float16 itself. MediaPipe's test
  picture (`pose.jpg` from storage.googleapis.com/mediapipe-assets) and turned copies were the test set; the box's own
  evening photo was too dark for MediaPipe too. **INT8 builds** (2026-11-01, see the status bullet): pictures from the
  box camera (Settings → Kamera, → saves `camera-snapshot.jpg`; or PerfLab `scene=MotionDebug` + `input keyevent 22`
  in a loop) → `calibration.py --tflite <.task contents> --out <dir> <pictures>` → `convert.py --quant normal
  --calibration <dir> --out <dir>` (`<name>.rk3566.int8.rknn`, never into `models/` unless adopted) → `compare.py
  --crops --write-crops <dir>` (the held-out pictures' crops as RGBA) → on the box `pose_npu_test <det> <landmarks>
  <label> out <crops> --crop` → `compare.py --crops --box out --box-labels {model},{model}-int8`.
  `TUNDU_NPU_OUTPUT=float` makes the runtime dequantize INT8 outputs instead of the engine. For clean NPU timings the
  app's camera AI must be off: Tundu pauses it when another activity is in front (`am start -a
  android.settings.SETTINGS`); back with `am start -n al.tundu.games/com.unity3d.player.UnityPlayerActivity` (HOME
  shows a launcher chooser on this box, two home apps: never pick "Always").
- **The tracking lab** (2026-11-10; before changing anything in `pose_trust.h` or how the engine follows people):
  in WSL with the RKNN venv, from the repo root (write the commands into a script file and start it with
  `MSYS_NO_PATHCONV=1 wsl -d Ubuntu -- bash /mnt/c/.../script.sh`: Git Bash mangles `/mnt/...` arguments and `$`
  variables otherwise). The teacher once per clip: `python tools/npu/tracklab.py run <clip.mjpg> --model heavy
  --variant teacher --out /mnt/d/rknn/bench` (~3 min for 75 s; the heavy model is `D:\rknn\work\heavy`, copied from
  the MediaPipe files in The Link's folder, never shipped); a candidate: `... --model lite --variant trust` (the box's
  engine) or `stock` (MediaPipe's tracking; `--det clahe` = the box before 2026-11-10) or `trust:H0=0.2,H1=0.5`;
  score: `python tools/npu/tracklab_score.py <teacher.npz> <run.npz> ...` (also takes the `.jsonl` that
  `pose_npu_test --clip` writes on the box); look: `tracklab_view.py sheet <clip> --runs a.npz,b.npz --frames ...
  --out sheet.png` (read the picture). The results of 2026-11-10 are in `D:\rknn\bench` (not in git; the box's in
  `D:\rknn\bench\box`). Then `bash tools/npu/trust_check.sh` (the C++ against the lab), `build_native.py`, and on the
  box old against new on the same clip (`/data/local/tmp/npu/boost`: `pose_npu_test_new`, `run_trust_box.sh`; the
  clips `routine-20261101`, `dark-20261110`, the empty-room ones). Clips: the evening routine and the dark room only;
  **a clip in good light at TV distance, a child, and two people are missing**.
- **Laptop vs cloud tooling:** this laptop has no .NET SDK, so `tools/logic-tests` and `tools/compile-check` (cloud
  stand-ins for Unity) don't run here; Unity runs the same tests. Server tests: `cd server && npm ci && npm run
  test:all` (Node 24 here). Java tests need JDK 21+ (`$env:PATH = "$env:USERPROFILE\.jdks\corretto-22.0.2\bin;" +
  $env:PATH`, then `python tools/cloud-java-tests/run.py`); Unity's JDK 17 is refused with a clear message.
- **Cloud sessions (claude.ai/code, since 2026-10-10):** a Linux container with a fresh clone, none of the laptop
  (no D:, Unity, Blender, MuMu, camera). `.claude/hooks/session-start.sh` (cloud only) installs .NET 8 and the venv
  (`motion-service-py/.venv/bin/python`, + Pillow), builds the logic tests and runs the compile check. Runs here:
  everything in `tools/` except Blender, `fake_sender.py` (to a UDP listener), **`dotnet test tools/logic-tests`**: the
  game rules that need no engine (`BowlingScore`, `SwordMoves`, `FlyRun`, `FlyProgress`, `PunchDetector`, `HandInterpolator`,
  `HandPresence`, `OneEuroFilter`, `Body`, `Joint`, Vishu!'s `DressCatalog`, `DressLook`, `OutfitRig`, `PoseTimeline`,
  `ShowRules`, Tenis!'s `TennisMatch`, `TennisScore`, `TennisBall`, `TennisLevel`, `SwingDetector`) and their EditMode
  tests (153 tests on 2026-10-31, incl. `JointTimelineTests`; `PaintCanvasTests` need the
  GPU), compiled as C# 9 against `tools/logic-tests/UnityShim` (Vector2/3, Mathf, Time with Unity's exact formulas, Debug),
  and **`python3 tools/compile-check/check.py`**: all the game C# (MonoBehaviours, PlayMode tests) against Unity's
  reference assemblies. Also here: **`cd server && npm run test:all`** (Worker + CLI) and
  **`python3 tools/cloud-java-tests/run.py`** (box cloud client). Put engine-free rules in their own class (like `FlyRun`, `SwordMoves`) so they can be tested
  here; adding a file to the logic tests: link it in the csproj, a missing UnityEngine member goes into the shim with
  Unity's behaviour. Not checkable here: the editor scripts (scene builder, BoxBuild), shaders, scenes, how it looks and
  feels, and the Java: say so, the user checks on the laptop. Re-rendered OGGs
  differ by a few bytes (another encoder build) but sound the same: only commit audio that really changed. The
  network blocks `dl.google.com` (Android Maven) and Unity downloads. Work goes to a `claude/...` branch; the user
  pulls, checks in Unity and merges.

## Gotchas (learned the hard way)
- **`adb logcat -d` after a crash loop shows only the loop** (2026-12-25): the buffer had thrown away the cause and everything else, and "errors:" came out empty because the search didn't match. Write the log to a file from the start (`adb logcat -v time > file &`), search it with `grep -a`, and check that a line you know must be there is found.
- **`GUI.depth` does nothing for a script with `useGUILayout = false`** (2026-12-25): Unity orders the scripts' OnGUI in the layout pass only, so five games' signs were drawn over the pause card although its depth was -1000, and every test passed: only the pictures showed it. `SystemScreen` switches its layout pass on
  while it shows something. A screen that must lie over others needs a check of its pixels (`SystemScreenTests.NothingLiesOverTheCard`).
- **A camera mode is only good once it has run for a minute** (2026-12-21): the X98K Pro's 640 x 480 at 120 looked perfect in fourteen
  1.6 s starts and stopped by itself in 7 of 10 runs of 12 s (its automatic exposure). Count frames with `v4l2-ctl --stream-mmap
  --stream-to=/dev/null --verbose`, and check that the pose AI's stats lines go on before believing a frame rate measured beside it.
- **More camera pictures can make everything slower**: each one costs Android's camera service work (at 96 a second the AI and the game
  both lost more than the fresher picture won). Compare the whole chain (`hdmi.py`), not the one number that got better.
- **Reading Wii code with Ghidra** (2026-12-06, docs/wii-tennis.md): stock Ghidra's PowerPC can't decode Gekko's
  paired-single instructions (CodeWarrior uses them even to copy vectors): 13 % of the tennis functions came out cut
  short. Compile the GameCube loader extension's `ppc_gekko_broadway.slaspec` (`support/sleigh.bat`) and import with
  `PowerPC:BE:32:Gekko_Broadway`. Ghidra 12 needs JDK 25; its OSGi cache under AppData failed ("The data file must be
  inside the data dir"): `application.settingsdir/cachedir/tempdir` on D: in `support/launch.properties`. Mark `.rodata`
  and `.sdata2` read-only in the ELF and set r2/r13 before analysis, else constants stay unresolved; `lfd` constants are
  doubles (a float read of one gave 1.87 for 0.9986). Resort (2026-12-08) has its own registers (r2 0x80700640, r13
  0x806FA6C0) and section order (data4 is an embedded archive, data5 `.rodata`): read them from each DOL. Its tuning data
  sits in `.exbin` files that carry their own field names (`D:\WiiStudy\scripts3\exbin_dump.py`); look for those before
  decompiling, and map sound ids to names from the brsar (`brsar_ids.py`) to find the code that plays them.
- **The box's `sh` (mksh) reads `|` inside `${var%%|*}` as a pattern alternation** (2026-12-04): it removed the whole
  value, so a measuring script's names and PerfLab lines came out wrong and 26 minutes measured the resting home screen.
  Quote it (`${c%%"|"*}`) and check the first config's [Perf] lines before leaving a script to run.
- **Don't build in Unity while your script holds the box** (2026-12-03): the Android build restarts adb, and the box
  then stayed "offline" to the running script, which waited for hours for a box-side job (it had stopped meanwhile).
  Build before taking the box, put `adb connect` in a script's waits, and give every wait a limit.
- **`adb logcat -s TAG:I TAG:W TAG:E` keeps only the last level given for a tag** (errors only): a live check's info
  lines were filtered out and then erased by the next `logcat -c` (2026-12-03). Give each tag once (`TAG:V`).
- **Compare two builds at pinned clocks, never as they run** (2026-11-27): over an afternoon of measuring the hot box
  warmed from 78-83 to 83-84 °C and the GPU clock the allocator granted fell from ~420 to ~250 MHz (the mean over 22
  screens), so of two as-it-runs tables 30 minutes apart the newer build came out 0.3-1.6 fps ahead, the next build
  0.3-2.8 behind, on screens no change touched too. Pin the GPU at 200 MHz and cap the CPU at 1.104 GHz (at 1.416 the
  allocator still pulled it to 1.1-1.3 on the hottest runs), run uncapped, old, new, old, new
  (`unity/captures/perf-20261126/hotab.sh`): there each build's runs repeat within 0.0-0.6 fps. Pin the pose model as
  well (`model=lite`): an "auto" scene runs lite or full on a hot box depending on the NPU's time, and full's memory
  traffic costs the GPU.
- **Measure with someone in view too** (2026-11-26): a bench with nobody in front (npubench, autoplay) never shows what
  only a tracked body draws, like the skeleton mirror's ~34 IMGUI draws a frame (the home screen's render thread +4 ms).
  Send a body over Wi-Fi (`fake_sender --script idle --host <box>`) for those screens.
- **After a reboot the box shows its stock launcher** (Tundu isn't the default of its two home apps): PerfLab files and
  measuring scripts then talk to nobody, and screenshots show the launcher. `adb shell am start -n
  al.tundu.games/com.unity3d.player.UnityPlayerActivity` first (2026-11-27). The box can also reboot in the middle of a
  measurement: twice on 2026-12-03 under load (~19:41 during clip runs of `pose_npu_test`, ~22:38 during an A/B at pinned
  clocks), with no panic log in pstore and only boot-time entries in the dropbox; the scripts went on measuring a paused
  Tundu behind the launcher. Check `dumpsys activity activities | grep mResumedActivity` (and the uptime) between windows.
- **IL2CPP compiles the game's C++ with `-Os` in Unity's Release builds for Android**: `BoxBuild` adds `-O2` through
  `--compiler-flags` (it lands after Unity's own flag: check `Library/Bee/Playerf92aca11.dag.json` after changing it). A
  change of compiler flags recompiles all ~650 MB of generated C++ (~6 min here); keep other memory hogs closed.
- **Work per vertex or per edge at runtime costs the box hundreds of milliseconds** (2026-11-25): the chibis' closedness
  check (a `Dictionary` entry per vertex and per edge, a few pieces' worth) took 0.1-0.65 s a new look; IL2CPP's
  `Dictionary<TKey,TValue>` fetches `EqualityComparer<T>.Default` on every lookup (3.8 % self time of the main thread
  in the profile). Work out such things at import (`ChibiArtImport.WriteClosedTable`) or with plain arrays, and profile
  a first-time path on the box (`box-profile.sh`): the editor on the PC hides it.
- **A model's pieces and bones can share names** ("Head", "Eyes", "Mouth" on the chibis): a lookup by name over a
  whole copied model finds whichever comes last, and the chibis' head and face lookups got the pieces, which were then
  destroyed (2026-11-25: turning heads, faces and blinking had never worked; see the chibi bullet). Look bones up among
  the armature or a renderer's `bones`, and check what a lookup found.
- **The PlayMode tests' Game view is wider than the TV** (its screenshots are 1240 x 600, 2.07:1): a shot that fits
  between side panels there can break on 16:9 (Shpata!'s map, 2026-11-25: on the box the hero stood behind the left panel
  and the opponent under the climb's). Place such shots by numbers at 16:9 and look at a box screenshot
  (`adb exec-out screencap -p`) before calling a screen done.
- **The box's GPU driver compiles a shader the first time something is drawn with it** (Mali, OpenGL ES): the first
  place with lamps in Shpata! stalled the map 1.3 s (its glows' shader), the first hit's sparks and the see-through
  hero likewise, while building the place took 2 ms. `SwordWorld.Prewarm` draws each material once off-screen as the scene
  starts (a tiny quad each, a hidden camera into a 16 px texture: each material's keywords pick its variant). A long
  "worst" frame in `[Perf]` the first time something appears is this; other games may have the same.
- **A camera drawing into an MSAA render texture logs an error on the box** (OpenGL ES makes the texture single-sampled,
  URP's pass asks for two samples: "RenderPass: Attachment 0 was created with 1 samples but 2 samples were requested"):
  Superboks!'s and Shpata!'s portraits did at every portrait (fixed 2026-11-25: `antiAliasing = 1`). The editor shows
  nothing: grep the box's `logcat -s Unity:E` after a new render texture.
- **A PerfLab mode that runs a game with nobody in front must check the game is playing** (2026-11-22): Lunapark!'s
  `booth=` waited for a player ("Kthehu para kamerës") and its first numbers were of a frozen booth (no moles, fruit or
  particles). Look at a box screenshot of the measured screen, or the game's log, before trusting such numbers.
- **The box and the editor draw OnGUI's colours differently: fixed for the batched HUDs in `HudBatch`** (2026-11-20/21).
  The box (an Android player in linear colour space) draws OnGUI into an sRGB screen that encodes what it's written, and
  an sRGB texture's sample comes decoded: a picture's own colours come out right, but a colour's numbers (a tint, a
  word's colour) written as given came out pale (Pikturo!'s red paint dollop salmon pink beside the red stroke it paints,
  Superboks!'s health segments pastel (120, 228, 251) instead of (48, 199, 245), its navy plates blue-grey, every batched
  HUD's tints). The editor encodes nothing on the way out but still decodes the sample: colours come out as given,
  pictures too dark and too saturated (Pikturo!'s wood, (223, 163, 101) in the art and on the box, was (182, 90, 32) in
  every editor screenshot). `TunduHudBatch` now takes the colour to linear on the box and the texture's sample back to
  sRGB in the editor (`HudBatch.SrgbScreen`), words included (taken to linear everywhere, they were far too dark in the
  editor: Pikturo!'s ink (59, 38, 71) as (11, 5, 16)). So editor screenshots of the batched HUDs before 2026-11-21 show
  their pictures darker than the TV does. Pass colours as designed, never pre-converted (Pikturo!'s own `Tinted` is
  gone). IMGUI's own pictures (GUI.color, `GameHud.Box`, `SportHud.Panel` / `Rounded`) are still pale on the box (IMGUI
  converts a label's colour, not a picture's tint): an IMGUI picture beside a batched HUD takes `HudBatch.Tint(colour)` (Pikturo!'s stamp print,
  Vishu!'s cursors and bars); IMGUI-only screens (menus, results, Sporte!, Tenis!...) wait for P3. **Translucent
  pieces** blended in linear on the box, in gamma in the editor, so a dark panel over a bright scene was lighter on the
  box (Gara!'s place panel, Night at 0.8 over the sky: (90, 93, 115) against the editor's (44, 55, 85)), soft shadows
  fainter, glows wider: **fixed the same evening for the batch**. Unity's `GL.sRGBWrite` does nothing on OpenGL ES (a
  grey drawn with it off came back encoded all the same), so the camera plugin switches the encode off around the
  batch's one draw (`srgb_write.cpp` in libtundupose: GL_EXT_sRGB_write_control, which the box's Mali-G52 has; render
  events in order with the draw) and the shader draws as in the editor. `HudBatch.GammaBlend` checks it once as the app
  starts by drawing a grey pixel each way (logcat `[HudBatch] The screen's sRGB encode switches off (grey 128 read back
  188 encoded, 128 not ...)`; a GPU without the extension keeps the linear blend); PerfLab `hudgamma=0` draws the old
  way. On the box the batch's panels now land on the gamma blend within 0-1 levels (Gara!'s place panel over the sky
  (54, 58, 88) where the linear blend gave (93, 95, 115)), opaque colours unchanged to the level, and Pikturo!'s soft
  shadows, glows and anti-aliased edges look as in the editor. IMGUI's own translucent pieces still blend in linear
  there. And a tint multiplies a picture's own colours: tint only white pictures (Zana!'s gold star tinted with a blue
  wand's colour came out olive, with a rainbow's blue brown: `star_white` since 2026-11-21). Box against editor:
  `unity/captures/hudtint/` (before_* / after_* on the box, 2026-11-21; gamma_* the same scene in both blends).
- **A chibi isn't ready in the frame it's made** (2026-11-19): every piece of its model's wardrobe stays alive until the
  frame ends (`Destroy` waits) and its bones stand in the import pose (the head near the floor) until something poses it.
  A camera drawing one that frame (Superboks!'s portraits) drew all the pieces uncoloured, or aimed at the canvas: the
  opponents made during the game had empty portraits, the first one (drawn a few frames late) a fine one. `Chibi.Build`
  switches the pieces off at once now; draw or measure a chibi only after its first pose (`BoxerView.Posed`).
- **A chibi's fists can't go over its head**: its arms are shorter than its head is tall, so fists straight up or in a
  V hide behind the head (Superboks!'s winner cheered with no visible arms). Cheer with the fists pumped beside the
  head, out and forward.
- **Place camera shots by numbers before looking** (2026-11-19, Superboks!'s cutaways): placed by eye, a camera beside
  the ring looked through a rope (they run at ±2.2 m), the referee stood between the camera and the winner, heads were
  cut. `tools/boxing/shots.py` projects the boxers' and the referee's points for a candidate shot (keep cameras inside
  the ropes); then check it in a screenshot.
- **On the box IMGUI writes a label's colour as linear, its pictures' as given** (2026-11-17; in the editor both as
  given): a batch that writes words like pictures draws coloured words paler there (and laid out by `GetCharacterInfo` at
  the screen's size, ~10 % narrower: IMGUI lays a line out at the GUI size and its synthesised bold wider). `HudBatch`
  writes its colours as given with the box's encode switched off, or takes them to linear where it can't be (since
  2026-11-21: the gotcha on OnGUI's colours), and spreads to
  `GUIStyle.CalcSize`; compare any new batched words with IMGUI's in box screenshots (pixel widths and sampled colours,
  not by eye).
- **A waiting screen is a screen people stand in front of**: Zana!'s ran 22-25 fps on a hot box for minutes because its
  menu was ~40 IMGUI draws, while every measurement was of a wave. Measure menus and waiting screens too (`hud=0` shows
  what the HUD costs).
- **A point built from two noisy joints carries both joints' errors** (2026-11-17): the hand cursors' wrist pushed 0.3
  of the forearm on was 1.3x the wrist's error plus 0.3x the elbow's, and the elbow is the pose model's worst joint while a
  hand moves in front of the body: the cursors jumped a quarter to a half more than the wrist alone. Build such points
  from one noisy joint and a steady one (`Body.HandPoint`: the wrist from the smooth shoulder), and score a new point on
  the recordings with `tools/motion/hand_replay.py` before using it.
- **A bmesh op's new vertices aren't always at the end** (2026-11-17, art/fairy/props.py): an op that deletes as it
  builds (`create_cone` with a zero top radius) leaves freed slots that later parts' vertices fill, so "the vertices
  after index n are this part's" painted other parts' colours onto cones (blue castle roofs turning pink). Mark each
  part's vertices in a layer (`bm.verts.layers.int`) instead, and remove the layer before export.
- **A rewritten game's Update keeps the shared plumbing** (2026-11-16): Zana!'s garden rewrite dropped
  `GameNavigation.HandleCommonKeys()` (Back did nothing) and the two-player `_slots.Locked` / `_slots.Update(tracker.Bodies)`
  (nobody was read in two-player mode; the two-player PlayMode test caught it). Copy those lines from a game that has
  them (ArcadeGame, TennisGame). And effects placed for one camera move with it: Zana!'s drawn shapes sat 2.4 m ahead of
  the fairy for the chase camera behind her; with her facing the camera that was 3 m from the lens (a white blur).
- **Colours that reach a shader as numbers stay as written** (Zana!, 2026-11-15): `Mesh.colors` and
  `MaterialPropertyBlock.SetVectorArray` pass sRGB values unconverted, and this project renders in linear space, so a
  saturated green came out milky mint (the lands looked washed out next to the textured props). Convert with `.linear`;
  `SetColor` and `RenderSettings` colours are converted already.
- **A PerfLab file left on the box is applied as the app starts** (2026-11-14): reinstalling and starting Tundu with an
  old `perflab.txt` there opened Yjet! straight away with the old switches, and the new file's `planet=`/`diff=` came
  too late (the scene was open: PerfLab doesn't reload it, and Yjet! reads its switches in Start). Remove the file after
  measuring (`rm .../files/perflab.txt`), or write `scene=Menu` first when a scene's own switches change.
- **Stop fake_sender before switching the box's scene** (2026-11-14): a scripted player sent to the box over Wi-Fi keeps
  playing whatever is on the screen; switched to the home screen with PerfLab, its "both arms up" started Vishu! (it
  pressed nothing there: Vishu! logs every press, `[Dress] ... hand presses`). Wait for the sender to end (or kill it),
  then load the scene, and check the log for presses that changed the user's things.
- **A stripped driver names all its code after one symbol** (2026-11-13): the box's render thread showed 57 % "in
  `gles_vertexp_bb_neon_transform_and_produce_clip_bits`", which even called itself four deep: `libGLES_mali.so` exports
  few names, and simpleperf gives every internal function the nearest one. Read the callers (`-g callee`): draws,
  framebuffer switches, constant buffers. Also `box-profile.sh -t Thread-5` found an idle Java thread of that name before
  the render thread (empty profiles): it now takes the busiest.
- **A skybox draws every pass of its shader** (2026-11-13): a bake pass added to Tundu/Sky for `Graphics.Blit` was drawn
  over the whole frame. Keep such passes in a shader of their own.
- **IMGUI draws cost the box's render thread ~0.16 ms each** (Gara!'s split screen, 2026-11-13): ~45 a frame were ~7 ms.
  `HudBatch` takes pictures and words (`Text`) into one draw call; check the words' look against IMGUI's in screenshots.
- **GPU-bound A/Bs drift with the heat by more than small effects** (2026-11-13): at a pinned 200 MHz the same race
  varied ± 2 fps between 22 s windows, and `sky=0` gained 13-15 % in three sessions and nothing in the fourth (85 °C).
  Alternate configurations in one race, repeat across sessions, and measure CPU and GPU changes each under its own limit
  (CPU capped with the GPU fast, GPU pinned with the CPU free).
- **On a hot box the GPU (200-400 MHz) pays for draws and texture reads, not for arithmetic** (Vishu!, 2026-11-12):
  batching ~140 IMGUI pictures into one mesh, uploading the camera picture without CPU copies, reading one texture less
  per screen pixel and denoising only the shown part gave +18-21 %; fewer square roots and a lower-resolution soft map
  gave nothing measurable. Measure such changes as it runs too (`box-cpu-ab.sh -g 0 -x ''`): less CPU work lets the
  power allocator clock the GPU higher. And read the poses/s column: an "as it runs" A/B where someone walked into view
  for some configurations compares different loads.
- **Measure a two-player game in a live versus match, with the CPU capped too** (2026-11-13): Gara!'s waiting screen was
  limited by its menu's IMGUI and a race by its CPU threads, so waiting-screen A/Bs of GPU layers meant nothing there.
  PerfLab `mode=versus` (+ `track=` for Gara!) and `fake_sender --script <game>_duo --alternate --host <box>` start one
  without touching the menu; cap the CPU at the hot box's 1.416 GHz (`su 0 sh -c 'echo 1416000 >
  /sys/devices/system/cpu/cpufreq/policy0/scaling_max_freq'`, 1800000 to undo) as well as pinning the GPU, or a cool box
  hides CPU limits. Under `MSYS_NO_PATHCONV=1`, give Windows programs `D:/...` paths: fake_sender silently never ran with
  `/d/...` and a "solo match" started from whatever the box's camera saw.
- **What a chibi costs is its pixels** (2026-11-13): two-sided with a heavy per-pixel light; lit per vertex and culled it
  is cheap, skinning is ~3 %. New characters: keep closed pieces closed (`Chibi.IsClosed` culls them) and small ones on
  the low model (lit per vertex).
- **The split screen draws every vertex and pixel twice** (Tenis!, 2026-11-13): at a pinned 200 MHz its resolution and
  the crowd's ~670 spectators were most of the frame (0.75 → 0.6 of the screen +36 %; then no crowd at all another +13 %,
  as one mesh with half the vertices +4-5 %), while the sky, shadows, particles and grass detail cost 0-2 %. Look at
  resolution and vertex counts first there; the hot box's render thread spends half its time in the Mali driver, per draw
  and per vertex. PerfLab's `res=` in a split screen sets the screen's resolution only: the split's own scale stays
  through URP's render scale and a copy (`res=0.75` with a 0.6 split = 0.6 + a copy), so add `scale=1` to compare.
- **An OnGUI that uses no GUILayout sets `useGUILayout = false`**: else Unity calls it for a Layout event before every
  Repaint, and the whole HUD runs twice a frame (Tenis!, Volejboll!, Gara!, the skeleton mirror since 2026-11-13). With
  it off GUILayout doesn't work: check before adding a GUILayout call there.
- **IMGUI on the box writes an sRGB texture's decoded sample without converting it**: a batch drawn inside OnGUI that
  re-encoded the sample to sRGB came out ~5 % brighter while the screen's encode was on; matching IMGUI there means
  sampling and multiplying by the colour only (`TunduHudBatch` with `_SrgbScreen` 1: the colour taken to linear). With
  the encode switched off for the batch (`HudBatch.GammaBlend`, 2026-11-21) the sample goes back to sRGB, as in the
  editor. Check such a change by sampling the same pixels in box screenshots of both paths.
- **Driving a game's menus with adb keys changes the user's remembered choices** (2026-11-12: Lunapark!'s hall was left on
  "FESTË" and another booth; there ↓ goes into the menu rows and ↑ back to the booths, ← → change the focused row). Note
  the menu's state from a screenshot first, prefer PerfLab's `scene=`/switches, and put back what keys changed.
- **A loop over a camera frame on the box: one row at a time, and time it with the thread's own clock** (2026-11-11):
  the A55 cores are in-order with a 32 KB cache, and a 1024 px picture's rows lie exactly one page apart; a loop that
  reads four rows side by side (a block average), or resamples pixel by pixel from two, stalled on every cache line:
  10-34 ms a frame of the camera thread, which the pose AI waits for. One row at a time into a small line of sums
  halved the plain C, NEON did the rest (2-3 ms). Wall time says little with a game running beside the test
  (`pose_npu_test --selftest` uses `CLOCK_THREAD_CPUTIME_ID`), and `top -H` / `box-cpu-ab.sh` show which thread pays:
  a change that makes one thread cheaper can simply move the work to another (a full-size camera picture: the camera
  thread −15 % of a core, Unity's main and render threads +13 %, the game slower).
- **A new piece on the camera thread gets profiled in a game that shows the camera picture** (2026-11-11): the clip
  tests of 2026-11-10 timed the engine with no game beside it and the first live check ran on the home screen; the
  thread's real load (the picture for Vishu!, 76 % of it) only showed when Vishu! was opened, as skipped camera frames.
  After changing anything in the camera plugin: `box-cpu-ab.sh` with `scene=Dress` and `scene=Arcade`, and the stats
  line's "camera frames skipped".
- **An A/B that loads one camera game straight after another must check the picture is there** (2026-11-11): the feed
  bug (fixed) left Vishu! with its doll and no picture, and the numbers looked like a fast Vishu!; the camera thread's
  CPU share was the giveaway (the same in every configuration). Go through `scene=Menu` when in doubt.
- **Judge picture filters for the pose AI on real footage** (2026-11-10): the detector's local contrast (CLAHE) won
  on a dim copy made with synthetic noise and went into the box; on the real dark-room clip it amplified the camera's
  grain and found the player in 0.3 % of the frames (averaging pixels and frames: 63 %). Record the condition with
  `tools/motion/box_clip.py` and test on that (`tools/npu/tracklab.py`, `pose_npu_test --clip`).
- **A guard that only compares with the frame before can lock in the wrong state** (2026-11-10, the left/right
  guard): once one garbage frame had slipped through, it "corrected" the model's right answers back to the flipped
  body for 30 frames. Anchor such a guard to something absolute (the body clearly faced the camera) and let the way
  back always pass.
- **Check a port against its reference on recorded inputs, not through the loop** (2026-11-10): tracking is closed
  loop (each crop comes from the last answer), so two correct implementations drift apart on the same clip. The C++
  (`pose_trust.h`) is replayed on the lab's dumped model answers frame by frame (`tools/npu/trust_check.sh`): there a
  wrong line shows as a number, not as "a bit different".
- **Measure the box only when it's quiet** (2026-11-08): after a restart Android recompiles apps in the background
  (`dex2oat`, e.g. Google Play Services: ~60 % of a core, load average 10, ~10 min), and every game then runs 18-27 fps
  with the main thread 2-3x slower: it looked like a regression in the new build. Before measuring: `adb shell "ps -A |
  grep -c dex2oat"` is 0 and `/proc/loadavg` under ~4.5; compare against another game measured the same minute.
  **Check again after every install** (2026-11-19): a background compile started some minutes after installing the
  APK, Android's package manager hung on it and its watchdog restarted the whole system mid-measurement
  (`/data/system/dropbox/system_server_watchdog@*`, "Blocked in handler on PackageManager"); the Superboks! numbers taken
  before it were 20-45 % low (main thread 35-50 ms against ~13 on the quiet box), and every one after it was empty.
- **Measure the box's GPU uncapped and with the clock pinned** (2026-11-06): at a 30 fps cap a cheaper frame only
  shows as an idle GPU, and above ~80 °C the power allocator moves the GPU clock between configurations (and GPU
  cycles per frame aren't comparable across clocks: memory stalls cost fewer cycles at a lower clock).
  `tools/dev/box-tennis-gpu.sh -g 300` (Tenis!) and `tools/dev/box-gpu-ab.sh -g 300` (any scene, "name|PerfLab
  settings" pairs) run PerfLab `fps=60` with the clock pinned; the hot box's real clock is 200-250 MHz, so that's where
  to compare. Full-screen copies are expensive on this GPU: check `androidBlitType` (Auto, not Always) and prefer
  `BoxGraphics.Settings.ScreenScale` to URP's render scale.
- **Tell the pose model's glitches from moves on raw samples** (Tenis! 2026-11-06): the low-lag One Euro track smears a
  one-frame jump into a two-frame "move" that passes any speed rule. A median of three takes one-frame glitches out for
  one sample of delay; a move measured from where the hand trustably was, carried by two steps, not all in one step and
  not straight back takes most of the rest (`SwingDetector`). For ground truth use two models on the very same frames
  (`box_clip.py` + `clip_models.py`, `swing_replay.py agree`): a label from the path's own median calls fast real
  reversals (waves) glitches.
- **Gestures glued to a noisy joint look broken** (Tenis! 2026-11-06): the racket following the pose model's wrist every
  frame shook and bent; the user asked for clean strokes read from the swing (speed, direction) instead. Prefer
  discrete gestures that trigger authored animation over mapping a magnified joint position onto a held object.
- **Programmer art reads as "AI games"** (Sporte! 2026-10-22): primitives for people, flat pale light, random-colour cube crowds and grey HUD boxes were judged not even ready to polish. Make real assets as code instead (Blender headless scripts with previews you look at, baked AO, a rig with authored clips, venues with bevels and textures), one art direction, a broadcast-style HUD. Render previews and look at them before wiring anything into Unity.
- **The Bash tool chokes on long inline scripts with apostrophes** ("unexpected EOF while looking for matching `''"), even in quoted heredocs: write the script to a file in the scratchpad and run that.
- **Inside an `Activity`, `Time` is the activity's own seconds and `Kit` its `ActivityKit`**: write `UnityEngine.Time.timeScale` / `.unscaledTime`, and don't name a type `Kit` (the athletes' outfit enum is `Wear`).
- **IMGUI refuses a `GUI.matrix` scaled by 0** and logs an error, which fails PlayMode tests: clamp pop-in scales.
- **Blender vertex colours for Unity**: store linear values and export the FBX with `colors_type="LINEAR"` (Unity passes them to the shader as they are). Generic rigs driven by Playables + IK need `optimizeGameObjects` off; meshes merged at runtime need `isReadable` and no mesh compression (uv1 holds exact region numbers): `SportsArtImport` does both.
- **A doubles partner moved by the same body stands in front of the ball** (Tenis! 2026-11-05): with the camera high
  behind the back player, a net player on the same line covered every ball coming to the back player (seen in the
  screenshots, not the tests). Offset it sideways (`NetOffset`) and look at the picture, not only at the rules.
- **A physical hit needs a ball the body can reach** (Tenis! 2026-11-03): the abstract timing rules never looked at the
  ball's height, and with no air drag a slow ball arcs high, comes down steep and kicked up to 3.7 m at the baseline.
  Measure where balls reach the player (a perfect simulated racket at every ball, per level) before tuning windows.
  To iterate on engine-free rules without the editor (this laptop has no .NET SDK): Unity's own
  `Editor/Data/NetCoreRuntime/dotnet.exe` + `Editor/Data/DotNetSdkRoslyn/csc.dll` compile them with
  `tools/logic-tests/UnityShim` and `Library/PackageCache/com.unity.ext.nunit@*/net40/unity-custom/nunit.framework.dll`
  (reference only the managed `System*.dll`, `mscorlib`, `netstandard` of `NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21`)
  into an exe that runs the [Test] methods by reflection: seconds per run instead of minutes.
- **Procedural swings must start from the pose the arm is in, and turn at a capped speed** (Tenis!'s racket, 2026-10-21:
  starting from a fixed "ready" pose and skipping the backswing when time was short teleported it ~0.9 m in a frame).
  An animation driven by a rule's contact time also needs the wind-up done beforehand (the racket goes back as the ball
  comes), or a swing that reaches the game late through the camera has no time left. Check with a per-frame step test.
- **`PartMesh` vertex colours are stored as given and read as linear** (this project is linear): palette colours come
  out pale (Tenis!'s blue court looked washed out, 2026-10-20). Tenis! sets `PartMesh.Srgb = true`; Fluturo! doesn't
  (its look was tuned that way). Material colours set with `SetColor` are converted already.
- **Motion speeds read at the moment they cross a threshold depend on where the camera frames fall** (Tenis!: the same
  backhand read 3 or 8.6 torso lengths/s at 30 fps). For a strength (power), wait a frame or two for the peak; keep the
  start's capture time for timing.
- **`GUIUtility.RotateAroundPivot` under a scaled `GUI.matrix` turns around the wrong point** (its pivot is taken in
  screen pixels): the skeleton mirror drew only its level bones whenever the screen wasn't 1080 high (the editor's
  Game view; fixed 2026-10-21). Rotate with `GUI.matrix = matrix * Matrix4x4.TRS(a, rotation, one)` (`GameHud.Line`).
- **IMGUI 9-slice boxes smaller than their border draw a square** (2026-10-19: a black square flashed on the dress as
  Vishu!'s toast popped in): `DressGame.Panel` shrinks the corners with the box. Text measured with `CalcSize` renders a
  little wider in a scaled-down Game view: pad pills (`DressGame.TextWidth`).
- **2D clothes on a turning body need the turn, not the picture's widths**: squashing to the shoulders' projected width
  shrank and flipped them. See `Turn` (sections, two sheets, columns along the section) before changing it, and check
  with `fake_sender --script turn`.
- **PowerShell rewrites mangle UTF-8** (2026-10-16): `Get-Content -Raw` + `Set-Content` in Windows PowerShell 5.1 read a
  BOM-less UTF-8 file as ANSI and wrote it back double-encoded ("ë" became "Ã«") with a BOM. Rewrite files with Python
  (`open(..., encoding="utf-8", newline="")`) or the Edit tool. PowerShell also strips quotes from arguments to
  native programs (`python -c "..."` breaks): put scripts in a file.
- **Texture atlases need gaps between cells** (2026-10-16): Vishu!'s pieces packed edge to edge showed thin lines of the
  neighbouring cell along their borders (bilinear filtering + mipmaps). `tools/dress/outfits.py` packs 16 px apart.
- **IMGUI draws in sRGB, and `Graphics.DrawTexture` leaves uv1 undefined**: a custom material drawn in `OnGUI` (Vishu!'s
  coloured thumbnails, Tundu/Outfit with `_LinearOut` 0 and `_UseExtra` 0) must not convert its output to linear
  (colours came out too dark) or read TEXCOORD1 (it held garbage: random rainbow thumbnails). Material colours set
  with `SetColor` are converted to linear in this linear project; `SetVector` passes values as they are.
- **Hand bubbles must be laid out around the player's actual shoulders, not the intended framing**: the camera
  framing only re-centres past a tolerance (2-3 %), which left Vishu!'s bubbles ~60 px from where arms reach.
- **IMGUI can cost more than the 3D** (Tenis!, 2026-11-07): a menu of SportHud panels (rounded: every pixel of the panel
  shaded, a draw per layer: shadow, gradient, rim) and outlined text (five or ten draws of the text) cost the box ~13 ms
  a frame, while every new 3D shadow and particle cost nothing measurable. One plain layer per panel, no outlines on dark
  panels, two-draw drop shadows over the scene; check any HUD with PerfLab `disable=MotionDebugOverlay,TennisGame`
  (`box-tennis-gpu.sh nogui`).
- **The box's GPU (Mali-G52 2EE) pays for every layer** (2026-10-30): full-screen passes (post-processing ~13 ms, the
  copy of a scaled or HDR image to the screen ~3-4 ms), procedural noise (`sin()` hashes), and IMGUI, which draws
  each element separately: an outlined text is N+2 draws of the text, a panel each of its layers. Sporte!'s menu HUD
  cost ~15-20 ms. Two more from Sporte!: a `clip()`/discard anywhere in a shader, even behind an `if`, costs Mali the
  early depth test for everything drawn with it (make it a variant), and real-time shadows cost in the surfaces that
  sample the map per pixel, not in drawing the map (a shorter shadow distance changed nothing). Check new effects and
  HUDs on the box (`PerfLab`, `[Perf]`), not in the editor.
- **Porting MediaPipe's pose models to Rockchip's NPU** (2026-10-30), each cost an hour: RKNN-Toolkit2 reads TFLite
  through TensorFlow ≤ 2.14, whose interpreter segfaults listing MediaPipe's tensors (hand it LiteRT's `Interpreter`:
  `convert.litert_interpreter`); TF 2.14 pins an old `ml_dtypes` that breaks onnx ≥ 1.17 (onnx 1.16.1); opencv-python
  needs libGL in WSL (use headless); MediaPipe's person detector stores its weights **sparse** (DENSIFY ops), which the
  toolkit's reader can't parse: densify them with LiteRT **without XNNPACK** (with it, the DENSIFY outputs are never
  written and the weights come out garbage), and empty the sparse originals. On the NPU: unused outputs are not free
  (the segmentation mask was over half the landmark model's time), NHWC outputs get a CPU transpose appended
  (append a TRANSPOSE to NCHW in the TFLite: the two cancel), float16 models get their uint8 input converted on the CPU
  (write the native float16 input yourself; on the RK3566 it's NHWC, `RKNN_QUERY_NATIVE_INPUT_ATTR`). Check every
  step against MediaPipe on pictures (`compare.py`): a half-pixel crop convention difference showed up as ~2 px.
- **Judge a converted pose model on fixed crops, not through tracking** (2026-11-01): on dim living-room pictures even
  the float16 build ended ~10 px from MediaPipe end to end (a tiny difference moves the next crop, then everything),
  while on the same crops it is 0.3 px off: `compare.py --crops`. RKNN's quantization reads `.npy` calibration inputs
  channels first (3, h, w) whatever the model's layout; `quantized_algorithm` "kl" / "mmse" clip a regression output's
  range (world joints 135 / 16 cm off): look at every output, not only the cosine of the whole.
- **Stopping a background task doesn't stop a script it started** (2026-10-30): TaskStop ended the tool's shell but
  `bash round3.sh` kept driving the box, so two scripts fought over it (overwritten switches, cleared logs, keys) and
  the numbers were wrong. Stop such scripts by PID (`Get-CimInstance Win32_Process -Filter "name='bash.exe'"`, match
  the command line, `Stop-Process`), and check none is left before measuring again. It happened again on 2026-11-27: a
  chain script "stopped" while it waited went on afterwards, built, reinstalled the app and started Unity's tests in the
  middle of another A/B (void numbers, a hung adb). Its leftover `tail -F` monitors outlive the session too.
- **Profile before guessing, and with the right symbols** (2026-10-31): a profile symbolised with Unity's own
  `libunity.sym.so` from the editor folder (another build than the APK's) named a plausible but wrong culprit
  ("material property-sheet copying") and cost an evening; the real one was the JPEG decode. Use the build's own
  symbols and DWARF call graphs (`tools/dev/box-profile.sh`; frame-pointer chains stop inside libunity). On the A55
  cores the expensive things were plain CPU work: a JPEG decode per frame (15 ms), IMGUI labels (~0.1 ms each, every
  text twice for its shadow), and IL2CPP's "faster (smaller) builds" running generic value-type code through a slow
  shared path (17 % of the home screen's main thread): the box build uses "faster runtime".
- **Engine code stripping vs CreatePrimitive** (found 2026-10-12 on MuMu): the build strips engine classes no script
  names, but `GameObject.CreatePrimitive` adds a collider from native code. Without `Assets/link.xml` (keeps
  Box/Sphere/Capsule/MeshCollider) every primitive logged an error on Android and **Bowling broke** (ball without
  collider: NullReferenceException in `BuildBall`, then every frame). Editor tests can't see this: after installing an
  APK, check `adb logcat Unity:E`. Keep link.xml when adding engine features used only through native code.
- **Cloud secrets that can never be lost**: the Android release keystore and the release key file (boxes can't be
  updated without them), and `CODE_PEPPER` (every card's hash depends on it). Back them up offline (docs/cloud.md).
- In a Bash tool, `pkill -f "wrangler dev"` kills the tool's own shell (the pattern matches its command line): find the
  PIDs with `ps` instead. Cloudflare's docs sites are blocked in the cloud container (WebSearch summaries work).
  Maven Central rate-limits bursts (HTTP 429 with a tiny body); `tools/cloud-java-tests/run.py` retries.
- **unityMCP pins itself to the user's other project "apa-roll" after restarts.** First call
  `set_active_instance "MoveItGames@36707906"`. If calls say "no instances", just retry.
- **Any new unityMCP connection during Play mode triggers a recompile** that breaks game state (domain reload
  disabled in Enter Play Mode settings). For in-game checks: write capture times to
  `unity/MoveItGames/Temp/moveit_capture.txt` (DevCapture → `unity/captures/*.png`), press Play once, make **no MCP
  calls**, wait for `[MotionSystem] Listening` in `%LOCALAPPDATA%\Unity\Editor\Editor.log` **before** starting
  fake_sender, then read `[Gesture]` / `[Runner]` / `[Dress]` / `[Bowling]` lines from the log. Delete the marker after.
- **Long menu items (APK build) time out on MCP but keep running**: follow `[BoxBuild]` lines in Editor.log. If the
  editor seems stuck, enumerate the Unity process's windows; a modal dialog may be blocking. Editor.log keeps old
  `[BoxBuild] APK built` lines (and the MCP retries can run the menu item again): judge by the APK file's timestamp.
- **Don't poll unityMCP while PlayMode tests run.** The bridge can log an error mid-run and Unity fails the running
  test for it. Start the run, then wait for `%USERPROFILE%\AppData\LocalLow\Tundu\Tundu\TestResults.xml` to change
  (the folder follows the product name, it was `MoveIt\MoveIt` before the rebrand). Copy the returned job id exactly.
- `HomeScreenTests` sets the Input System's editor focus rule to "all input goes to the game" and its background
  behaviour to "ignore focus" during the test: by default keys only count while the Game view has focus, and losing
  focus resets the keyboard. Right after a test whose fake_sender.py process had just exited, that swallowed the first
  key (failed 3 runs in a row on 2026-10-08 until fixed).
- `IdleFidgeting_TriggersNothing` saw one false bowling throw once (2026-10-08) while the laptop had 0.3 GB free RAM
  and was paging; it passed on re-run and in every other run. If it repeats without memory pressure, investigate
  `UnderhandThrowDetector` with bursty packets.
- **fake_sender's arm motions are not rigid arms**: `arm_keys` moves wrist and elbow each in a straight line, so a
  forearm can shrink or stretch, which the forgiving punch rule may read as a straight arm sweeping (a false punch). The
  boxing scripts (`box`, Fluturo!'s old `brawl`) keep a boxer's guard (`guard_punch`, fists up all along) and its hook folds back on an arc around the
  elbow (`fold=True`). Arm motions crouch with the body since 2026-10-15 (before, the fists stayed up while the shoulders
  dropped: a "punch"). The simulator in `PunchDetectorTests` uses two-bone IK with fixed bones.
- Motion speeds are measured over ≥ 12 ms of camera time (`Body.MinSpeedInterval`): bursts of packets 1 ms apart
  (a stalled sender on a paging laptop) otherwise turned camera noise into fake fast swings (a false bowling throw).
- **Take the motion rig's parts from `MotionSystem.Instance`, never `FindAnyObjectByType`** (2026-11-01): every scene
  builds its own rig (MotionSystem, gestures, input, hands, overlay); the menu's lives on and later ones remove
  themselves at the end of their first frame, so during that frame a search can return the doomed copy (the camera
  test then drew no skeleton at all). `BodyInput.Instance` / `BodyHands.Instance` keep the first instance.
- **Scenes store every serialized tuning value.** After changing a default in `MotionSystem`/`BodyGestures`/game
  scripts, run *MoveIt → Build All Scenes*, or the old value stays in the scenes.
- **After editing Java in the androidlib, call refresh_unity before building**, or Unity compiles the old copy.
  The library needs `buildToolsVersion "36.0.0"`. Use `handleLifecycleEvent`, not `setCurrentState`.
  **Don't switch MediaPipe back to LIVE_STREAM**: it stalled on MuMu.
- **The laptop is short on RAM (16 GB, often < 1 GB free with IntelliJ + MuMu + Unity) and C: is nearly full.**
  An APK build's IL2CPP step runs clang++ on every core: with the quick runner beside it, clang died with "LLVM ERROR:
  out of memory" (Exception Code 0xC000001D, 2026-11-16). Build alone; the retry reuses the finished objects.
  Keep everything large on D:. Gradle's cache is at `D:\.gradle`. Suggest closing IntelliJ before builds, and moving
  the Windows page file to D: (the user must do that).
- Unity re-added Ads/Analytics/Purchasing from its template once; they were removed with the Mobile Dependency
  Resolver. **Keep them out.**
- IMGUI colors look washed out on Android (the gray background should be dark): the box's sRGB screen takes its
  pictures' tints as linear and blends in linear (the gotcha on OnGUI's colours). The batched HUDs show their colours right
  since 2026-11-21; IMGUI-only screens are fixed by the UI Toolkit rewrite in P3 (until then `HudBatch.Tint` only for an
  IMGUI picture that sits in a batched HUD).
- Albanian text: the user is a native speaker and should review new strings.
- **Blender + Unity + IntelliJ don't fit in 16 GB together.** On 2026-10-08 the Unity editor vanished mid-test
  (no crash report, 0.7 GB free): close Blender or IntelliJ before long Unity runs.
- Blender scripting: `Image.pack()` reverted a generated image's pixels (load the palette from its PNG instead);
  bmesh refuses a second face on the same vertices (double-sided leaves need their own vertices); in Unity
  `GetComponent<T>() ?? Add…` doesn't work (fake null). FBX export: `bake_space_transform=True`, forward `-Z`,
  up `Y`, model facing -Y in Blender → faces +Z in Unity at scale 1 (verified with the dino).
