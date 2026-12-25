# The box's "operating system": hiding Android behind MoveIt

Goal: the family turns on the TV and sees **only MoveIt**: your boot screen, your home screen with the games, and a
small Settings page. Never the Android home screen, app store or system menus.

We don't write an operating system. The box keeps Android underneath (drivers, Wi-Fi, HDMI, USB camera, updates), and
we hide it in layers, from "works today" to "factory firmware":

| Layer | What the user sees | Who does it | When |
|---|---|---|---|
| **1. MoveIt is the home screen** | Box boots into MoveIt; remote Home/Back always land in MoveIt | The app itself (done) | Now |
| **2. Provisioning script** | No Android launcher, no app store, no screensaver; box named MoveIt; our boot animation if the box allows | `tools/provision/provision.ps1`, ~3 min per box | Pilot, 10–30 boxes |
| **3. ODM custom firmware** | MoveIt boot logo from the first second; no Android anywhere; no vendor junk | The Shenzhen box maker, from our files | Batch 1, 100–300 boxes |
| 4. Own firmware (only if needed) | Same as 3 | Us, building Android from Rockchip's SDK | Only if no ODM will do 3 |

## Layer 1: MoveIt is the home screen (done)

- `Assets/Plugins/Android/AndroidManifest.xml` declares the app as a **HOME** launcher (`singleTask`, so pressing Home
  never opens a second copy). Once it's the default, Android starts it at boot and the remote's Home button returns to it.
- The app runs full screen with no Android status or navigation bars, and no Unity splash.
- **Home screen** (`Assets/Shell/Scripts/MainMenu.cs`, new on 2026-12-25): nine game cards in a row, turned by stepping or
  ← →; ↑ reaches **Settings** (the gear). A developer's build also shows a key: the shelf with the other games.
- **The boot has one look from the first moment**: `logo.bmp` (the ball at rest) -> `bootanimation.zip` (it jumps, and
  at the end lies still) -> the app's window with the same ball -> the app's own start, where it jumps up and
  makes the name.
- **Settings** (remote only; families need nothing more):

  | Item | What it does |
  |---|---|
  | Wi-Fi | Shows connected/not connected. OK opens Android's Wi-Fi screen (the one Android screen we still use); Back returns to MoveIt |
  | Volume | ← → in 10% steps, set directly without Android's volume bar |
  | Language | Shqip / English, remembered |
  | Camera | Status and fps. OK opens the camera test (skeleton view); Back returns |
  | Version | App version (automatic updates come later) |
  | Device | Model and Android version, for support calls |
  | *Android settings* | **Hidden.** Press OK on "Device" 7 times. For technical support only |

- Remote input lives in one file, `Assets/Games/Common/RemoteInput.cs`: D-pad = arrows, OK = Enter / D-pad center /
  gamepad A, Back = Esc. If a box's remote sends something else, fix it there.
- Android calls (volume, opening Wi-Fi settings) are in `Assets/Games/Common/AndroidDevice.cs`, simulated in the editor.

**Build the APK:** Unity → *MoveIt → Box → Build Android APK* (the first run switches the project to Android, the second
builds). Output: `builds/android/MoveIt.apk`.

## Layer 2: provisioning each box (pilot)

```bash
powershell -ExecutionPolicy Bypass -File tools/provision/provision.ps1 -Inspect
```
`-Inspect` lists a new box model's launchers and all apps into `tools/provision/logs/`. Add vendor junk (OTA
updaters, IPTV apps, anything unknown) to `tools/provision/disable-packages.txt`.

```bash
powershell -ExecutionPolicy Bypass -File tools/provision/provision.ps1
```
For each box this installs the APK (with camera permission granted), makes MoveIt the default home, disables the stock
launcher and the listed apps (reversible: `-Undo`), turns off screensaver and sleep, names the box, then reboots
straight into MoveIt. Add `-BootAnimation` to also install our boot animation. That only works if the box's adb allows
`root` + `remount` (many cheap Rockchip boxes do). Use `-Device 192.168.x.x:5555` to do it over the network.

Branding files come from one source, `unity/MoveItGames/Assets/Resources/brand.json` (name, colors, package id):
```bash
motion-service-py/.venv/Scripts/python tools/branding/make_branding.py --size 1920x1080
```
This produces `tools/branding/out/bootanimation.zip`, `logo.bmp` (first boot screen) and `preview.png`, plus the
app icon and TV banner in `Assets/Branding/`.

What can still show Android at this layer: the very first logo before the boot animation (the vendor's logo, in
the bootloader), the Wi-Fi screen when opened from Settings, and Android's volume bar when using the remote's volume
keys. Layer 3 removes these.

## Layer 3: ODM firmware (Batch 1). What to ask the box maker for

