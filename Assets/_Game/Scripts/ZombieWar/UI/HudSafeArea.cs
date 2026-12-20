using UnityEngine;

namespace ZombieWar.UI
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudSafeArea : MonoBehaviour
    {
        private RectTransform panel;
        private Rect previousArea;
        private Vector2Int previousSize;

        private void OnEnable()
        {
            panel = (RectTransform)transform;
            previousSize = default;
            Update();
        }

        private void Update()
        {
            Rect area = Screen.safeArea;
            Vector2Int size = new Vector2Int(Screen.width, Screen.height);
            if (size.x <= 0 || size.y <= 0 || area.width <= 0 || area.height <= 0 ||
                (previousArea == area && previousSize == size))
            {
                return;
            }

            previousArea = area;
            previousSize = size;
            panel.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            panel.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
        }
    }
}
