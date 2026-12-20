using ZombieWar.SDK;
using ZombieWar.SDK.Data;
using ZombieWar.SDK.UI;
using UnityEngine;
using UnityEngine.UI;
using ZombieWar.Level;

namespace ZombieWar.UI
{
    /// <summary>
    /// Menu Play button: sync LEVEL → Gameplay.
    /// First play uses level 1 from profile; after win/next, Play continues current LEVEL.
    /// </summary>
    public sealed class ZombieWarMenuPlayButton : MonoBehaviour
    {
        [SerializeField] private LevelMapCatalog catalog;
        [SerializeField] private Button playButton;
        [SerializeField] private Text label;
        [SerializeField] private bool consumeLife;
        [SerializeField] private bool forceStartLevel1OnFirstPlay;

        private void Awake()
        {
            if (playButton == null)
            {
                playButton = GetComponent<Button>();
            }

            if (label == null)
            {
                label = GetComponentInChildren<Text>(true);
            }
        }

        private void OnEnable()
        {
            if (playButton != null)
            {
                playButton.onClick.AddListener(OnPlayClicked);
            }

            if (UserProfileController.Instance != null)
            {
                UserProfileController.Instance.OnUserChanged.AddListener(OnUserChanged);
            }

            RefreshLabel();
        }

        private void OnDisable()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveListener(OnPlayClicked);
            }

            if (UserProfileController.Instance != null)
            {
                UserProfileController.Instance.OnUserChanged.RemoveListener(OnUserChanged);
            }
        }

        private void OnUserChanged(object _)
        {
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (label == null)
            {
                return;
            }

            int level = LevelMapBootstrap.ResolveSessionLevel(catalog);
            label.text = $"DEPLOY   /   {level:00}";
        }

        private void OnPlayClicked()
        {
            int level = LevelMapBootstrap.ResolveSessionLevel(catalog);
            if (forceStartLevel1OnFirstPlay && !PlayerPrefs.HasKey(HAS_PLAYED_KEY))
            {
                level = 1;
            }

            ApplyLevel(level);
            PlayerPrefs.SetInt(HAS_PLAYED_KEY, 1);
            PlayerPrefs.Save();

            if (consumeLife && UserProfileController.Instance != null)
            {
                UserProfileController.Instance.UseLife();
            }

            GameDataHelper.PlayType = "menu";

            if (UISceneController.Instance != null)
            {
                UISceneController.Instance.ChangeScene(SceneName.Gameplay);
                return;
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene(SceneName.Gameplay);
        }

        private static void ApplyLevel(int level)
        {
            level = Mathf.Max(1, level);
            UserProfileController profile = UserProfileController.Instance;
            if (profile != null)
            {
                profile.LEVEL = level;
            }

            LevelMapBootstrap.PersistSessionLevel(level);
        }

        private const string HAS_PLAYED_KEY = "ZW_HasPlayedFromMenu";
    }
}