Send the ODM `logo.bmp`, `bootanimation.zip`, the release APK and this list. Ask for written confirmation of each item
**before** paying for the batch.

1. **Boot logo**: our `logo.bmp` in the bootloader/resource partition (the first screen at power-on).
2. **Boot animation**: our `bootanimation.zip` in `/system/media` (or `/product/media`, `/oem/media`).
3. **MoveIt preinstalled as a privileged system app** (`/system/priv-app`) and the **only HOME app**. Stock launcher
   removed, not just hidden.
4. **Removed**: Google apps/Play Store, IPTV/streaming apps, vendor app store, **vendor OTA updater**, demo apps.
5. **Clean firmware**: no preinstalled malware (cheap boxes have shipped with BadBox). Ask for the firmware's package
   list and test the network traffic of a sample box before ordering.
6. **Device name** "MoveIt", time zone **Europe/Tirane**, default language our choice, no setup wizard. (Since 2026-12-25 the app sets the
   zone itself the first time it starts, where it is the device's owner or has root, and asks the language itself: `BoxClock.java`, `FirstStart`.)
7. **USB camera works through Android's camera API** (external camera HAL enabled), and survives reboot and replug,
   **with its fast modes**: the HAL's `FpsList` (`/vendor/etc/external_camera_config.xml`) must let our camera's 640x480
   at 60+ fps through. The X98K Pro's list bounds each size by the first entry at least as tall and drops faster rates,
   so with our camera (one rate per size) 640x480@120 and 1280x720@60 vanished and only 1024x768 and up at 30 fps
   remained (docs/hardware.md "USB camera on the X98K Pro"). Since 2026-12-21 the app raises that bound itself where it has
   root (`CameraModes`, docs/hardware.md "The delay from a hand to the TV"); a box without root needs 640x480's bound at 121
   in the firmware, and the camera's exposure controls open to our app (item 13): the fast mode doesn't run without them.
   Test our camera on their firmware.
8. **adb**: off in shipped units, or locked to our key. Keep a way for us to re-flash or update.
9. **Remote**: our logo printed on it; confirm which key codes OK/Back/Home/Volume send.
10. **Box shell print** and **retail packaging** with our logo; **CE** documents for the box and the camera.
11. A **factory-reset** path that comes back to MoveIt (because MoveIt is in the system image).
12. **TV game mode over HDMI (ALLM)**: Android 11+ with `Display.isMinimalPostProcessingSupported()` = true, so the
    TV switches to its low-latency game mode when our app runs (our manifest asks for it). TVs otherwise add
    50–150 ms of picture processing. Our app logs `TV game mode (ALLM) supported: …` at start.
13. **USB camera holds 30 fps and stays bright in a dim room**. Android's external camera HAL never offers a fixed range
    (only [f/2, f]: `[15, 30]` on the X98K Pro) and passes none of the camera's UVC controls to apps, so either the
    camera's power-on settings are right (from the camera supplier) or the firmware sets them when the camera appears:
    exposure auto priority off (a steady 30 fps), gain and gamma up for dim rooms (on our camera: gain 100, gamma 160,
    saturation 100 took Vishu!'s mirror from mean 31 to 107 of 255, docs/hardware.md "Low light"), or, better, lets
    our app open the camera's `/dev/video*` node (now `media:camera` 0660; ueventd + SELinux for our app only, not every
    app): our `CameraTuner` then adapts the controls to the room by itself, no root. The app logs `Camera fps ranges: …`,
    the range it chose, and `Camera tuning …` / `Camera tuning off: …`.
14. **Signed with the ODM's own release keys, never AOSP test-keys** (`getprop ro.build.tags` = `release-keys`). With
    test-keys anyone can sign "system" apps and updates; the malware boxes (T95, BADBOX) were test-key builds.
15. **Production build, verified boot, locked bootloader, no root**: `ro.build.type` = `user`, `ro.debuggable` = `0`,
    `ro.boot.verifiedbootstate` = `green`, `ro.boot.flash.locked` = `1`, no `su` anywhere.
16. **A/B (seamless) system updates** that fall back to the old system if the new one doesn't boot, and for every
    firmware release the **signed OTA images** (full, and incremental from the previous release) sent to us: we deliver
    them through our own update channel (docs/cloud.md "Firmware"), their OTA updater is removed (item 4).
17. **Device owner**: device-admin supported (`android.software.device_admin` in `pm list features`) and Tundu set as
    device owner in the factory image (`al.tundu.games/al.moveit.cloud.AdminReceiver`), so app and firmware updates
    install silently.
18. **A clock battery (RTC)** if the board has the connector: the date survives unplugging (Game Pass and TLS need it).
19. **The NPU usable by our app**: the pose AI runs on the NPU (the GPU stays the games'), through our own copy of
    Rockchip's runtime (RKNN 2.3.2 in the APK) opening `/dev/dri/renderD129`. On the X98K Pro it works with the
    firmware's 2022 driver 0.7.2 (a warning only), the node is open to apps and SELinux is permissive; in a user build
    with SELinux enforcing, apps must still be allowed to use the NPU node. A recent RKNPU driver (0.9.x) is welcome:
    Rockchip recommends it for runtime 2.x.
20. **A thermal policy that keeps the SoC under 80 °C whatever the game, the room and the session, and clocks that
    come down when the work does.** Measured 2026-12-04 (docs/hardware.md "Fixed clocks and the heat they hold"): with
    the camera and the AI running the X98K Pro sits at ~72 °C before a game draws anything, our games head for 77-86 °C,
    and as built the power allocator lets the SoC climb to its 85 °C target, where it pulls the GPU to ~290 MHz (the
    cliff at ~82-83 °C: a fifth of Vrapo!'s frames late; "Where the box's power goes"). Our constraints: no fan, no
    custom case, only the outside camera. **Since 2026-12-04 the app sets (a) and (b) itself** on every start through the
    stock firmware's `su` (`BoxPower.java`, `BoxGraphics.Power.Product`; the same way it already sets the camera's
    brightness, item 13), so on the X98K Pro nothing here needs the box maker; (c) is moot under (b)'s 600 MHz cap (200-600
    MHz all run at 0.85 V: a half-busy GPU at 600 costs what a fully busy one at 300 does). Ask only if a firmware is made
    anyway (and for a box whose `su` is closed, item 15), most important first:
    **(a) the power allocator's control trip at 78 °C and its switch-on at 68 °C** (`thermal_zone0` trip points 1 and 0,
    now 85 and 75; on the dev box with root the SoC then held 77.5 °C under Vrapo!, the game slower instead: 19-20 fps)
    and its `integral_cutoff` at a few degrees (now 0: the integral only grows while the SoC is over the target and
    clears below the switch-on trip, so after a heavy game a light one stays trimmed for 20 minutes and more);
    **(b) the CPU's top clock 1.416 GHz and the GPU's 600 MHz** (a CPU cycle at 1.608 or 1.8 GHz costs 1.38-1.53x the
    energy of one at 1.104, at 1.416 1.18x; the GPU's 700 MHz needs 0.9 V against 0.85: ~30 % more energy a cycle for
    17 % more clock; under these caps every game but Sporte!'s football and Gara! keeps its 30 fps with 0-1.4 % of frames
    late); **(c) a GPU governor that clocks down a half-busy GPU** (its `simple_ondemand` holds the top clock from ~40 %
    load: over ~17 minutes of home screen and games it spent 972 s at 700 MHz and ~10 s between 300 and 600; Linux's
    default thresholds go up at 90 %); **(d) the stock case's best cooling**: a heatsink or thermal pad touching the SoC,
    vents, if the ODM has a variant (the shell's mold stays theirs); and a 1-hour test at our heaviest game under (a) and
    (b); **(e) the camera's 640 x 480 at 30 fps allowed** by the external camera HAL (`/vendor/etc/external_camera_config.xml`,
    its `FpsList`: now only 1024 x 768 and up reach Android, and the camera costs ~5 °C just by streaming; what 640 x 480
    would save isn't measured). The CPU governor (`interactive`: `target_loads` 65, `timer_rate` 20 ms,
    `min_sample_time` 40 ms) keeps all four cores at the top clock for any game (100 % of the time at 1.8 GHz on the home
    screen at 30 fps, 2026-10-31); with (b) that top is 1.416. (The advice here until 2026-12-03, the top clocks while
    cool and 1.4 GHz only near the cliff, was for the frame rate; for staying under 80 °C the caps all the time win.) The
    app can't change any of this (it needs root, which the shipped firmware must not have, item 15), and Rockchip's power
    HAL only knows "interactive" and a performance boost, so Android's sustained-performance hint would raise the clocks,
    not cap them.
