using System;
using UnityEngine;
using UnityEngine.UI;

namespace LazyKickers.UI
{
    public enum PhoneSprite
    {
        ScorePanel, CardPanel, PrimaryButton, SecondaryButton, GaugeTrack, GaugeFill,
        Team, Coin, Cheer, Menu
    }

    public static class PhoneArt
    {
        static readonly Sprite[] sprites = new Sprite[Enum.GetValues(typeof(PhoneSprite)).Length];

        public static Sprite Get(PhoneSprite key)
        {
            int index = (int)key;
            if (sprites[index] != null) return sprites[index];

            Color32 face;
            switch (key)
            {
                case PhoneSprite.ScorePanel: face=new Color32(19,63,95,255); break;
                case PhoneSprite.CardPanel: face=new Color32(32,57,84,255); break;
                case PhoneSprite.PrimaryButton: face=new Color32(255,201,42,255); break;
                case PhoneSprite.SecondaryButton: face=new Color32(21,99,147,255); break;
                case PhoneSprite.GaugeTrack: face=new Color32(11,22,42,255); break;
                case PhoneSprite.GaugeFill: face=new Color32(255,255,255,255); break;
                default: return sprites[index]=LoadIcon(key);
            }
            int step=key==PhoneSprite.GaugeTrack || key==PhoneSprite.GaugeFill ? 1 : 4;
            return sprites[index]=UiFactory.PixelFrame(key.ToString(),face,step);
        }

        static Sprite LoadIcon(PhoneSprite key)
        {
            string path = "PhoneArt/" + key;
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null) throw new InvalidOperationException("Missing phone artwork: " + path);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 200, 0, SpriteMeshType.FullRect,
                Vector4.zero);
            sprite.name = key.ToString();
            return sprite;
        }

        public static void Apply(Image image, PhoneSprite key)
        {
            var sprite = Get(key);
            bool sliced = sprite.border != Vector4.zero;
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.fillCenter = true;
            image.preserveAspect = !sliced;
            image.color = Color.white;
        }
    }
}
