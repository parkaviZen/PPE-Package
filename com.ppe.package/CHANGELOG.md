# Changelog

## [1.5.0]
- Uses the single Vedanta Sequencer (zip, Assets/Vedanta_Sequencer, assembly Vedanta.Sequencer.Runtime) instead of the pot-sequencer package. No package dependency on it: unzip the Sequencer first.

## [1.4.0]
- PPE Practice scene and its lighting moved to the new **com.vedanta.ppe-practice** package (it depends on this one). This package is Training only.

## [1.3.0]
- **PPE** and **PPE Practice** scenes updated to the latest project versions (Nov 18), with their new lighting data, Hindi/Odia suit materials and signboards.
- Language content updated to the full project set (all texts and voice-over, including Practice).

## [1.2.0]
- Toolkit, Content (language/voice) and WalkthroughController moved into the new **com.vedanta.pot-sequencer** package (now a dependency) so the team edits one copy. Script GUIDs are unchanged, scenes keep working.

## [1.1.0]
- Added the **PPE Practice** scene (`Scenes/PPE-Practice.unity`) (practice version of the PPE scene, uses the same room, character and scripts).
- New assets: Alu-safe-suit model/material and the Practice lighting data; 6 new checklist texts (EN / HI / OR).
- New menu items: Tools > PPE Training > Open PPE Practice Scene / Add PPE Practice Scene To Build Settings.

## [1.0.0]
- First package version: PPE scene (new room and character, `ToSelect-New` / `ToEnable` items with wrong-item validation),
  player controls, Interactive Sequence Toolkit, language / voice system, English / Hindi / Odia content and audio.
