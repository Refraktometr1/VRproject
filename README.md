# VRproject

This is a standalone Meta Quest project for **Unity 6000.7.0f1**. The starting scene uses a head-tracked camera, a directional light and a one-meter floor grid. The grid and mountain horizon give you fixed points to look at as you turn or lean. No controllers are required.

## Open the project

1. Install Unity 6000.7.0f1 with Android Build Support, the Android SDK and NDK tools, and OpenJDK.
2. Open the repository root in Unity Hub and let Unity restore the packages.
3. Open [Main.unity](Assets/Scenes/Main.unity). In **File → Build Profiles**, select **Meta Quest** and choose **Switch Profile** if needed.

The [Meta Quest profile](Assets/Settings/Build%20Profiles/Meta%20Quest.asset) uses OpenXR, Vulkan, IL2CPP and ARM64. The Android application ID is `com.refraktometr1.vrproject`.

## Test on a headset

1. Enable developer mode on the Quest, connect it with a USB data cable and approve USB debugging in the headset.
2. In the Meta Quest build profile, select the Quest as the run device. Choose **Build And Run** and save the APK as `Builds/VRproject.apk`. Use **Build** to create the APK without a device.
3. Look down, turn your head and lean slightly. The view should follow your head while the floor and horizon stay fixed. Floor tracking uses the headset's calibrated floor height.

The scene has no artificial movement, controller actions or gameplay yet. Local builds, caches and signing keys are excluded from Git.
