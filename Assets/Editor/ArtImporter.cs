using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace LazyKickers.Editor
{
    // Invoked explicitly by the connected Editor; never an import callback.
    public static class ArtImporter
    {
        public static void Import()
        {
            AssetDatabase.Refresh();
            int slices=0;
            foreach(string path in Directory.GetFiles("Assets/Resources/Art","*.png"))
            {
                string name=Path.GetFileNameWithoutExtension(path);
                bool sheet=name=="RB"||name=="OL"||name=="QB"||name=="WR"||name=="Defense"||name=="Ball"||name=="Icons"||name=="Effects"||name=="RBHolding"||name=="QBHolding"||name=="WRHolding";
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=sheet?SpriteImportMode.Multiple:SpriteImportMode.Single;
                importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.maxTextureSize=2048;importer.spritePixelsPerUnit=64;
                importer.alphaIsTransparency=true;importer.npotScale=TextureImporterNPOTScale.None;
                var androidSettings=importer.GetPlatformTextureSettings("Android");
                androidSettings.overridden=true;
                androidSettings.maxTextureSize=1024;
                androidSettings.format=TextureImporterFormat.ASTC_4x4;
                importer.SetPlatformTextureSettings(androidSettings);
                importer.SaveAndReimport();
                if(!sheet)continue;
                var factory=new SpriteDataProviderFactories();factory.Init();
                var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var editing=provider.GetDataProvider<ISpriteFrameEditCapability>();
                if(editing==null)throw new InvalidOperationException("Sprite edit capability unavailable: "+path);
                var capability=editing.GetEditCapability();
                foreach(var required in new[]{EEditCapability.CreateAndDeleteSprite,EEditCapability.EditSpriteName,EEditCapability.EditSpriteRect,EEditCapability.EditPivot})
                    if(!capability.HasCapability(required))throw new InvalidOperationException("Sprite operation unsupported: "+required);
                var old=provider.GetSpriteRects();
                importer.GetSourceTextureWidthAndHeight(out int width,out int height);
                var rects=new SpriteRect[width/64];
                for(int i=0;i<rects.Length;i++)
                {
                    string frameName=name+"_"+i.ToString("D2");
                    var prior=old.FirstOrDefault(r=>r.name==frameName);
                    rects[i]=new SpriteRect {name=frameName,rect=new Rect(i*64,0,64,height),
                        alignment=SpriteAlignment.Custom,pivot=new Vector2(.5f,.5f),
                        spriteID=prior==null?GUID.Generate():prior.spriteID};
                }
                provider.SetSpriteRects(rects);
                var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                if(ids==null)throw new InvalidOperationException("Sprite name identifiers unavailable: "+path);
                ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));
                provider.Apply();importer.SaveAndReimport();slices+=rects.Length;
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Evidence/art-import.txt","Original art imported through Sprite Editor Data Provider. Slices="+slices+"; point/uncompressed/no mipmaps; stable existing identifiers preserved.\n");
            Debug.Log("ART_IMPORT_SUCCESS slices="+slices);
        }
    }
}
