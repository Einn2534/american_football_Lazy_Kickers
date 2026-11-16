using System;
using LazyKickers.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

namespace LazyKickers.UI
{
    public sealed class Bootstrap : MonoBehaviour
    {
        static GameConfig config;
        TMP_FontAsset font;
        Canvas canvas;

        void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            config = GameConfig.Load();
            Debug.Log("BOOT_OK content=" + config.contentVersion + " editor=" + Application.unityVersion);
            if (SceneManager.GetActiveScene().name == "Bootstrap") { SceneManager.LoadScene("Title"); return; }
            BuildTitle();
        }
        void BuildTitle()
        {
            var source = Resources.Load<Font>("Fonts/NotoSansCJKjp-Regular");
            font = TMP_FontAsset.CreateFontAsset(source, 42, 5, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            font.name = "NotoSansCJK-JP-Runtime";
            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scale.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080);
            scale.matchWidthOrHeight = .5f;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var bg = Panel("Background", go.transform, new Color(.035f,.065f,.10f), Vector2.zero, Vector2.one);
            Label(bg, "アメフト放置ゲーム", 64, new Vector2(.1f,.64f), new Vector2(.9f,.79f));
            Label(bg, "1.0.0 / M0 基盤検証ビルド", 30, new Vector2(.1f,.54f), new Vector2(.9f,.62f));
            Label(bg, "仕様1.0の制作中です。完成版ではありません。", 26, new Vector2(.1f,.44f), new Vector2(.9f,.52f));
            var buttonRect = Panel("Quit", bg, new Color(.09f,.40f,.50f), new Vector2(.35f,.24f), new Vector2(.65f,.34f));
            var button = buttonRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = buttonRect.GetComponent<UnityEngine.UI.Image>();
            button.onClick.AddListener(Application.Quit);
            Label(buttonRect, "終了", 32, Vector2.zero, Vector2.one);
            EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
        RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            obj.GetComponent<UnityEngine.UI.Image>().color = color;
            return rect;
        }
        TextMeshProUGUI Label(Transform parent, string value, int size, Vector2 min, Vector2 max)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = obj.GetComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = size; text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white; text.raycastTarget = false;
            return text;
        }
        void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
