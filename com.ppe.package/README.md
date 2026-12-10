# Vedanta PPE Training (`com.vedanta.ppe-training`)

Interactive PPE training: 3D PPE room and worker character, a 9-step equip sequence with wrong-item validation,
English / Hindi / Odia texts and voice-over, player controls, and the reusable sequence toolkit.

## Requirements
- Unity 6 (6000.0 or newer)
- **Universal Render Pipeline** project (the materials and the scene's post-processing use URP shaders)
- Input System package set as the active input handling (Project Settings > Player > Active Input Handling = *Input System Package* or *Both*)
- Packages `com.unity.ugui`, `com.unity.inputsystem`, `com.unity.render-pipelines.universal` are installed automatically.

## Install
Pick one:
- **Git (recommended, shared by all projects):** Window > Package Manager > + > *Add package from git URL* and use
  `https://<your-git-host>/<repo>.git?path=/com.vedanta.ppe-training#v1.0.0`
- **Local folder:** Package Manager > + > *Add package from disk* > choose `package.json` in this folder
- **Tarball:** Package Manager > + > *Add package from tarball*

After importing, the installer runs once and copies the language files and the voice-over audio into
`Assets/StreamingAssets` (existing files are kept, only missing entries are added). It also imports the TextMesh Pro
essential resources if the project does not have them. Run it again any time with **Tools > PPE Training > Install Content**.

## Use
1. **Tools > PPE Training > Open PPE Scene** (scene is `Packages/com.vedanta.ppe-training/Scenes/PPE.unity`).
   For the **Practice** scene use **Tools > PPE Training > Open PPE Practice Scene**
   (`Packages/com.vedanta.ppe-training/Scenes/PPE-Practice.unity`).
2. To ship it in a build (Training and/or Practice entries): **Tools > PPE Training > Add PPE Scene To Build Settings** and **... Add PPE Practice Scene To Build Settings**.
3. Press Play. Language is chosen on the first screen; the controls guide, the pot-redressing intro and the 9 PPE steps follow.

## What is inside
| Folder | Content |
|---|---|
| `Runtime/PPE` | `PPEOnboardingManager`, `PPEWalkthroughController` (player interaction, wrong-item feedback) |
| `Runtime/Toolkit` | Interactive Sequence Toolkit: `WorkflowSequenceManager`, `InteractableItem`, `SequenceUIController`, ... |
| `Runtime/Content` | Language / voice system: `Loc`, `Voice`, `LanguageBoot`, `LanguagePanelBinder`, `FontSetup`, `TtsService` |
| `Runtime/Player` | `WalkthroughController` (movement / look / zoom; trimmed - no Pot Redressing dependency) |
| `Editor` | Content installer, menu items, toolkit inspector |
| `Art` | 3D models, materials, textures, lighting data used by the scene |
| `Scenes` | `PPE.unity` (training), `PPE-Practice.unity` (practice) |
| `StreamingAssets~` | `Content/{en,hi,or}.json` and `Audio/{en,hi,or}/*.wav` (copied by the installer) |

## Notes
- Scripts live in the assemblies `Vedanta.PPE.Runtime` / `Vedanta.PPE.Editor`. Reference them in your own asmdefs if you call the PPE classes.
- `WalkthroughController` has a Pot-Redressing tool hover that is compiled out. Add the scripting define `POT_SEQUENCER` only in a project that also contains the Pot Redressing sequencer scripts.
- Voice-over audio is generated from the JSON text (`Tools/generate_audio.py` in the source project). If you change a voice script, regenerate the audio so the file name hash matches.
- Texts are keyed by a hash of the English source text, so editing an English line creates a new key; add the Hindi / Odia text in the content files.


## Requires the Sequencer
Unzip the Sequencer zip (`Vedanta_Sequencer`) into `Assets/` before adding this package. Scripts (Sequence, SequenceHandler, Toolkit, Language, Practice) live there, in assembly `Vedanta.Sequencer.Runtime`.


## UPDATE 2.0.0 - PPE Package (com.ppe.package)
Single self-contained package. It now includes the Vedanta Sequencer (`Sequencer/`) - do NOT also keep `Assets/Vedanta_Sequencer`.
Import: Package Manager > + > Add package from disk > `package.json`, or copy this folder into the project's `Packages/` folder.
Menu: Tools > PPE Package. Edit PPE titles / on-screen text / audio words in `Sequencer/Runtime/Script/PPEScript.cs`.
