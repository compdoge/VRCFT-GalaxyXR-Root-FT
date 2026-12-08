# Galaxy XR Root Face Tracking (VRCFaceTracking module)

PC side of **Galaxy XR root face tracking**. A rooted Samsung Galaxy XR
(`SM-I610`) streams its full face and per-eye tracking to this
[VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking) module, so your
VRChat avatar's face and eyes follow yours.

The headset side is the KernelSU module **Galaxy XR Face & Eye Tracking** from
[compdoge/gxr-root-ft](https://github.com/compdoge/gxr-root-ft).

> ### No ALVR, no Steam Link, no streamer needed
> This module talks directly to the headset module over your local network. It
> works with any way you play PC VR (Steam Link, Virtual Desktop, cable, ...) or
> none at all.
>
> It **replaces** the old "ALVR Module" (VRCFT-ALVR-UE) that earlier
> instructions pointed to. That module was only used for its packet format; it
> never needed ALVR either.

## What you get

Compared with the face/eye data that normal OpenXR streaming provides:

1. Pupil dilation
2. Individual (per-eye) gaze
3. Jaw open no longer clamped above 0.5 while the tongue is out
4. Tongue roll

## What you need

- **Headset:** Galaxy XR with root (KernelSU / DFRoot) and the
  **Galaxy XR Face & Eye Tracking** KernelSU module installed
  ([gxr-root-ft releases](https://github.com/compdoge/gxr-root-ft/releases/latest)).
- **PC:** VRCFaceTracking installed and working.
- Headset and PC on the **same Wi-Fi / LAN**.

## Install

1. Download `GalaxyXRRootFT-vX.Y.Z.zip` from the
   [latest release](https://github.com/compdoge/VRCFT-GalaxyXR-Root-FT/releases/latest).
   Do not unzip it.
2. Open VRCFaceTracking -> **Module Registry**, click the **Install from .zip**
   button, and pick the ZIP. VRCFaceTracking loads it right away. (Older
   VRCFaceTracking 5.x calls the button **Install Custom Module**.)
3. **If you used the old "ALVR Module" before, uninstall it** (Module Registry,
   or delete `ALVRModule.dll` from `%APPDATA%\VRCFaceTracking\CustomLibs`), then
   **restart VRCFaceTracking**. Both modules listen on UDP 41463, so only one can
   run at a time, and an uninstall only completes on restart.
4. Check that **Galaxy XR Root Face Tracking** is listed and active.
5. Launch VRChat with face tracking (OSC) enabled.

**Updating:** install the newer ZIP the same way. If VRCFaceTracking says a
restart is needed (the old DLL is still in use), restart it.

There is no PC IP to enter: by default the headset finds the PC by broadcasting.
To pin a PC IP instead, use the headset module's WebUI (see the
[gxr-root-ft README](https://github.com/compdoge/gxr-root-ft#set-a-custom-pc-ip)).

## If it doesn't work

- **VRCFaceTracking log says "Cannot listen on UDP 41463".** Another program,
  usually the old ALVR Module, already uses the port. Remove it (step 3) and
  restart VRCFaceTracking.
- **Module loads but nothing moves.** Windows Firewall must allow inbound
  **UDP 41463** for VRCFaceTracking, and the headset and PC must be on the same
  network. The log shows "Receiving face/eye data from ..." once the first
  packet arrives.
- **Auto-connect is flaky** (some routers filter broadcast, or the PC is on
  another subnet): pin the PC's IP in the headset module's WebUI.

## For developers

### Wire format

One UDP datagram to port **41463** = `"UniExpr\0"` + 88 `float32`
Unified-Expression weights (indexed by VRCFT `UnifiedExpressions`) + an 11-float
eye tail = **404 bytes**, little-endian. Tail order:
`Version, LOpen, ROpen, LPupil, RPupil, MinDil, MaxDil, LPitch, LYaw, RPitch, RYaw`.
The headset puts yaw in the Pitch slot and pitch in the Yaw slot; the module maps
`Gaze.x <- Pitch slot`, `Gaze.y <- Yaw slot`. This format is frozen so every
released headset module stays compatible. See `GalaxyXRRootFT/UniExprPacket.cs`.

### Build

Needs the .NET 7 SDK. net7.0 is the target the VRCFaceTracking module docs and
VRCFT-ALVR use; VRCFaceTracking 6.0 (net10) loads net7.0 modules built against
Core 5.2.3 through its type forwards. Clone with the VRCFaceTracking submodule (pinned to
v5.2.3.0):

```powershell
git clone --recurse-submodules --shallow-submodules https://github.com/compdoge/VRCFT-GalaxyXR-Root-FT
cd VRCFT-GalaxyXR-Root-FT
powershell -ExecutionPolicy Bypass -File tools\package.ps1
# -> dist\GalaxyXRRootFT-v<version>.zip  (GalaxyXRRootFT.dll + module.json)
```

For a quick local install while developing:
`dotnet build GalaxyXRRootFT -c Release -p:InstallVRCFTModule=true`.

The version lives in both `res/module.json` and `GalaxyXRRootFT.csproj`;
`package.ps1` refuses to package if they differ.

## Credits

Based on [VRCFT-ALVR](https://github.com/alvr-org/VRCFT-ALVR) by zmerp and
curoviyxru, licensed under Apache-2.0
([`LICENSES/Apache-2.0-VRCFT-ALVR.txt`](LICENSES/Apache-2.0-VRCFT-ALVR.txt)).
The `UniExpr` eye-tail layout and its mapping (`GalaxyXRRootFT/UniExprPacket.cs`)
follow the `UnifiedExprTracking` record of the VRCFT-ALVR fork
[VRCFT-ALVR-UE](https://github.com/compdoge/VRCFT-ALVR-UE); the rest is new code.
Built against [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking)
(Apache-2.0).

## License

MIT: see [`LICENSE`](LICENSE). Third-party notices: see [Credits](#credits).
