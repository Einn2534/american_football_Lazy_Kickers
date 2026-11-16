using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class UiFactory : IDisposable
    {
        public readonly Canvas Canvas;
        public readonly UiNavigation Navigation;
        readonly TMP_FontAsset font;
        public Transform Root => Canvas.transform;
        public UiFactory()
        {
            var source = Resources.Load<Font>("Fonts/NotoSansCJKjp-Regular");
            font = TMP_FontAsset.CreateFontAsset(source, 42, 5, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            font.name = "NotoSansCJK-JP-Runtime";
            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scale.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080); scale.matchWidthOrHeight = .5f;
            if(EventSystem.current==null)new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            EventSystem.current.sendNavigationEvents=false;
            Navigation=go.AddComponent<UiNavigation>();
        }
        public void ApplyScale(int percent)
        {
            float factor=percent/100f;
            Canvas.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution=new Vector2(1920/factor,1080/factor);
        }
        public RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = obj.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false;
            return rect;
        }
        public TextMeshProUGUI Label(Transform parent, string value, int size, Vector2 min, Vector2 max)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = obj.GetComponent<TextMeshProUGUI>(); text.font = font; text.text = value;
            text.fontSize = size; text.alignment = TextAlignmentOptions.Center; text.color = Color.white; text.raycastTarget = false;
            return text;
        }
        public UnityEngine.UI.Button Button(Transform parent, string name, string value, Vector2 min, Vector2 max, Action action)
        {
            var rect = Panel(name, parent, new Color(.09f,.40f,.50f), min, max);
            var image = rect.GetComponent<UnityEngine.UI.Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
            button.navigation=new UnityEngine.UI.Navigation {mode=UnityEngine.UI.Navigation.Mode.None};
            var colors=button.colors;colors.highlightedColor=new Color(.65f,.9f,1);colors.selectedColor=new Color(.65f,.9f,1);colors.disabledColor=new Color(.56f,.64f,.7f,.7f);button.colors=colors;
            rect.gameObject.AddComponent<UiFocusOutline>().Initialize();
            button.onClick.AddListener(() => action());Label(rect,value,30,Vector2.zero,Vector2.one);return button;
        }
        public void Dispose()
        {
            if (font == null) return;
            foreach (var texture in font.atlasTextures) if (texture != null) UnityEngine.Object.Destroy(texture);
            if (font.material != null) UnityEngine.Object.Destroy(font.material);
            UnityEngine.Object.Destroy(font);
        }
    }
}
