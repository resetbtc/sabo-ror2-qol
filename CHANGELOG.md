## Installer (unreleased)
- RoR2BepInExPack now goes in BepInEx\plugins\RiskofThunder-RoR2BepInExPack (the r2modman name). The BepInExPack
  preloader deletes plugins\RoR2BepInExPack on every start, taking Newtonsoft.Json with it, so SaboQoL failed to load
  ("Could not load file or assembly Newtonsoft.Json"). Run the installer again to fix it; the old folder is removed.

## 1.0.1
- Always sprint follows each skill's own rule (cancelSprintingOnActivation): Huntress keeps sprinting while shooting,
  like by hand.
- Restart button on the end-of-run stats screen, next to Continue (same character and rules, no menu).

## 1.0.0
- Real FOV slider (60-170 horizontal), fixed FOV while sprinting, always sprint (hold sprint to walk),
  sprint sensitivity option in the menu, outlines on usable things, headphone audio, Ctrl+R 5 s restart,
  bullets pass through allies, Settings > SABO.GG tab with Recommended settings.
