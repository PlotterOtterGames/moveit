using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>The art from tools/dress (hud_art.py) and art/dress matches the catalog and the game's drawing code.</summary>
    public class DressArtTests
    {
        const string Art = "Assets/Games/Dress/Art/";

        static OutfitArt Load() => OutfitArt.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "dress_ui.json"), null, null);

        static Wardrobe Clothes()
        {
            var pictures = AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "Wardrobe" }).Select(AssetDatabase.GUIDToAssetPath)
                                        .Select(AssetDatabase.LoadAssetAtPath<Texture2D>).ToArray();
            return new Wardrobe(AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "Wardrobe/wardrobe.json"),
                                AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "Wardrobe/wardrobe.bytes"), pictures);
        }

        [Test]
        public void EveryItem_HasItsGarment_ItsPicture_AndAReasonableSize()
        {
            var clothes = Clothes();
            try
            {
                foreach (var item in DressCatalog.All)
                {
                    var g = clothes.Get(item.Id);
                    Assert.IsNotNull(g, $"{item.Id} has no garment (run art/dress/run.sh --export)");
                    Assert.IsNotNull(g.Picture, $"{item.Id} has no picture");
                    Assert.Greater(g.pieces.Length, 0, item.Id);
                    Assert.GreaterOrEqual(g.shade, 0, $"{item.Id}: the shade it throws on the body");
                    bool hand = item.Slot == Slot.Hand;
                    foreach (var p in g.pieces)
                    {
                        Assert.AreEqual(hand, p.ties == "held", $"{p.name}: things in the hand and only they hang on the hand");
                        // wings and capes go behind the body; their clasps and fur collars in front
                        if (item.Slot == Slot.Back && p.ties != "torso") Assert.IsTrue(p.Back, $"{p.name}: behind the body");
                        var mesh = clothes.Mesh(p);
                        Assert.AreEqual(p.corners, mesh.vertexCount, p.name);
                        Assert.LessOrEqual(p.triangles, 6500, $"{p.name}: the box draws every one of them");
                        var min = new Vector3(9f, 9f, 9f);
                        var max = -min;
                        for (int i = 0; i < p.corners; i++)
                        {
                            Vector3 q = clothes.Corner(p, i);
                            min = Vector3.Min(min, q);
                            max = Vector3.Max(max, q);
                        }
                        Assert.That(max.x - min.x, Is.InRange(0.03f, 2.8f), $"{p.name}: its width in torso lengths");
                        if (!hand) Assert.That(min.y, Is.GreaterThan(-3.2f), $"{p.name}: not under the floor (a fin lies a little past the toes)");
                    }
                }
                Assert.IsNotNull(clothes.Get("doll"));
                Assert.IsNotNull(clothes.Get("dollhair"), "her own bob");
                var doll = clothes.Get("doll");
                Assert.AreEqual("doll.body", doll.pieces[0].name);
                foreach (DollEyes e in System.Enum.GetValues(typeof(DollEyes))) Assert.AreEqual(1, doll.pieces.Count(p => p.name == "doll.eyes " + e.ToString().ToLowerInvariant() && p.Face), e.ToString());
                foreach (DollMouth e in System.Enum.GetValues(typeof(DollMouth))) Assert.AreEqual(1, doll.pieces.Count(p => p.name == "doll.mouth " + e.ToString().ToLowerInvariant() && p.Face), e.ToString());
                Assert.LessOrEqual(doll.pieces[0].triangles + doll.pieces.Where(p => p.name.StartsWith("doll.eyes")).Max(p => p.triangles) +
                                   doll.pieces.Where(p => p.name.StartsWith("doll.mouth")).Max(p => p.triangles), 12000, "the box draws every one of them");
                Assert.AreEqual(2, clothes.Mesh(clothes.Get("doll").pieces[0]).subMeshCount, "her legs apart: a long dress hides them");
                Assert.AreEqual(HandMode.Float, clothes.Get("hand_balloon").pieces[0].Mode);
                Assert.AreEqual(HandMode.Hang, clothes.Get("hand_bag").pieces[0].Mode);
                Assert.Greater(clothes.Get("hand_wand").pieces[0].tip[1], 0.3f, "the wand's star leaves a trail");
                Assert.IsTrue(clothes.Get("hair_long").pieces.Any(p => p.Back) && clothes.Get("hair_long").pieces.Any(p => !p.Back));
            }
            finally { clothes.Dispose(); }
        }

        /// <summary>Every picture DressGameHud draws is on the mirror's sheet or the show's (tools/dress/hud_art.py).</summary>
        [Test]
        public void EveryImageTheGameDraws_IsInTheSheets()
        {
            var art = Load();
            var mirror = new[]
            {
                "logo", "strip", "disc", "shadow", "ring", "swatch", "ribbon_l", "ribbon_mid", "ribbon_r", "tag", "cursor", "dwell_dot", "white",
                "cat_top", "cat_bottom", "cat_hair", "cat_head", "cat_face", "cat_back", "cat_hand", "none", "hand", "star_full", "star_empty",
                "act_magic", "act_dice", "act_show", "act_photo", "act_remove", "act_undo", "act_ready",
            };
            foreach (var n in mirror) Assert.IsTrue(art.HasUi(n), n);
            var show = new[]
            {
                "stopwatch", "curtain", "audience", "flash", "burst", "pose_card", "desk", "paddle", "speech",
                "speech_tail", "paper", "logo_white", "gift_box", "gift_lid", "album", "polaroid",
                "fabric_rainbow", "fabric_glitter", "fabric_gold", "fabric_galaxy",
            };
            foreach (var n in show) Assert.IsTrue(art.HasShow(n), n);
            foreach (Theme t in System.Enum.GetValues(typeof(Theme))) Assert.IsTrue(art.HasShow("card_" + t.ToString().ToLowerInvariant()), t.ToString());
            foreach (var p in new[] { "star", "hips", "heart", "wave", "super", "plane" }) Assert.IsTrue(art.HasShow("pose2_" + p), p);
        }

        [Test]
        public void Pictures_AreImportedForTheShader()
        {
            foreach (var name in new[] { "top_princess", "bottom_ballgown", "head_crown", "doll" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Art + "Wardrobe/" + name + ".png");
                Assert.IsNotNull(importer, name);
                Assert.IsTrue(importer.sRGBTexture, $"{name}: colours");
                Assert.IsFalse(importer.alphaIsTransparency, $"{name}: alpha says where the chosen colour goes");
                Assert.IsTrue(importer.mipmapEnabled, name);
            }
        }
    }
}
