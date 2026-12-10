# PPE Package (com.ppe.package)

Unity 6 package: PPE training scene, art, scripts, English/Hindi/Odia content and the Vedanta Sequencer. Everything is inside one folder.

## Import into a project
1. Click **Code > Download ZIP** (or `git clone`). No Git LFS needed.
2. Unzip and copy the **`com.ppe.package`** folder into your Unity project's **`Packages`** folder (so you have `Packages/com.ppe.package/package.json`).
3. Open the project in Unity 6 (URP project, Input System active). On first import the package joins the one large model (`LargeFiles~` -> `PPE_Only_Room.fbx`) and copies the language/audio content by itself.
4. **Tools > PPE Package > Open PPE Scene**, then Play.

If the room model is missing: **Tools > PPE Package > Join Large Files**.
Delete any `Assets/Vedanta_Sequencer` folder first - the Sequencer is already inside this package.

Edit titles / on-screen text / audio words in `com.ppe.package/Sequencer/Runtime/Script/PPEScript.cs`.
