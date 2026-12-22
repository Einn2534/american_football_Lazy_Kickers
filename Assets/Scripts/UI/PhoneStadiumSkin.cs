using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.UI
{
    public sealed partial class GamePresentation
    {
        static readonly Color StadiumNavy=new Color32(8,21,34,255);
        static readonly Color StadiumMint=new Color32(112,238,183,255);
        static readonly Color StadiumIvory=new Color32(250,249,237,255);
        static readonly Color StadiumGold=new Color32(255,212,107,255);
        static readonly Color StadiumMuted=new Color32(181,205,218,255);
        static readonly Color[] RoleAccents={
            new Color32(79,187,255,255),new Color32(252,185,65,255),
            new Color32(87,227,169,255),new Color32(205,157,253,255)
        };
        readonly List<Action<bool>> stadiumStyles=new List<Action<bool>>();
        readonly List<GameObject> stadiumDecor=new List<GameObject>();
        readonly GameObject[] unlockTrophies=new GameObject[4];
        TextMeshProUGUI tdGoalText, incomeGoalText;
        RectTransform incomeProgressFill;
        int styledTab=-1,styledQuantity=-1;

        void BuildPhoneStadiumSkin(RectTransform background)
        {
            var board=(RectTransform)header.transform.parent;
            BindFace(background,null,StadiumNavy);
            BindFace(board,PhoneSprite.ScorePanel,Color.white);
            BindFace(scoreCoin,PhoneSprite.Coin,Color.white);
            BindType(header,StadiumGold,TextAlignmentOptions.MidlineLeft,48,FontStyles.Bold);
            BindType(metrics,StadiumMuted,TextAlignmentOptions.MidlineRight,25,FontStyles.Normal);
            BindType(stageInfo,StadiumIvory,TextAlignmentOptions.MidlineLeft,32,FontStyles.Bold);
            BindType(saveStatus,StadiumMuted,TextAlignmentOptions.MidlineRight,23,FontStyles.Normal);
            tdGoalText=NewBoardLabel(board,.046f,.475f);
            incomeGoalText=NewBoardLabel(board,.518f,.95f);
            tdGoalText.color=StadiumMint;
            incomeGoalText.color=StadiumGold;
            tdGoalText.fontStyle=incomeGoalText.fontStyle=FontStyles.Bold;
            var secondTrack=Decor("IncomeGoalTrack",background,.518f,.835f,.944f,.846f);
            secondTrack.SetSiblingIndex(leagueProgressTrack.GetSiblingIndex()+1);
            incomeProgressFill=ui.Panel("IncomeGoalFill",secondTrack,Color.white,Vector2.zero,Vector2.one);
            BindFace(leagueProgressTrack,PhoneSprite.GaugeTrack,Color.white);
            BindFace(leagueProgressFill,PhoneSprite.GaugeFill,StadiumMint);
            BindFace(secondTrack,PhoneSprite.GaugeTrack,Color.white);
            BindFace(incomeProgressFill,PhoneSprite.GaugeFill,StadiumGold);

            // The whole lower rail sits behind the controls and below all modal panels.
            var rail=Decor("ActionRail",background,.008f,.001f,.992f,.246f);
            rail.SetAsFirstSibling();
            BindFace(rail,PhoneSprite.CardPanel,Color.white);
            BindButton(quickHire,PhoneSprite.PrimaryButton,StadiumNavy);
            var pricePlate=Decor("PricePlate",quickHire.transform,.54f,.145f,.956f,.855f);
            pricePlate.SetAsFirstSibling();
            BindFace(pricePlate,PhoneSprite.SecondaryButton,Color.white);
            var priceCoin=Decor("PurchaseCoin",quickHire.transform,.56f,.29f,.627f,.71f);
            BindFace(priceCoin,PhoneSprite.Coin,Color.white);
            UiFactory.Place(quickHire.transform.Find("Icon0"),.044f,.18f,.175f,.82f);
            UiFactory.Place(quickHireText.transform,.629f,.22f,.93f,.78f);
            quickHireText.textWrappingMode=TextWrappingModes.NoWrap;
            actionLabels.Add(quickHireText);
            BindType(quickHireText,StadiumGold,TextAlignmentOptions.Right,35,FontStyles.Bold);
            quickHireTitle=ui.Label(quickHire.transform,"走者を増員",36,new Vector2(.17f,.08f),new Vector2(.535f,.92f));
            var hireTitle=quickHireTitle;
            hireTitle.color=StadiumNavy;hireTitle.fontStyle=FontStyles.Bold;hireTitle.alignment=TextAlignmentOptions.MidlineLeft;
            hireTitle.margin=Vector4.zero;
            hireTitle.textWrappingMode=TextWrappingModes.NoWrap;
            actionLabels.Add(hireTitle);

            BindNav(openTeamShop,PhoneSprite.Team);
            BindNav(cheerButton,PhoneSprite.Cheer,"Icon11");
            BindNav(pauseButton,PhoneSprite.Menu);
            BindButton(boostButton,PhoneSprite.SecondaryButton,StadiumIvory);
            BindActionText(boostButton,.075f,.925f);
            BindActionText(tacticButton,.035f,.965f);
            BindFace(guidancePanel.transform,PhoneSprite.CardPanel,Color.white);
            BindButton(guidanceAction,PhoneSprite.SecondaryButton,StadiumIvory);
            BindButton(guidanceClose,PhoneSprite.SecondaryButton,StadiumIvory);
            BindType(guidanceText,StadiumIvory,TextAlignmentOptions.MidlineLeft,27,FontStyles.Normal);

            BindFace(phoneShopSheet,PhoneSprite.ScorePanel,Color.white);
            BindButton(closeTeamShop,PhoneSprite.SecondaryButton,StadiumMuted);
            // Existing shop buttons keep their listeners and raycast targets.
            foreach (var button in phoneLandscapeShop.GetComponentsInChildren<Button>(true))
                BindButton(button,PhoneSprite.SecondaryButton,StadiumIvory);
            foreach (var content in new[]{teamContent,equipmentContent,leagueContent})
            {
                BindFace(content.parent,null,new Color32(10,25,40,255));
                foreach (Transform row in content) BindFace(row,PhoneSprite.CardPanel,Color.white);
            }
            BindFace(roleDetailRoot.transform,PhoneSprite.CardPanel,Color.white);
            BindFace(roleDetailScroll.GetComponent<ScrollRect>().viewport,null,StadiumNavy);
            BindFace(roleDetailText.transform.parent,PhoneSprite.CardPanel,Color.white);
            for (int i=0;i<phoneRoleInfo.Length;i++)
            {
                var row=(RectTransform)roleLabels[i].transform.parent;
                var stripe=Decor("RoleColor",row,.012f,.13f,.024f,.87f);
                BindFace(stripe,null,RoleAccents[i]);
                var info=phoneRoleInfo[i];
                BindFace(info.transform.parent,null,Color.clear);
                BindType(info,StadiumIvory,TextAlignmentOptions.MidlineLeft,27,FontStyles.Normal);
                BindType(roleUnlockHint[i],StadiumMuted,TextAlignmentOptions.MidlineLeft,25,FontStyles.Normal);
                var lockIcon=ui.Icon(row,8,new Vector2(.463f,.31f),new Vector2(.518f,.69f));
                lockIcon.name="UnlockLeagueIcon";
                unlockTrophies[i]=lockIcon.gameObject;
                unlockTrophies[i].SetActive(false);
                UiFactory.Place(roleUnlockHint[i].transform,.54f,.05f,.982f,.95f);
                BindFace(row.Find("Upgrade"+i),PhoneSprite.SecondaryButton,new Color(.72f,1,.84f));
                var upgrade=row.Find("Upgrade"+i).GetComponentInChildren<TextMeshProUGUI>(true);
                BindRosterPrice(upgrade, StadiumMint);
                var hire=row.Find("Hire"+i).GetComponentInChildren<TextMeshProUGUI>(true);
                BindRosterPrice(hire, StadiumIvory);
            }
            foreach (var go in stadiumDecor) go.SetActive(false);
        }

        void BindRosterPrice(TextMeshProUGUI label, Color ink)
        {
            BindType(label, ink, TextAlignmentOptions.Center, 28, FontStyles.Bold);
            var wrapping = label.textWrappingMode;
            float minSize = label.fontSizeMin;
            stadiumStyles.Add(portrait =>
            {
                label.textWrappingMode = portrait ? TextWrappingModes.NoWrap : wrapping;
                if (portrait) label.margin = new Vector4(5, 5, 5, 9);
                else label.fontSizeMin = minSize;
            });
        }

        TextMeshProUGUI NewBoardLabel(Transform board,float left,float right)
        {
            var label=ui.Label(board,"",26,new Vector2(left,.135f),new Vector2(right,.372f));
            label.color=StadiumIvory;
            label.margin=Vector4.zero;
            label.alignment=TextAlignmentOptions.MidlineLeft;
            stadiumDecor.Add(label.gameObject);
            return label;
        }

        RectTransform Decor(string name,Transform parent,float left,float bottom,float right,float top)
        {
            var rect=ui.Panel(name,parent,Color.white,new Vector2(left,bottom),new Vector2(right,top));
            stadiumDecor.Add(rect.gameObject);
            return rect;
        }

        void BindNav(Button button, PhoneSprite icon, string existingIcon=null)
        {
            BindButton(button,PhoneSprite.SecondaryButton,StadiumIvory);
            var rect=existingIcon==null ? Decor(icon+"Icon",button.transform,.083f,.25f,.29f,.75f) :
                (RectTransform)button.transform.Find(existingIcon);
            BindFace(rect,icon,Color.white);
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            BindActionText(button,.27f,.93f);
            var iconMin=rect.anchorMin;var iconMax=rect.anchorMax;
            stadiumStyles.Add(on=>{
                if(on)UiFactory.Place(rect,.065f,.25f,.255f,.75f);
                else{rect.anchorMin=iconMin;rect.anchorMax=iconMax;}
            });
            BindType(label,StadiumIvory,TextAlignmentOptions.Center,28,FontStyles.Bold);
        }

        readonly List<TextMeshProUGUI> actionLabels=new List<TextMeshProUGUI>();
        void BindActionText(Button button,float left,float right)
        {
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            actionLabels.Add(label);
            var rect=label.rectTransform;
            var min=rect.anchorMin;
            var max=rect.anchorMax;
            var wrapping=label.textWrappingMode;
            float floor=label.fontSizeMin;
            stadiumStyles.Add(portrait=>{
                rect.anchorMin=portrait ? new Vector2(left,min.y) : min;
                rect.anchorMax=portrait ? new Vector2(right,max.y) : max;
                label.textWrappingMode=portrait ? TextWrappingModes.NoWrap : wrapping;
                if(!portrait)label.fontSizeMin=floor;
            });
        }

        void BindButton(Button button,PhoneSprite sprite,Color ink)
        {
            BindFace(button.transform,sprite,Color.white);
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            BindType(label,ink,TextAlignmentOptions.Center,30,FontStyles.Bold);
            var original=button.colors;
            var mobile=ColorBlock.defaultColorBlock;
            mobile.highlightedColor=new Color(1,.97f,.89f);
            mobile.selectedColor=Color.white;
            mobile.pressedColor=new Color(.72f,.84f,.90f);
            mobile.disabledColor=new Color(.62f,.70f,.74f);
            mobile.fadeDuration=.06f;
            stadiumStyles.Add(on=>button.colors=on ? mobile : original);
        }

        void BindFace(Transform target,PhoneSprite? face,Color tint)
        {
            var image=target.GetComponent<Image>();
            var original=image.sprite;var type=image.type;var color=image.color;
            bool aspect=image.preserveAspect;float units=image.pixelsPerUnitMultiplier;
            stadiumStyles.Add(on=>{
                if(on)
                {
                    if(face.HasValue)PhoneArt.Apply(image,face.Value);
                    else{image.sprite=null;image.type=Image.Type.Simple;}
                    image.color=tint;
                }
                else
                {
                    image.sprite=original;image.type=type;image.color=color;image.preserveAspect=aspect;
                    image.pixelsPerUnitMultiplier=units;
                }
            });
        }

        void BindType(TextMeshProUGUI label,Color color,TextAlignmentOptions alignment,float size,FontStyles style)
        {
            var oldColor=label.color;var oldAlignment=label.alignment;float oldSize=label.fontSizeMax;
            var oldStyle=label.fontStyle;var oldMargin=label.margin;
            stadiumStyles.Add(on=>{
                label.color=on ? color : oldColor;label.fontSizeMax=on ? size : oldSize;
                label.alignment=on ? alignment : oldAlignment;label.fontStyle=on ? style : oldStyle;
                label.margin=on ? new Vector4(3,0,3,0) : oldMargin;
            });
        }

        void ApplyPhoneStadiumSkin(bool portrait)
        {
            foreach (var apply in stadiumStyles) apply(portrait);
            foreach (var go in stadiumDecor) go.SetActive(portrait);
            styledTab=styledQuantity=-1;
        }

        void UpdateStadiumChips()
        {
            int quantity=amount==LazyKickers.Economy.PurchaseAmount.One ? 0 : amount==LazyKickers.Economy.PurchaseAmount.Ten ? 1 : 2;
            if (styledTab==selectedTab && styledQuantity==quantity) return;
            styledTab=selectedTab;styledQuantity=quantity;
            for(int i=0;i<3;i++)
            {
                ColorChip(tabButtons[i],i==selectedTab);
                ColorChip(amountButtons[i],i==quantity);
            }
        }

        static void ColorChip(Button button,bool selected)
        {
            PhoneArt.Apply(button.GetComponent<Image>(),selected ? PhoneSprite.PrimaryButton : PhoneSprite.SecondaryButton);
            button.GetComponentInChildren<TextMeshProUGUI>(true).color=selected ? StadiumNavy : StadiumIvory;
        }
    }
}
