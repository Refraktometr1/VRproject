# TAIKO RUSH — Sakura River

Phase 1 is a stationary three-drum practice deck for standalone Meta Quest. Use two Touch controllers to play either stick on any drum. A swing produces a drum sound, a visible impact and a pulse in the striking hand. Practice and the optional reach check have no scoring, energy changes or timed misses.

![Sakura River guided reach check, rendered in the Unity Editor with sample poses](Docs/SakuraRiver.png)

## Open the project

1. Install Unity 6000.7.0f1 with Android Build Support, the Android SDK and NDK tools, and OpenJDK.
2. Open the repository root in Unity Hub and let Unity restore the packages.
3. In **File → Build Profiles**, select **Meta Quest** and choose **Switch Profile** if needed.
4. Open [Bootstrap.unity](Assets/Scenes/Bootstrap.unity) for Play Mode. This is the single game entry point. It loads [SakuraRiver.unity](Assets/Scenes/SakuraRiver.unity) additively. The Editor can run the automated replays without controllers. Interactive calibration needs tracked hardware.

The [Meta Quest profile](Assets/Settings/Build%20Profiles/Meta%20Quest.asset) uses OpenXR, Vulkan, IL2CPP and ARM64. Its scene list starts with Bootstrap. The Android application ID remains `com.refraktometr1.vrproject`, so installing this build updates the existing app with that ID. [Main.unity](Assets/Scenes/Main.unity) remains the original floor-tracking reference in the global scene list.

## Play on Quest

1. Enable developer mode on the Quest, connect it with a USB data cable and approve USB debugging in the headset.
2. Choose **Build And Run** in the Meta Quest profile. For a local APK without a connected device use **Taiko Rush → Build Phase 1 APK**. The output is `Builds/TaikoRush-Phase1.apk`.
3. Look ahead and hold both controllers still near waist height. Once the drums appear, try them and adjust the layout. Each stick follows its controller without a trigger or grip button.

| Activity | Control | Action |
| --- | --- | --- |
| Adjust the kit | Left thumbstick | Up/down changes height. Left/right changes spacing. |
| Adjust the kit | Right thumbstick | Up/down changes distance. Left/right changes stick angle. |
| Adjust the kit | Y or A | Y recaptures the pose and resets adjustments. A enters free practice. |
| Free practice | X or B | X starts the six-strike check. B returns to adjustment. |
| Guided check | B | Cancel and return to free practice. |

The drum row stays fixed to the deck. Spacing leaves at least 5 mm between shells at every drum size. Free practice adds 18 mm of tolerance at the rim. The guide names the hand to use and highlights the active drum. Its gold outer edge matches the precise hit radius. Finish all six prompts to resume free practice. Adjustments last for this session.

If **CHECK TRACKING** appears, the guide pauses and hides the ring. Bring the headset and both controllers back into tracking, lift the stick and strike again to continue from the same prompt. If Sakura River fails to load, press **A** to retry. In the Editor, focus the Game view and press **Enter**.

## Architecture and verification

Zenject's [ProjectContext](Assets/Resources/ProjectContext.prefab) creates a single [state machine](Assets/Scripts/Core/GlobalStateMachine.cs). Only `Bootstrapper.Start()` starts it. Boot waits for both the scene load and the scene's registration. Calibration and practice share the [same session](Assets/Scripts/SakuraRiver/PracticeSession.cs), so recalibrating never duplicates hit listeners.

The [detector](Assets/Scripts/Gameplay/StrikeDetector.cs) checks a segment between consecutive stick tips and interpolates the crossing time. Each hand must lift 35 mm above the plane before another strike. Tracking loss, recentering or moving the layout invalidates old samples. Tune these values in [Practice.asset](Assets/Settings/TaikoRush/Practice.asset). Enable **Single Drum** there for the initial right-hand checkpoint.

Run the Edit Mode and Play Mode suites in Unity Test Runner, then follow the [Quest checklist](Docs/QuestChecks.md). The [PR workflow](.github/workflows/unity-tests.yml) runs both suites when [Unity activation is configured](Docs/QuestChecks.md#github-actions). The project includes the [MIT-licensed Zenject runtime and Editor tools](Assets/Plugins/Zenject/LICENSE.txt) from Extenject 9.2.0. Builds, caches and signing keys stay local.
