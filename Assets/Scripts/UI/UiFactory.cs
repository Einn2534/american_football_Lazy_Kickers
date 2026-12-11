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
        static Sprite bevel;
        static Sprite titleStadium;
        public static readonly Color Surface=new Color(.23f,.27f,.28f);
        public static readonly Color ButtonSurface=new Color(.50f,.57f,.59f);
        public static readonly Color SelectedSurface=new Color(1f,.78f,.24f);
        static Sprite Bevel
        {
            get
            {
                if(bevel!=null)return bevel;
                var texture=new Texture2D(12,12,TextureFormat.RGBA32,false){name="Original UI bevel",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                for(int y=0;y<12;y++)for(int x=0;x<12;x++)
                {
                    int edge=Mathf.Min(x,Mathf.Min(y,Mathf.Min(11-x,11-y)));
                    var tint=edge==0?new Color(.10f,.12f,.13f):edge<=2?(y>8||x<3?Color.white:new Color(.36f,.40f,.42f)):new Color(.73f,.77f,.78f);
                    texture.SetPixel(x,y,tint);
                }
                texture.Apply(false,true);bevel=Sprite.Create(texture,new Rect(0,0,12,12),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(4,4,4,4));
                bevel.name="Original silver frame";return bevel;
            }
        }
        public static void Select(UnityEngine.UI.Button button,bool selected)
        {
            button.GetComponent<UnityEngine.UI.Image>().color=selected?SelectedSurface:ButtonSurface;
            var label=button.GetComponentInChildren<TextMeshProUGUI>();if(label!=null)label.color=selected?new Color(.10f,.13f,.13f):Color.white;
        }
        readonly System.Collections.Generic.List<TextMeshProUGUI> labels=new System.Collections.Generic.List<TextMeshProUGUI>();
        readonly System.Collections.Generic.HashSet<TextMeshProUGUI> important=new System.Collections.Generic.HashSet<TextMeshProUGUI>();
        int scalePercent=100;
        public Transform Root { get; }
        public bool TouchLayout { get; }
        internal const string GameTitle = "芝まちタッチダウン";
        internal string VersionText(string build)=>TouchLayout ? "バージョン "+Application.version : Application.version+" / "+build;
        internal static void Place(Transform target, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        public const string TouchControls = "縦持ちでは試合の下でRBを1人ずつ増員できます。\n「チーム」を開いて選手・設備・リーグを切り替えます。一覧は上下にスワイプ。購入数は1・10・MAXから選べます。\n応援はボタンをタップ。メニューから一時停止・保存できます。";
        public RectTransform TitleArtwork(Transform parent, out RectTransform caption)
        {
            if(titleStadium==null)
            {
                var texture=Resources.Load<Texture2D>("Art/Field1");
                titleStadium=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
            }
            var art=Panel("TitleStadium",parent,Color.white,new Vector2(.025f,.17f),new Vector2(.57f,.72f));
            art.GetComponent<UnityEngine.UI.Image>().sprite=titleStadium;
            for(int i=0;i<4;i++)Icon(art,i,new Vector2(.08f+i*.22f,.28f),new Vector2(.25f+i*.22f,.64f));
            Label(art,"運ぶ ・ 道を開ける ・ 投げる ・ 受け取る",28,new Vector2(.03f,.05f),new Vector2(.97f,.24f));
            caption=Label(parent,"選手を集め、タッチダウンを重ねよう。",30,new Vector2(.025f,.08f),new Vector2(.57f,.16f)).rectTransform;
            return art;
        }
        public UiFactory() : this(Application.isMobilePlatform) {}
        public UiFactory(bool touchLayout)
        {
            TouchLayout = touchLayout;
            if(sharedFont==null)sharedFont=Resources.Load<TMP_FontAsset>("Fonts/UI-Japanese");
            font=sharedFont ?? throw new InvalidOperationException("日本語UIフォントがありません。");
            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scale.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            ConfigureScale(scale, 1);
            if(EventSystem.current==null)new GameObject("EventSystem", typeof(EventSystem), typeof(ForegroundInputModule));
            EventSystem.current.sendNavigationEvents=false;
            Navigation=go.AddComponent<UiNavigation>();
            Root = Canvas.transform;
            if (TouchLayout)
            {
                var safeArea = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
                safeArea.SetParent(Root, false);
                Place(safeArea, 0, 0, 1, 1);
                Navigation.SetSafeArea(safeArea);
                Root = safeArea;
                return;
            }
            var version=new GameObject("VersionOverlay",typeof(RectTransform),typeof(Canvas));
            var versionRect=version.GetComponent<RectTransform>();versionRect.SetParent(Root,false);
            versionRect.anchorMin=Vector2.zero;versionRect.anchorMax=Vector2.one;versionRect.offsetMin=versionRect.offsetMax=Vector2.zero;
            var versionCanvas=version.GetComponent<Canvas>();versionCanvas.overrideSorting=true;versionCanvas.sortingOrder=50;
            var tag=Panel("VersionTag",versionRect,new Color(.06f,.09f,.07f,.75f),new Vector2(.81f,0),new Vector2(1,.07f));
            Label(tag,"1.0.0 / "+LazyKickers.Core.GameConfig.Load().buildNumber,27,Vector2.zero,Vector2.one);
        }
        public void ApplyScale(int percent)
        {
            float factor=percent/100f;
            ConfigureScale(Canvas.GetComponent<UnityEngine.UI.CanvasScaler>(), factor);
            scalePercent=percent;foreach(var text in labels)UpdateTextFloor(text);
        }
        void ConfigureScale(UnityEngine.UI.CanvasScaler scaler, float factor)
        {
            if (TouchLayout)
            {
                // Use the shorter side so both phone orientations keep similar text and control sizes.
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
                scaler.referenceResolution = new Vector2(720, 720) / factor;
            }
            else
            {
                scaler.referenceResolution = new Vector2(1920, 1080) / factor;
                scaler.matchWidthOrHeight = .5f;
            }
        }
        void UpdateTextFloor(TextMeshProUGUI text)
        {
            if (TouchLayout)
            {
                text.fontSizeMin = Mathf.Min(text.fontSizeMax, important.Contains(text) ? 24 : 20);
                return;
            }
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
        public RectTransform ScrollContent(string name,Transform parent,Vector2 min,Vector2 max,bool grid=false)
        {
            var root=Panel(name,parent,Color.clear,min,max);var scroll=root.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            var viewport=Panel("Viewport",root,new Color(.13f,.17f,.17f),Vector2.zero,new Vector2(.98f,1));
            viewport.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var go=new GameObject("Content",typeof(RectTransform),typeof(UnityEngine.UI.ContentSizeFitter));
            var content=go.GetComponent<RectTransform>();content.SetParent(viewport,false);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            if(grid)
            {
                var layout=go.AddComponent<UnityEngine.UI.GridLayoutGroup>();layout.padding=new RectOffset(8,8,8,8);layout.spacing=new Vector2(8,8);
                layout.constraint=UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;layout.constraintCount=4;
            }
            else
            {
                var layout=go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();layout.padding=new RectOffset(10,10,10,10);layout.spacing=10;
                layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
            }
            var fitter=go.GetComponent<UnityEngine.UI.ContentSizeFitter>();fitter.horizontalFit=UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;fitter.verticalFit=UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.content=content;scroll.viewport=viewport;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;scroll.inertia=TouchLayout;scroll.scrollSensitivity=45;
            if (TouchLayout)
            {
                viewport.anchorMax = Vector2.one;
                return content;
            }
            var barRect=Panel("Scrollbar",root,new Color(.12f,.16f,.17f),new Vector2(.983f,0),Vector2.one);
            var bar=barRect.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();bar.direction=UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            var handle=Panel("Handle",barRect,ButtonSurface,Vector2.zero,Vector2.one);handle.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            bar.targetGraphic=handle.GetComponent<UnityEngine.UI.Image>();bar.handleRect=handle;bar.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            barRect.gameObject.AddComponent<UiFocusOutline>().Initialize();scroll.verticalScrollbar=bar;
            return content;
        }
        public RectTransform FlowCard(string name,Transform content,float height)
        {
            var card=Panel(name,content,Surface,Vector2.zero,Vector2.one);
            card.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight=height;return card;
        }
        public UnityEngine.UI.Slider VolumeSlider(Transform parent,string name,float value,Action<float> changed)
        {
            var root=Panel(name,parent,new Color(.12f,.21f,.29f),new Vector2(.06f,.15f),new Vector2(.94f,.43f));
            root.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var fill=Panel("Fill",root,new Color(.23f,.68f,.75f),Vector2.zero,Vector2.one);
            var handleArea=Panel("HandleArea",root,Color.clear,new Vector2(.02f,0),new Vector2(.98f,1));
            var handle=Panel("Handle",handleArea,new Color(1,.81f,.35f),Vector2.zero,new Vector2(0,1));handle.sizeDelta=new Vector2(TouchLayout ? 48 : 28,0);
            handle.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var slider=root.gameObject.AddComponent<UnityEngine.UI.Slider>();slider.fillRect=fill;slider.handleRect=handle;
            slider.targetGraphic=handle.GetComponent<UnityEngine.UI.Image>();slider.minValue=0;slider.maxValue=1;slider.SetValueWithoutNotify(value);
            slider.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};if(!TouchLayout)root.gameObject.AddComponent<UiFocusOutline>().Initialize();
            slider.onValueChanged.AddListener(v=>changed(v));return slider;
        }
        public RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = obj.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false;
            if(color.a>.8f && color!=Color.white)
            {
                if(name=="Background")image.color=new Color(.10f,.16f,.13f);
                else
                {
                    if(name.EndsWith("Panel",StringComparison.Ordinal)||name=="TitleInformation"||name=="NewGameConfirmation")image.color=Surface;
                    image.sprite=Bevel;image.type=UnityEngine.UI.Image.Type.Sliced;
                }
            }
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
            text.margin=new Vector4(8,4,8,4);
            return text;
        }
        public UnityEngine.UI.Button Button(Transform parent, string name, string value, Vector2 min, Vector2 max, Action action)
        {
            var rect = Panel(name, parent, ButtonSurface, min, max);
            var image = rect.GetComponent<UnityEngine.UI.Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
            button.navigation=new UnityEngine.UI.Navigation {mode=UnityEngine.UI.Navigation.Mode.None};
            var colors=button.colors;colors.highlightedColor=new Color(1,.94f,.72f);colors.selectedColor=new Color(1,.94f,.72f);colors.pressedColor=new Color(.70f,.76f,.68f);colors.disabledColor=new Color(.54f,.58f,.58f,.85f);button.colors=colors;
            rect.gameObject.AddComponent<UiFocusOutline>().Initialize();
            button.onClick.AddListener(() => {GameAudio.Current?.Play(GameSound.Button);action();});Label(rect,value,30,Vector2.zero,Vector2.one);
            if(value=="戻る")ButtonIcon(button,13);return button;
        }
        internal static void StylePhoneButton(UnityEngine.UI.Button button, bool primary)
        {
            PhoneArt.Apply(button.image, primary ? PhoneSprite.PrimaryButton : PhoneSprite.SecondaryButton);
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.color = primary ? new Color32(38,29,15,255) : new Color32(237,245,255,255);
            label.fontStyle |= FontStyles.Bold;
        }

        internal void StylePhoneDialog(GameObject panel, UnityEngine.UI.Button primary = null)
        {
            PhoneArt.Apply(panel.GetComponent<UnityEngine.UI.Image>(), PhoneSprite.ScorePanel);
            foreach (var card in panel.GetComponentsInChildren<UnityEngine.UI.LayoutElement>(true))
                if (card.TryGetComponent(out UnityEngine.UI.Image face)) PhoneArt.Apply(face, PhoneSprite.CardPanel);
            foreach (var scroll in panel.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true))
            {
                var viewport = scroll.viewport.GetComponent<UnityEngine.UI.Image>();
                viewport.sprite = null;
                viewport.color = new Color32(14,30,48,255);
            }
            foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                StylePhoneButton(button, button == primary);
        }

        public void Dispose()
        {
            // The single Resources font and its atlas are shared for the app lifetime.
        }
    }
}
