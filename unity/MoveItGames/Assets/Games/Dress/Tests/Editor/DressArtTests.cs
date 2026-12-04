using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>The art from tools/dress (outfits.py, ui_art.py) matches the catalog and the game's drawing code.</summary>
    public class DressArtTests
    {
        const string Art = "Assets/Games/Dress/Art/";

        static OutfitArt Load() => OutfitArt.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "outfit_atlas.json"),
            AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "dress_ui.json"), null, null, null, null, null, null);

        [Test]
        public void EveryItem_HasPiecesAndAThumbnail()
        {
            var art = Load();
            foreach (var item in DressCatalog.All)
            {
                var pieces = art.Pieces(item.Id);
                Assert.Greater(pieces.Count, 0, $"{item.Id} has no art (run tools/dress/outfits.py)");
                Assert.Greater(art.ThumbRect(item.Id).width, 0f, $"{item.Id} has no thumbnail (run tools/dress/ui_art.py)");
                foreach (var p in pieces)
                {
                    Assert.IsTrue(p.X >= 0 && p.Y >= 0 && p.X + p.W <= art.AtlasWidth && p.Y + p.H <= art.AtlasHeight, $"{p.Name} outside the atlas");
                    Assert.Greater(p.Ppt, 0f, p.Name);
                    Assert.AreEqual(0, p.Sparkles.Length % 3, p.Name);
                    bool handSlot = item.Slot == Slot.Hand;
                    Assert.AreEqual(handSlot, p.Rig == Rig.Hand, $"{p.Name}: hand items and only they use the hand rig");
                    // wings and capes go behind the body; their clasps and fur collars (torso rig) in front
                    if (item.Slot == Slot.Back && p.Rig != Rig.Torso) Assert.AreEqual(Layer.Back, p.Layer, $"{p.Name}: behind the body");
                }
            }
            Assert.Greater(art.Pieces("doll").Count, 3, "the paper doll");
            Assert.AreNotEqual(Vector2.zero, art.WhiteUv, "white texels for the balloon string");
            var balloon = art.Pieces("hand_balloon")[0];
            Assert.AreEqual(HandMode.Float, balloon.Mode);
            Assert.Greater(balloon.Knot.y, 0f);
            Assert.AreNotEqual(Vector2.zero, art.Pieces("hand_wand")[0].Tip, "the wand's star leaves a trail");
            Assert.IsTrue(art.Pieces("hair_long").Any(p => p.Layer == Layer.Back) && art.Pieces("hair_long").Any(p => p.Layer == Layer.HairFront));
        }

        /// <summary>Every picture DressGameHud draws is on the mirror's sheet or the show's (tools/dress/hud_art.py).</summary>
        [Test]
        public void EveryImageTheGameDraws_IsInTheSheets()
        {
            var art = Load();
            var mirror = new[]
            {
                "frame_tl", "frame_tr", "frame_bl", "frame_br", "frame_t", "frame_b", "frame_l", "frame_r", "bulb", "bulb_glow", "logo",
                "strip", "gem_bezel", "gem_dome", "gem_shine", "gem_halo", "cameo", "cameo_worn", "star_sticker", "swatch", "ribbon_l",
                "ribbon_mid", "ribbon_r", "tag", "charm_magic", "charm_gift", "charm_show", "charm_photo", "charm_clear", "charm_undo",
                "charm_ready", "charm_mirror", "chain", "cursor_star", "dwell_dot", "white", "cat_top", "cat_bottom", "cat_hair",
                "cat_head", "cat_face", "cat_back", "cat_hand", "none", "hand", "glow", "star_full", "star_empty", "judge_cat",
                "judge_bunny", "judge_dino",
            };
            foreach (var n in mirror) Assert.IsTrue(art.HasUi(n), n);
            var show = new[]
            {
                "stopwatch", "curtain", "valance", "spot", "audience", "flash", "burst", "pose_card", "desk", "paddle", "speech",
                "speech_tail", "paper", "logo_white", "barcode", "gift_box", "gift_lid", "album", "polaroid",
                "fabric_rainbow", "fabric_glitter", "fabric_gold", "fabric_galaxy",
            };
            foreach (var n in show) Assert.IsTrue(art.HasShow(n), n);
            foreach (Theme t in System.Enum.GetValues(typeof(Theme))) Assert.IsTrue(art.HasShow("card_" + t.ToString().ToLowerInvariant()), t.ToString());
            foreach (var p in new[] { "star", "hips", "heart", "wave", "super", "plane" }) Assert.IsTrue(art.HasShow("pose2_" + p), p);
        }

        [Test]
        public void Textures_AreImportedForTheShader()
        {
            foreach (var name in new[] { "outfit_mask", "outfit_thumbs_mask" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Art + name + ".png");
                Assert.IsNotNull(importer, name);
                Assert.IsFalse(importer.sRGBTexture, $"{name}: data, not colour");
                Assert.AreEqual(TextureImporterType.SingleChannel, importer.textureType, name);
            }
            var atlas = (TextureImporter)AssetImporter.GetAtPath(Art + "outfit_atlas.png");
            // as data since 2026-10-31: Tundu/Outfit works in sRGB and converts once at the end (cheaper on the box)
            Assert.IsFalse(atlas.sRGBTexture);
            Assert.IsTrue(atlas.mipmapEnabled);
            Assert.AreEqual(4096, atlas.maxTextureSize);
        }
    }
}
