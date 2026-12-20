using DG.Tweening;
using ZombieWar.SDK;
using ZombieWar.CameraSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZombieWar.Bomb;
using ZombieWar.Core;
using ZombieWar.Level;
using ZombieWar.Player;
using ZombieWar.Weapon;

namespace ZombieWar.UI
{
    public sealed class ZombieWarHud : MonoBehaviour
    {
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private BombThrower bombThrower;
        [SerializeField] private ZombieWarGameFlow gameFlow;

        [SerializeField] private Image healthFill;
        [SerializeField] private Image timerFill;
        [SerializeField] private Image weaponIcon;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private Button switchWeaponButton;
        [SerializeField] private Button bombButton;
        [SerializeField] private Text bombLabel;
        private int displayedCooldown = -1;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private GameObject losePanel;

        [SerializeField] private GameObject switchWeaponVfxPrefab;
        [SerializeField] private Transform switchWeaponVfxPoint;
        [SerializeField] private float switchWeaponVfxLifeTime = 1.5f;

        [SerializeField] private WaveManager waveManager;
        [SerializeField] private Text healthLabel;
        [SerializeField] private Text killLabel;
        [SerializeField] private Text elapsedLabel;

        [SerializeField] private Image damageTint;
        [SerializeField] private GameCameraController cameraController;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip damageClip;
        private float nextHitTime;
        private const float HIT_INTERVAL = 0.1f;

        private void OnEnemyHit()
        {
            RefreshKillCount();
            if (Time.time < nextHitTime)
            {
                return;
            }

            nextHitTime = Time.time + HIT_INTERVAL;
            if (killLabel != null)
            {
                killLabel.DOKill();
                killLabel.color = Color.white;
                killLabel.DOColor(new Color32(255, 184, 53, 255), HIT_INTERVAL).SetLink(gameObject);
            }
            if (hitClip != null && AudioController.Instance != null)
            {
                AudioController.Instance.PlaySound(hitClip, 0.15f);
            }
        }

        private void OnDamaged()
        {
            cameraController?.ShakeOnDamage();
            if (damageTint != null)
            {
                damageTint.DOKill();
                damageTint.color = new Color(1f, 0.08f, 0.03f, 0.22f);
                damageTint.DOFade(0f, 0.28f).SetUpdate(true).SetLink(gameObject);
            }
            if (damageClip != null && AudioController.Instance != null)
            {
                AudioController.Instance.PlaySound(damageClip, 0.45f);
            }
        }

        private int displayedSeconds = -1;
        private int displayedKills = -1;

        private void Start()
        {
            if (playerHealth != null)
            {
                UpdateHealth(playerHealth.NormalizedHealth);
            }
            RefreshStats();
        }

        private void RefreshStats()
        {
            if (waveManager == null)
            {
                return;
            }

            int seconds = Mathf.FloorToInt(gameFlow != null ? gameFlow.SurvivalSeconds : waveManager.ElapsedTime);
            if (elapsedLabel != null && displayedSeconds != seconds)
            {
                displayedSeconds = seconds;
                elapsedLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }

            RefreshKillCount();
        }

        private void RefreshKillCount()
        {
            if (killLabel != null && displayedKills != waveManager.KillCount)
            {
                displayedKills = waveManager.KillCount;
                killLabel.text = $"KILLS {displayedKills}";
            }
        }

        private void Awake()
        {
            if (winPanel != null)
            {
                winPanel.SetActive(false);
            }

            if (losePanel != null)
            {
                losePanel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.HealthNormalizedChanged += UpdateHealth;
                playerHealth.Damaged += OnDamaged;
            }

            if (waveManager != null)
            {
                waveManager.EnemyHit += OnEnemyHit;
            }

            if (weaponController != null)
            {
                weaponController.WeaponChanged += UpdateWeapon;
            }

            if (gameFlow != null)
            {
                gameFlow.TimeNormalizedChanged += UpdateTimer;
                gameFlow.Won += ShowWin;
                gameFlow.Lost += ShowLose;
            }

            if (switchWeaponButton != null)
            {
                switchWeaponButton.onClick.AddListener(OnSwitchWeaponClicked);
            }

            if (bombButton != null)
            {
                bombButton.onClick.AddListener(OnBombClicked);
            }
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.HealthNormalizedChanged -= UpdateHealth;
                playerHealth.Damaged -= OnDamaged;
            }

            if (waveManager != null)
            {
                waveManager.EnemyHit -= OnEnemyHit;
            }

            if (weaponController != null)
            {
                weaponController.WeaponChanged -= UpdateWeapon;
            }

            if (gameFlow != null)
            {
                gameFlow.TimeNormalizedChanged -= UpdateTimer;
                gameFlow.Won -= ShowWin;
                gameFlow.Lost -= ShowLose;
            }

            if (switchWeaponButton != null)
            {
                switchWeaponButton.onClick.RemoveListener(OnSwitchWeaponClicked);
            }

            if (bombButton != null)
            {
                bombButton.onClick.RemoveListener(OnBombClicked);
            }
        }

        private void UpdateHealth(float normalized)
        {
            if (healthFill != null)
            {
                healthFill.fillAmount = normalized;
                healthFill.color = normalized <= 0.25f ? new Color32(255, 95, 75, 255) : new Color32(92, 243, 218, 255);
            }

            if (healthLabel != null)
            {
                healthLabel.text = $"HP {Mathf.CeilToInt(normalized * 100f)}%";
            }
        }

        private void UpdateTimer(float normalized)
        {
            RefreshBomb();
            RefreshStats();
            if (timerFill != null)
            {
                timerFill.fillAmount = normalized;
            }
        }

        private void UpdateWeapon(GunData gunData, int _)
        {
            if (gunData == null)
            {
                return;
            }

            if (weaponIcon != null)
            {
                weaponIcon.sprite = gunData.Icon;
            }

            if (weaponNameText != null)
            {
                weaponNameText.text = gunData.DisplayName;
            }
        }

        private void OnSwitchWeaponClicked()
        {
            if (weaponController != null)
            {
                weaponController.SwitchNext();
            }
            else
            {
                playerCombat?.SwitchWeapon();
            }

            PlaySwitchWeaponVfx();
        }

        private void PlaySwitchWeaponVfx()
        {
            if (switchWeaponVfxPrefab == null)
            {
                return;
            }

            Transform anchor = switchWeaponVfxPoint != null ? switchWeaponVfxPoint : transform;
            PooledVfx.Spawn(
                switchWeaponVfxPrefab,
                anchor.position,
                anchor.rotation,
                switchWeaponVfxLifeTime);
        }

        private void OnBombClicked()
        {
            if (bombThrower != null && bombThrower.TryThrow())
            {
                RefreshBomb();
            }
        }

        private void RefreshBomb()
        {
            if (bombThrower == null || bombButton == null || bombLabel == null)
            {
                return;
            }
            int remaining = bombThrower.SecondsRemaining;
            if (remaining == displayedCooldown)
            {
                return;
            }
            displayedCooldown = remaining;
            bombButton.interactable = remaining == 0;
            bombLabel.text = remaining == 0 ? "PULSE" : $"{remaining}s";
        }

        private void ShowWin()
        {
            RefreshStats();
            if (winPanel != null)
            {
                winPanel.SetActive(true);
            }
        }

        private void ShowLose()
        {
            if (losePanel != null)
            {
                losePanel.SetActive(true);
            }
        }
    }
}
