# Sakura River playtest

Use the [standalone Quest build](../README.md#play-on-quest) with the same kit placement across trials. Note the headset, build, posture and tracking interruptions. **No participant responses have been collected yet.** The replay results below come from Unity tests.

## Compare the short rides

1. Calibrate with A and try all three drums. In free practice use Y to select **Straight Test** or **Fork Test**, then A to start. Alternate which one comes first across players.
2. Ask the player to follow the jade rings. Before the fork trial, ask which place they want to visit and write it down. Let them work out how to steer from the signs.
3. Both rides use 0:48–1:20 of *Petal Current*. The three side, center, side beats are at 8, 9 and 10 seconds into the trial. Compare missed rings during and just after the decision with the straight run.
4. At the summary ask whether the player could keep following the rings. Record the destination shown, including any automatic choice. Ask them to replay with A and try the other route.

## Play the full song

Choose **Petal Current**. Ask the player to try the other destination on the next run. After each ride, offer **X** for feedback before replaying. The player reports the intended route, ability to follow the rings, clarity of the choice, enjoyment of drumming, interest in another run and comfort. Straight Test skips the two navigation questions.

For intent, X means Garden, A means Shrine and Y means neither. For the other questions X means yes, A means no and Y means unsure. B discards an unfinished survey. The last answer saves one local JSON line with those responses, the actual route, automatic selection flag, score, best combo, spirit and grade counts. No names, controller paths or network uploads are used. Replay resets gameplay and retains saved feedback.

If saving fails, the answers stay in memory. Press **X** to retry the same response or **B** to discard it. Wait for **Saved** before closing the game.

With a USB-authorized Quest, retrieve the completed records from the project root.

```powershell
adb pull /sdcard/Android/data/com.refraktometr1.vrproject/files/river-playtests.jsonl Builds/river-playtests.jsonl
```

For observations or runs without saved feedback, use one row per attempt.

| Trial | Intended before play | Taken / auto | Followed rings | Understood choice | Enjoyed drumming | Wanted replay | Comfortable | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Straight | N/A | Straight | | N/A | | | | |
| Fork | | | | | | | | |
| Full 1 | | | | | | | | |
| Full 2 | | | | | | | | |

## Automated replay results

Both sides produced the results below. The short comparison plays the same 30 notes with and without steering. Combo is the streak at arrival.

| Input on each route | Results | Score | Combo | Spirit | Finish |
| --- | ---: | ---: | ---: | ---: | ---: |
| Short, all Perfect | 30 | 3,000 | 30 | 100 | 32 s |
| Full, all Perfect | 120 | 12,000 | 120 | 100 | 120 s |
| Full, all Good, 120 ms late | 120 | 7,200 | 120 | 100 | 120 s |
| Full, only first side hit, 119 misses | 120 | 100 | 0 | 0 | 120 s |
| Full, repeating Perfect, Good, Miss | 120 | 6,400 | 0 | 0 | 120 s |

The [chart](../Assets/Scripts/Gameplay/RiverRide.cs) uses a 120 BPM master recorded at 48 kHz. The main notes land once per second from 2 through 116. Extra hits fall at 15.5, 31.5, 63.5, 79.5 and 111.5 seconds. The last four seconds let the final drum decay. A waveform check of the stereo mix, averaged to mono, found the strongest 2 ms transient bin within 0–2 ms of each target in a ±30 ms window. Headset audio and controller latency still need a physical check.

The [Edit Mode tests](../Assets/Tests/EditMode/RiverRideTests.cs) check equal speed, mirrored positions, grade boundaries, missed choices, a conflicting final stroke and an entirely missed song. Opposite strikes within 40 ms of each other leave the choice open, even if one lands outside the scoring window. Only the in-window hit earns points. A missed or ambiguous first side leaves the last side available. With neither side chosen, the boat goes to the garden without a route bonus.

The [Play Mode tests](../Assets/Tests/PlayMode/PracticeControlsTests.cs) use simulated controls to verify the summary, feedback cancellation, replay reset and short ride selection. They also simulate two failed saves and check that the third attempt submits the same answers and ride results.
