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
        static TMP_FontAsset sharedFont;
        static Sprite[] icons;
        readonly System.Collections.Generic.List<TextMeshProUGUI> labels=new System.Collections.Generic.List<TextMeshProUGUI>();
        readonly System.Collections.Generic.HashSet<TextMeshProUGUI> important=new System.Collections.Generic.HashSet<TextMeshProUGUI>();
        int scalePercent=100;
        public Transform Root => Canvas.transform;
        public UiFactory()
        {
            if(sharedFont==null)sharedFont=Resources.Load<TMP_FontAsset>("Fonts/UI-Japanese");
            font=sharedFont ?? throw new InvalidOperationException("日本語UIフォントがありません。");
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
            scalePercent=percent;foreach(var text in labels)UpdateTextFloor(text);
        }
        void UpdateTextFloor(TextMeshProUGUI text)
        {
            float physical=Mathf.Sqrt(Screen.width/1920f*Screen.height/1080f)*scalePercent/100f;
            text.fontSizeMin=Mathf.Min(text.fontSizeMax,(important.Contains(text)?22:18)/Mathf.Max(.1f,physical));
        }
        public void Important(TextMeshProUGUI text){important.Add(text);UpdateTextFloor(text);}
        public UnityEngine.UI.Image Icon(Transform parent,int index,Vector2 min,Vector2 max)
        {
            if(icons==null){icons=Resources.LoadAll<Sprite>("Art/Icons");Array.Sort(icons,(a,b)=>string.CompareOrdinal(a.name,b.name));}
            var rect=Panel("Icon"+index,parent,Color.white,min,max);var image=rect.GetComponent<UnityEngine.UI.Image>();
            image.sprite=icons[index];image.preserveAspect=true;return image;
        }
        public void ButtonIcon(UnityEngine.UI.Button button,int index)
        {
            Icon(button.transform,index,new Vector2(.03f,.15f),new Vector2(.16f,.85f));
            var text=button.GetComponentInChildren<TextMeshProUGUI>();text.rectTransform.anchorMin=new Vector2(.18f,0);
        }
        public RectTransform ScrollContent(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var root=Panel(name,parent,Color.clear,min,max);var scroll=root.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            var viewport=Panel("Viewport",root,new Color(.04f,.08f,.13f),Vector2.zero,new Vector2(.95f,1));
            viewport.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic=true;
            var go=new GameObject("Content",typeof(RectTransform),typeof(UnityEngine.UI.VerticalLayoutGroup),typeof(UnityEngine.UI.ContentSizeFitter));
            var content=go.GetComponent<RectTransform>();content.SetParent(viewport,false);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            var layout=go.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();layout.padding=new RectOffset(10,10,10,10);layout.spacing=10;
            layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
            var fitter=go.GetComponent<UnityEngine.UI.ContentSizeFitter>();fitter.horizontalFit=UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;fitter.verticalFit=UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.content=content;scroll.viewport=viewport;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;scroll.inertia=false;scroll.scrollSensitivity=45;
            var barRect=Panel("Scrollbar",root,new Color(.08f,.15f,.22f),new Vector2(.955f,0),Vector2.one);
            var bar=barRect.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();bar.direction=UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            var handle=Panel("Handle",barRect,new Color(.36f,.66f,.77f),Vector2.zero,Vector2.one);handle.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            bar.targetGraphic=handle.GetComponent<UnityEngine.UI.Image>();bar.handleRect=handle;bar.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            barRect.gameObject.AddComponent<UiFocusOutline>().Initialize();scroll.verticalScrollbar=bar;
            return content;
        }
        public RectTransform FlowCard(string name,Transform content,float height)
        {
            var card=Panel(name,content,new Color(.055f,.11f,.17f),Vector2.zero,Vector2.one);
            card.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight=height;return card;
        }
        public UnityEngine.UI.Slider VolumeSlider(Transform parent,string name,float value,Action<float> changed)
        {
            var root=Panel(name,parent,new Color(.12f,.21f,.29f),new Vector2(.06f,.15f),new Vector2(.94f,.43f));
            root.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var fill=Panel("Fill",root,new Color(.23f,.68f,.75f),Vector2.zero,Vector2.one);
            var handleArea=Panel("HandleArea",root,Color.clear,new Vector2(.02f,0),new Vector2(.98f,1));
            var handle=Panel("Handle",handleArea,new Color(1,.81f,.35f),Vector2.zero,new Vector2(0,1));handle.sizeDelta=new Vector2(28,0);
            handle.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var slider=root.gameObject.AddComponent<UnityEngine.UI.Slider>();slider.fillRect=fill;slider.handleRect=handle;
            slider.targetGraphic=handle.GetComponent<UnityEngine.UI.Image>();slider.minValue=0;slider.maxValue=1;slider.SetValueWithoutNotify(value);
            slider.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};root.gameObject.AddComponent<UiFocusOutline>().Initialize();
            slider.onValueChanged.AddListener(v=>changed(v));return slider;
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
            text.enableAutoSizing=true;text.fontSizeMax=size;labels.Add(text);UpdateTextFloor(text);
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
            button.onClick.AddListener(() => {GameAudio.Current?.Play(GameSound.Button);action();});Label(rect,value,30,Vector2.zero,Vector2.one);
            if(value=="戻る")ButtonIcon(button,13);return button;
        }
        public void Dispose()
        {
            // The single Resources font and its atlas are shared for the app lifetime.
        }
    }
}
