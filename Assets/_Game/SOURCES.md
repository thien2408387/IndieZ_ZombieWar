# ZombieWar assets

Paths below are relative to Assets/_Game. CreatedAt 2026-12-16. Version 1. Tool OpenAI Codex, Unity 6000.0.80f1. Review owner Unknown. License and attribution requirements Unknown. No image references.

| AssetId | RuntimePath | SourcePath / Source | Origin | Creator | Changes |
| --- | --- | --- | --- | --- | --- |
| Checkpoint | Prefabs/ZombieWar/Levels/Checkpoint.prefab | Assets/ithappy/Military_Free and Assets/SimplePoly City - Low Poly Assets | Mixed | ithappy, SimplePoly City, Codex | Urban checkpoint layout, traffic markings, obstacle volumes |
| CheckpointNav | Prefabs/ZombieWar/Levels/NavMesh-Checkpoint.asset | Checkpoint.prefab | Mixed | Unity AI Navigation | Baked from collision geometry |
| CheckpointPalette | Art/Materials/Checkpoint{Amber,Asphalt,Concrete,Ivory}.mat | URP Lit | AI | Codex | Flat street colours |
| ImpactTick | Art/Audio/ImpactTick.wav | Procedural synthesis | AI | Codex | 1050 Hz descending tone plus noise, 65 ms, seed 14 |
| DamagePulse | Art/Audio/DamagePulse.wav | Procedural synthesis | AI | Codex | 175 Hz descending tone plus noise, 210 ms, seed 14 |

Prompt summary — preserve player and zombie assets, add hit and damage feedback and give Level 2 a military setting distinct from Sandstorm. No random seed for layout.

## Soldier reactions

User-provided FBX files, received 2026-12-16. Origin ThirdParty. Take mixamo.com. Creator, upstream version and license Unknown. Original FBX bytes preserved. Unity Humanoid import, no looping, root motion baked into pose.

- PlayerHitReaction — Art/Animations/Player/PlayerHitReaction.fbx from Downloads/Ch15_nonPBR@Hit Reaction.fbx.
- PlayerFallBackDeath — Art/Animations/Player/PlayerFallBackDeath.fbx from Downloads/Ch15_nonPBR@Falling Back Death.fbx.
- PlayerCombat — Art/AnimationControllers/PlayerCombat.controller derived from Survivalist StarterAssetsThirdPerson.controller. Added upper-body Hit and full-body Die transitions with Unity Editor and Codex. Review owner Unknown.
- PlayerCombatUpper — Art/PlayerCombatUpper.mask derived from Art/PlayerUpperBodyMask.mask, with root excluded to keep locomotion on the base layer.
