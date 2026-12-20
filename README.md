# ZombieWar

ZombieWar is a top-down zombie shooter for Android. I worked on this Unity project for the IndieZ game developer test.

There are two maps, **Sandstorm** and **Checkpoint**, with three waves each. Your character aims and shoots automatically. You control where to move, when to switch guns, and when to throw a grenade.

## Screenshots

| Main Menu | Sandstorm | Checkpoint | Giant Wave |
| :---: | :---: | :---: | :---: |
| [![ZombieWar logo and Deploy button](Docs/Screenshots/MainMenu.png)](Docs/Screenshots/MainMenu.png) | [![Firing across the desert camp](Docs/Screenshots/Sandstorm.jpg)](Docs/Screenshots/Sandstorm.jpg) | [![Fighting zombies at the roadblock](Docs/Screenshots/Checkpoint.jpg)](Docs/Screenshots/Checkpoint.jpg) | [![Facing a giant zombie on Checkpoint](Docs/Screenshots/GiantWave.jpg)](Docs/Screenshots/GiantWave.jpg) |

## How to play

Tap **DEPLOY** to start. The first level is Sandstorm.

- Drag the **joystick** to move. You can keep shooting while moving.
- Tap **SWITCH** to change guns.
- Tap **PULSE** to throw a grenade. The timer shows when you can throw another one.

Clear all three waves to finish a level. After Sandstorm, tap **NEXT LEVEL** to play Checkpoint. If you run out of health, tap **RETRY** to try the same level again.

## Run in Unity

Use **Unity 6000.0.80f1**. Install Git before opening Unity Hub. Unity needs Git and an internet connection to download packages the first time you open the project.

1. Clone this repository or extract the source ZIP.
2. In Unity Hub, open the folder that contains `Assets`, `Packages`, and `ProjectSettings`.
3. Wait for Unity to finish importing the project.
4. Open [Loading.unity](Assets/_SDK/Template/Scenes/Loading.unity). This scene loads the game before showing the main menu.
5. Set the Game view to portrait (9:16) and press **Play**. You can drag the joystick with the mouse.

## Build an Android APK

In Unity Hub, install **Android Build Support** with **Android SDK & NDK Tools** and **OpenJDK** for this Unity version.

1. Exit Play mode. Open **File > Build Profiles** and switch to **Android**.
2. If `Builds/ZombieWar.apk` already exists, move or rename it first.
3. Select **Tools > ZombieWar > AndroidLocal**. This builds the Addressables content and creates the APK.
4. Look for `ZombieWar APK Succeeded errors=0` in the Console. The APK is in `Builds/ZombieWar.apk`.

## How the levels work

Both maps use the same [Gameplay scene](Assets/_SDK/Template/Scenes/Gameplay.unity). The player, camera, and UI stay the same. The game uses Addressables to load the selected map. Zombies use Unity's NavMesh to find a path to the player.

Each map has its own wave settings. To change how many zombies appear in a wave, open the [Sandstorm settings](Assets/_Game/Data/ZombieWar/Level/LevelWaveConfig_Level1.asset) or [Checkpoint settings](Assets/_Game/Data/ZombieWar/Level/LevelWaveConfig_Level2.asset) in the Inspector.

For example, the last wave on Checkpoint has 12 zombies in total, but only 3 can be alive at once. [WaveManager](Assets/_Game/Scripts/ZombieWar/Level/WaveManager.cs) spawns more as you defeat them.
