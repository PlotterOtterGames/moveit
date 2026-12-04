# Request for quotation: all-in-one motion-game console (camera built in)

Paste this to 3-5 ODMs on Alibaba (makers of RK3576 TV boxes, of Android camera bars, of AI camera boxes). Keep
the answers in a table: price at each quantity, NRE, lead time, sample cost, CE documents. Written 2026-12-04 from
docs/sourcing.md, docs/box-os.md and the box measurements in docs/hardware.md.

---

**Subject: RFQ: Android console with built-in camera, Rockchip RK3576, custom firmware, 100 / 500 / 1000 pcs**

Hello, we make camera-based motion games for families (the player moves in front of the TV, the camera reads their
body with the NPU). We are looking for a manufacturer for our console. The customer connects **only HDMI and power**:
the camera, the computer and the cooling are one device that sits on top of the TV (a bar or a small cube).

**Hardware**
- SoC: **Rockchip RK3576** (we run our pose models on its NPU with RKNN). Please also quote an RK3588 version.
- Memory: 4 GB LPDDR4/4X, 32 GB eMMC (8 GB / 64 GB as an option).
- **Camera, built in, facing the room**: 1080p at **60 fps** (30 fps minimum), **wide angle 100-120° diagonal**, low
  distortion (not fisheye), a **low-light sensor** (Sony IMX307 / IMX335 / IMX415 or similar). UVC over an internal
  USB connection is fine (or MIPI CSI with working Android Camera2 support). A **physical privacy shutter**, and the
  camera tiltable about ±15° (TVs stand at different heights).
- **Cooling**: our games load the GPU and the NPU together for an hour at a time. The SoC must stay **below 80 °C for
  1 hour at full GPU + NPU load in a 30 °C room**. A passive aluminium heatsink and vents are preferred; a quiet
  temperature-controlled 5 V fan (under 25 dBA) is acceptable. Keep the camera sensor away from the hot side.
- Mounting: sits on top of the TV (a clip for TVs 0.5-10 cm thick) or on the TV stand; a 1/4" tripod thread.
- Ports: HDMI 2.0 out; power by USB-C or DC with an **EU plug** adapter; 1x USB-A for service; Wi-Fi 5 or 6 +
  Bluetooth 5; Ethernet optional.
- Remote: IR or Bluetooth, with our logo.

**Software (your firmware team)**
- Android 14, a release (user) build, our boot logo and boot animation.
- Our app installed as the **only home app (launcher)**; our app as a system app signed with the platform key is a
  plus.
- No Google apps, IPTV apps, vendor app store or vendor OTA updater; adb over the network off.
- The camera available to apps through Android's camera API (external camera HAL on if the camera is USB).
- RKNN runtime/driver present for the NPU (we bundle our own runtime 2.3.x).
- We need to update our app and later the firmware ourselves (signed OTA): please say how you support that.

**Branding and packaging**
- Our logo on the shell and the remote; our printed retail box with an insert; quick-start and warranty cards
  (we provide the artwork).

**Compliance**
- **CE documents for this exact model**: RED (Wi-Fi/Bluetooth), EMC, LVD (power adapter), RoHS; WEEE marking.

**Please quote**
1. Unit price at 100 / 500 / 1000 pcs (with and without packaging).
2. NRE: enclosure tooling or modification, camera integration, firmware customization.
3. Lead time for 2-3 samples, for a pilot of 50-100, and for the batch.
4. Sample price, warranty, and the dead-on-arrival rate you guarantee.
5. If you already make an Android device with a built-in camera (a camera bar, a video-call box, an AI camera
   box), please send its photos and spec: we would rather adapt an existing design than tool a new one.

Thank you.
