# Sakura River headset checks

Run these checks and the [river playtest](RiverPlaytest.md) on the same standalone APK. Record headset model, build identifier, posture, controller tracking issues and any changes made to the kit. This checklist pairs with the [controls and build instructions](../README.md).

## Automated checks

Use **Window → General → Test Runner** in the Unity Editor. Run both suites. The tests include the first right-hand checkpoint, wrist-only rotation, independent simultaneous hits, drum boundaries, invalid tracking, stable capture, Zenject lifetime and the six hand and drum prompts.

For command-line verification on Windows, set `$unity` to the Unity 6000.7.0f1 Editor executable and run the following from the project root with the project closed in Unity.

```powershell
New-Item -ItemType Directory -Force -Path Logs | Out-Null
foreach ($suite in @('EditMode', 'PlayMode')) {
    $arguments = "-batchmode -nographics -projectPath . -activeBuildProfile `"Assets/Settings/Build Profiles/Meta Quest.asset`" -runTests -testPlatform $suite -testFilter TaikoRush.Tests -testResults Logs/$suite.xml -logFile Logs/$suite.log"
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "$suite failed. Read Logs/$suite.log" }
}
```

The [build entry point](../Assets/Editor/QuestBuild.cs) also runs in batch mode with `-batchmode -nographics -quit -projectPath . -activeBuildProfile "Assets/Settings/Build Profiles/Meta Quest.asset" -executeMethod TaikoRush.EditorTools.QuestBuild.Build`. Append `-taikoDevelopment` for per-hit diagnostics. The default build omits per-hit logging.

## GitHub Actions

The [Unity tests workflow](../.github/workflows/unity-tests.yml) runs Edit Mode and Play Mode as separate jobs on pull requests. It also supports manual runs from the Actions tab. The jobs run sequentially so they can use one license. Each uploads its results and logs for 14 days.

For initial setup, follow the [GameCI activation instructions](https://game.ci/docs/github/activation/) and add `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` under **Settings → Secrets and variables → Actions**. Keep credentials and license files out of the repository. After configuring the secrets, rerun the workflow.

When secrets are unavailable, including on [pull requests from forks](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets), the activation check reports a warning and skips the Unity jobs. Confirm both suite results before merging. For a skipped run, use the local commands above.

## Headset checklist

- [ ] **Q1. Cold launch twice.** Fully close the app between launches. Confirm one stationary deck, a level floor and a single tracking prompt. Each launch should log one boot, one ready session and one calibration entry.
- [ ] **Q2. Repeat one stroke.** Strike fast enough to cross the drum between frames, hold the tip below the head, withdraw and strike again. Expect exactly two sounds, two visible responses and two pulses in the striking hand. Repeat on each drum with each hand.
- [ ] **Q3. Check independent hands.** Strike two different spots on the center drum together. Expect two simultaneous impact rings at those spots. Alternate rapidly, then play two drums together. Rotate a wrist with a steady grip. Interrupt tracking and bring the stick back below the head. It must clear the plane before the next strike.
- [ ] **Q4. Fit and reset.** Adjust height, spacing, distance and angle. Practice before confirming. Hold a stick down through confirmation, then withdraw and hit again. Look around and lean. The row stays on the boat. Return to calibration and confirm three times. Reset with Y and repeat the reach check.
- [ ] **Q5. Check reach.** Press X as the left stick crosses the left drumhead. The guide should stay on 1/6 until you lift and strike again. Try the wrong hand, the wrong drum and a near miss. None should advance the prompt. Play left hand on left, center, right, then right hand on right, center, left. After 6/6, start again and cancel with B. A fresh run must start at the first prompt. Practice and the check never award points or change energy.
- [ ] **Q6. Pause and resume.** During the check, interrupt tracking on the idle hand. The gold ring should disappear. Strike with the requested hand while **CHECK TRACKING** is displayed. Restore tracking with the striking tip below the drum. Expect the same prompt. Lift and strike again to advance once.
- [ ] **Q7. Check the limits.** Reduce spacing to its minimum and keep holding the left thumbstick to the left. Strike the center drum, hold the tip down, lift and strike again. Expect exactly two hits. Check the gap between shells from both sides and widen the row again. During the reach check, hit the outer edge of the gold ring, then try just outside it. Only the first contact should count. On a cold launch, listen for a delayed first strike on each drum.

### Rim test

Use [Practice.asset](../Assets/Settings/TaikoRush/Practice.asset) to record any changes to the starting values. With the defaults, the visible radius is 145 mm, free practice extends to 163 mm and the release distance is 35 mm. A 450 ms stable pose starts calibration. The minimum center spacing is the scaled mesh width plus 5 mm, about 350.36 mm at the default size. Adjust placement first if a player cannot reach the visible outer heads.

| Contact distance from center | Free practice | Calibration and guided check |
| --- | --- | --- |
| 145 mm | Hit | Hit |
| 154 mm | Hit | No hit |
| 163 mm | Hit | No hit |
| 164 mm | No hit | No hit |

The exact distances are covered by the Edit Mode replay. On hardware, compare the same near-edge stroke across modes and note how it feels.

### Recording a failure

For a development build, use `adb logcat -s Unity` and look for `[Taiko]`. Keep the check number, hand, drum, activity, visible contact location, expected and observed hit counts and steps to reproduce. Check logs for repeated IDs or state entries. Note any missed vibration separately from a failed strike.

Device validation remains open until these checks pass on Quest. Pose replays cannot verify physical reach, speaker response or how a controller pulse feels.
