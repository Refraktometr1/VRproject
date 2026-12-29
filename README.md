# TAIKO RUSH — Sakura River

Play **Petal Current**, a two-minute taiko and electronic instrumental for standalone Meta Quest. Strike three drums with either Touch controller. At the fork, play **Left → Center → Left** to visit the petal garden or **Right → Center → Right** to pass under the shrine gate. Both paths share the same recording, 120 notes and finish time.

![Two jade rings offer a choice between the garden and the shrine in the Unity Editor](Docs/RiverFork.png)

## Open the project

1. Install Unity 6000.7.0f1 with Android Build Support, the Android SDK and NDK tools, and OpenJDK.
2. Open the repository root in Unity Hub and let Unity restore the packages.
3. In **File → Build Profiles**, select **Meta Quest** and choose **Switch Profile** if needed.
4. For tracked Play Mode, open [Bootstrap.unity](Assets/Scenes/Bootstrap.unity) and press Play. Bootstrap loads [SakuraRiver.unity](Assets/Scenes/SakuraRiver.unity) additively. To try the game without a headset, see [Play with a keyboard in Unity](#play-with-a-keyboard-in-unity).

The [Meta Quest profile](Assets/Settings/Build%20Profiles/Meta%20Quest.asset) uses OpenXR, Vulkan, IL2CPP and ARM64. Its scene list starts with Bootstrap. The Android application ID remains `com.refraktometr1.vrproject`, so installing this build updates the existing app with that ID. [Main.unity](Assets/Scenes/Main.unity) remains the original floor-tracking reference in the global scene list.

## Play with a keyboard in Unity

Exit Play Mode and choose **Taiko Rush → Play with Keyboard**. This starts Bootstrap, places the kit automatically and uses a fixed camera. Click inside the **Game** view to focus it. No headset or simulator is required.

| Keyboard | Action |
| --- | --- |
| **A**, **S**, **D** | Strike the left, center and right drums. Release and tap again for each beat. |
| **Tab** | In practice, switch between the full song, Fork Test and Straight Test. |
| **Enter** | Start the selected ride or replay it after the finish. |
| **Esc** | Return to practice from a ride or the finish screen. |

For a quick run, press **Tab** once to choose **Fork Test**, then **Enter**. Tap **A → S → A** or **D → S → D** as the rings land at 8, 9 and 10 seconds. Try the other side on replay.

Stop Play Mode to return to the usual scene and Touch controls. The keyboard run skips the reach check and headset survey. Use a Quest to judge tracking, comfort and haptics.

## Play on Quest

1. Enable developer mode on the Quest, connect it with a USB data cable and approve USB debugging in the headset.
2. Choose **Taiko Rush → Build River APK** to create `Builds/TaikoRush-River.apk`. Install it with `adb install -r Builds/TaikoRush-River.apk` or choose **Build And Run** in the active Meta Quest profile.
3. Look ahead and hold both controllers still near waist height. Once the drums appear, try them and adjust the layout. Each stick follows its controller without a trigger or grip button.

| Activity | Control | Action |
| --- | --- | --- |
| Adjust the kit | Left thumbstick | Up/down changes height. Left/right changes spacing. |
| Adjust the kit | Right thumbstick | Up/down changes distance. Left/right changes stick angle. |
| Adjust the kit | Y or A | Y recaptures the pose and resets adjustments. A enters free practice. |
| Free practice | Y or A | Y cycles between Petal Current, Fork Test and Straight Test. A starts the selected ride. |
| Free practice | X or B | X starts the six-strike check. B returns to adjustment. |
| Guided check | B | Cancel and return to free practice. |
| Ride | Either stick | Hit as the jade ring lands on the drum. A gold rim marks the beat. B leaves the ride. |
| Finish | A, X or B | A replays with the same kit. X opens optional feedback. B returns to practice. |

### Riding and scoring

The song starts with two seconds to prepare. Watch the rings over the drumheads. A Perfect hit within 75 ms awards 100 points and 4 spirit. A Good hit within 160 ms awards 60 points and 2 spirit. Both extend the combo. A miss clears the combo and costs 8 spirit. Spirit stays between 0 and 100 and makes the bow ripples grow. The maximum is **12,000 points**. Practice and the reach check are unscored.

The three fork beats land at 0:56, 0:57 and 0:58. The first clear side hit locks the route, even if you miss the last beat. Miss the opening side or hit both sides within 40 ms and you can choose again on the last beat. Both sides together score at most once. Without a clear selection the boat takes the garden and shows **Garden (auto)**. The boat travels at 2 m/s and never steers the headset.

**Fork Test** and **Straight Test** play the same 32 seconds and 30 notes. The side pattern starts eight seconds in. Straight Test keeps the same drumming challenge on a single channel. See the [playtest guide and replay results](Docs/RiverPlaytest.md) for the comparison and feedback records.

### Calibration and practice

The drum row stays fixed to the deck. Spacing leaves at least 5 mm between shells at every drum size. Free practice adds 18 mm of tolerance at the rim. The guide names the hand to use and highlights the active drum. Its gold outer edge matches the precise hit radius. Finish all six prompts to resume free practice. Adjustments last for this session.

If **CHECK TRACKING** appears, the guide pauses and hides the ring. Bring the headset and both controllers back into tracking, lift the stick and strike again to continue from the same prompt. If Sakura River fails to load, press **A** to retry. In the Editor, focus the Game view and press **Enter**.

## Architecture and verification

Zenject's [ProjectContext](Assets/Resources/ProjectContext.prefab) creates a single [state machine](Assets/Scripts/Core/GlobalStateMachine.cs). Only `Bootstrapper.Start()` starts it. Boot waits for both the scene load and the scene's registration. Calibration and practice share the [same session](Assets/Scripts/SakuraRiver/PracticeSession.cs), so recalibrating never duplicates hit listeners.

Each ride gets a fresh [score and route](Assets/Scripts/Gameplay/RiverRide.cs). Unity schedules the [recording](Assets/Audio/TaikoRush/PetalCurrent.wav) on its DSP clock. The session converts each interpolated crossing to song time. The [course](Assets/Scripts/Gameplay/RiverPath.cs) uses mirrored circular arcs. The scenery moves around the stationary tracking space so the player can look around independently.

The [detector](Assets/Scripts/Gameplay/StrikeDetector.cs) checks a segment between consecutive stick tips and interpolates the crossing time. Each hand must lift 35 mm above the plane before another strike. Tracking loss, recentering or moving the layout invalidates old samples. Tune these values in [Practice.asset](Assets/Settings/TaikoRush/Practice.asset). Enable **Single Drum** there for the initial right-hand checkpoint.

Run the Edit Mode and Play Mode suites in Unity Test Runner, then follow the [Quest checklist](Docs/QuestChecks.md). The [PR workflow](.github/workflows/unity-tests.yml) runs both suites when [Unity activation is configured](Docs/QuestChecks.md#github-actions). The project includes the [MIT-licensed Zenject runtime and Editor tools](Assets/Plugins/Zenject/LICENSE.txt) from Extenject 9.2.0. Builds, caches and signing keys stay local.
