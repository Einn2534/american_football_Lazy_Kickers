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

            string path = "PhoneArt/" + key;
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null) throw new InvalidOperationException("Missing phone artwork: " + path);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Vector2 edge;
            switch (key)
            {
                case PhoneSprite.ScorePanel: edge = new Vector2(20, 20); break;
                case PhoneSprite.CardPanel: edge = new Vector2(8, 8); break;
                case PhoneSprite.PrimaryButton: edge = new Vector2(36, 29); break;
                case PhoneSprite.SecondaryButton: edge = new Vector2(20, 20); break;
                case PhoneSprite.GaugeTrack:
                case PhoneSprite.GaugeFill: edge = new Vector2(14, 14); break;
                default: edge = Vector2.zero; break;
            }
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 200, 0, SpriteMeshType.FullRect,
                new Vector4(edge.x, edge.y, edge.x, edge.y));
            sprite.name = key.ToString();
            sprites[index] = sprite;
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