21. **The memory at its full clock.** Found 2026-12-23: the X98K Pro's firmware runs its memory at a fixed 780 MHz (`clk_scmi_ddr` in
    `/sys/kernel/debug/clk/clk_summary`) with the memory's own clock control switched off (`/proc/device-tree/dmc/status` = `disabled`);
    Rockchip has start-up files for this chip at 1056 MHz. Our games wait for the memory more than they compute (11 cycles an instruction;
    docs/hardware.md "Vrapo!'s lush look"), and the camera, the pose AI and the graphics share it. An app can't change it: the loader sets
    it for the memory chips on the board. Ask: which memory chips, are they rated for 1056 MHz, and a firmware that runs them so; when
    comparing sample boxes, read this number first.

With item 3 (a system app signed with the firmware's platform key), MoveIt can later have its **own Wi-Fi screen**
and restart/power-off buttons. Ask the ODM whether they can sign our APK with their platform key, or whether they'll
build it into each firmware release. Silent updates don't need the platform key: device owner (item 17, or
`provision.ps1 -DeviceOwner` on pilot boxes) is enough (docs/cloud.md "Updates").

**Signing key:** release APKs must be signed with *our* keystore (not Unity's debug key), and every update must use the
same key, or boxes can't update. Create it once, back it up in two places, and never lose it.

## Layer 4: own firmware (only if no ODM delivers layer 3)

Build Android from Rockchip's SDK for the chosen board: a Linux build machine, roughly 300 GB of free disk and a few
days of work. Same result as layer 3, but we maintain it. Only worth it at larger volumes.

## Optional: hard kiosk lock

If pilot families still find ways out (some remotes have an "Apps" or "Settings" key), turn on Android's **lock task
mode**. This needs a small device-admin component in the app plus `adb shell dpm set-device-owner …` on a freshly reset
box. Not built yet. Add it only if the pilot shows it's needed.

## Phase 1 checklist additions (when the sample boxes arrive)

First box, 2026-10-30: **X98K Pro** (Rockchip RK3566 "BOX DEMO V10" board, 4 GB, Android 11 userdebug, build
X98KPRO_20231007-1607). Its full report is in `tools/provision/logs/` (gitignored); `provision.ps1 -Inspect` now also
runs `inspect-box.sh` (USB camera support, NPU, GPU, display, temperatures, who talks to the network).

- [x] `provision.ps1 -Inspect` on each box; fill in `disable-packages.txt`. X98K Pro: two vendor OTA updaters (ABUpdate
      `com.abupdate.fota_demo_iot` and Rockchip's), a vendor app store and "memory cleaner" (`com.yxt.*`, system rights),
      Aptoide TV, HiTV, CetusPlay, factory test apps; Kodi, Netflix, Prime Video, YouTube and the media apps are a
      product decision (commented out)
- [ ] Remote: does OK arrive as Enter / D-pad center? Back as Esc? Home returns to MoveIt? Any "Apps"/"Settings" key?
      (X98K Pro: D-pad, OK and Back drive Tundu over `adb shell input keyevent`; the real remote is `fdd70030.pwm` IR)
- [x] `-BootAnimation`: does this box allow root + remount? X98K Pro: yes (`ro.debuggable=1`, so `adb root` works);
      the stock animation is `/system/media/bootanimation.zip`
- [ ] After provisioning and reboot: boots straight into MoveIt, no launcher chooser, no screensaver after 30 minutes
- [ ] Settings → Wi-Fi opens and Back returns; volume works; language persists after reboot
- [ ] `adb logcat MoveItMotion:V *:S`: is ALLM supported (box + our TV)? Which camera fps ranges, and does the camera
      stay at ~30 fps with the room lights dimmed? X98K Pro: **no ALLM** (`allmSupported false`, also no game content
      type), so the TV's own Game mode has to be switched on by hand. Only 1920x1080 at 60 Hz offered to apps. With our
      camera (2026-10-30): fps ranges `[[3, 6], [4, 9], [10, 20], [15, 30]]`, so the app keeps the default range, and
      only 1024x768 and up at 30 fps (item 7); its fps in a dimmed room not measured yet (the pose AI held it to 10-11)
- [x] Security properties (items 14-15): `getprop ro.build.tags ro.build.type ro.debuggable ro.boot.verifiedbootstate`;
      watch the box's network traffic on guest Wi-Fi for unknown destinations (BADBOX check). X98K Pro, **out of the
      box**: adb listens on port 5555 on the network with no authorisation (`ro.adb.secure=0`,
      `persist.internet_adb_enable=1`), userdebug build, SELinux permissive, unlocked bootloader (orange), a setuid
      `/system/xbin/su`, a fake Pixel 5 fingerprint, security patch 2021-10-01: anyone on the same Wi-Fi gets a root
      shell. Fine for development, never for families: layer 3 must be a user build with adb off. Network in the first
      25 minutes: Google services, and the stock launcher (system uid) holding several HTTPS connections to a
      Cloudflare-hosted server; provisioning disables that launcher
- [ ] `pm list features` lists `android.software.device_admin`? `provision.ps1 -DeviceOwner` on a reset box, then a
      `beta` update installs without a prompt (`adb logcat TunduCloud:V *:S`). X98K Pro: the feature is there and
      the box has no accounts
- [ ] Unplug the box for a minute: is the date still right after boot (RTC), and how soon does the network fix it?
      (X98K Pro: time zone set to London out of the box, and 6 s behind the laptop with automatic time on)
