# TechLabVR — Lab 03: Spatial UI / Wizard

Unity 6000.3.25f1, URP 17.3.0, XRI 3.2.1, OpenXR 1.16.1. No Starter Assets or additional package imports.

## Preferred: keep your existing repository and saved OpenXR configuration

Close Unity, save your scenes, and run `Apply-Lab03.ps1` from the root of the extracted archive. The installer defaults to `C:\UnityProjects\TechLabVR_FinalGit`. It checks that the repository has no local changes, synchronizes main, switches to/creates lab-3, and adds Lab03 scripts plus the optional UI hook in TechLabXRInput.cs. It does NOT replace Packages, ProjectSettings, or scenes, and does NOT commit or push. If your local bridge differs from the expected source, it stops before replacing it.

Open the existing project via Unity Hub. Wait for compilation. In the menu choose **TechLab > Lab 03 > Build or Open Spatial UI Scene**. The builder copies the actual saved Lab02 scene to Lab03 once and adds the UI. It does not rebuild the old scene. Save and press Play. Later use the same menu to open Lab03.

## Standalone alternative

The folder `TechLabVR_Lab03` is a complete *source* project derived from the last MetaXR archive. It regenerates Lab01 and Lab02 if absent. Open it in Unity Hub, wait for import, enable the Input System if requested, then use the Lab03 menu. Configure OpenXR Standalone and Oculus Touch Controller Profile if using Meta XR Simulator. This alternative does not contain the user's locally saved XR settings, so use the installer when possible.

## Controls

- Desktop: WASD / mouse as before. Tab opens/closes the tablet. With the panel open, the mouse is free: LMB selects UI by ray. P changes Ray/Poke. In Poke mode, move the cursor and press/release LMB to move the simulated tip into/out of the panel. Escape closes the tablet when not editing a field.
- Meta XR Simulator: enable the same OpenXR runtime and Right Controller Point & click setup that worked in Lab02. Right A (or left Menu if enabled) toggles the tablet; Tab in the focused Unity Game window is an alternative. Aim at the UI with the right controller, use Index Trigger or Grip. For Direct Poke choose the mode button on the tablet (or P in Unity Game), then physically move the virtual controller tip to the canvas. In Point & click, a click extends the simulated tip to a reachable surface; release withdraws it. The UI-only XRI interactor takes over while the tablet is visible, so clicking UI will not grab the workshop objects or teleport. The old left visual is hidden in Lab03 only.
- For operator ID, type in the field if keyboard input is delivered to Unity, or use TECH- and the virtual numeric keys (for example TECH-11). These keys change the actual InputField value.

## Test sequence

1. With tablet closed, point at blue module and practice tool. Verify equipment card appears.
2. Open tablet, press NEXT before entering data: validation warning.
3. Enter operator ID and turn on both safety toggles. Click SAVE DRAFT. Proceed NEXT.
4. Set load to 10%, press NEXT: error. Set 50% and proceed.
5. Step 3: press NEXT without installed module: warning. Close tablet, use original Lab02 mechanics to install the module. Reopen and finish.
6. Result screen shows PASS, ID, load, elapsed time and error count. Console prints JSON. Saved draft survives Play restart; RESET clears the draft but preserves last completed report.
7. Switch to Poke mode and test a UI button by touch, then return to Ray mode. Capture real screenshots in Meta XR Simulator.
8. Menu TechLab > Lab 03 > Check Spatial UI Setup checks scene references (not runtime functionality).

Lab05 integration: `Lab03Tablet.LastReport`, `ReportCompleted` event and PlayerPrefs `TechLab.Lab03.Report.v1` expose the completed JSON report. No network requests yet.

## Git after testing

`git status`, `git add -A`, `git diff --cached --stat`, `git commit -m "Complete Lab 3: spatial UI and service wizard"`, `git push -u origin lab-3`. Create a PR lab-3 -> main and merge; preserve branch. Do not commit Library, Temp, Logs, UserSettings.

Static source and package checks only; Unity Editor and Meta XR Simulator were not available in the build environment. Runtime tests are required on your PC.
