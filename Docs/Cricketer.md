# The cricketer model

Every fielder, the bowler, the keeper, the batters seen from outside and the umpire are one body, `David.fbx`.
Since 2026-12-23 it is drawn as a cricketer: short-sleeved jersey, cricket trousers, trainers.

## Where it comes from, and what you may do with it

- **"Indian Cricket Player Rigged" by numaan.k99** on Sketchfab, listed there as
  [CC Attribution](https://sketchfab.com/3d-models/indian-cricket-player-rigged-a1001b602e4f430bb9de68c24d9a4aa7).
- The file shows it was made with **Ready Player Me** (its parts are named `Wolf3D_...`), whose
  [terms](https://docs.readyplayer.me/ready-player-me/support/terms-of-use) allow **non-commercial use only, with credit**,
  unless you are a registered partner. Those terms are CC BY-NC-SA 4.0: our changed meshes and pictures
  (`Assets/Art/Cricketer`, and the kits and skins made from them) are shared under the same licence. Take the stricter of the two: fine for family play, not for a game that is sold.
- The download is called "Kohli", so the face is probably meant as Virat Kohli's.

## How it works

The skeleton is still David's, so all the animations, pads, gloves, helmets and reach are as they were. Only the
meshes and pictures are new.

1. `Tools/Cricketer/fit_cricketer.py` (Blender) fits the download to David's skeleton and writes `Cricketer.bytes`.
2. `Tools/Cricketer/paint_cricketer.py` (Blender) makes the pictures: grey cloth for any colour, the trim, the
   skin with and without a beard. "INDIA" and the number are painted out.
3. `CricketerModel.cs` puts the new meshes in place of David's whenever Unity imports `David.fbx`.
4. In Unity, under Tools > CricketVR: **Dress The Cricketer**, **Build Team Kits**; CricketVR > Scene Objects >
   **Build Keeper Hands**; then Tools > CricketVR > **Bake Person LODs**.

After changing a team's colours, only Build Team Kits is needed. To go back to the hoodie, delete `CricketerModel.cs`,
remove the two material remaps on `David.fbx` and reimport it, then bring back the kit materials from git.
