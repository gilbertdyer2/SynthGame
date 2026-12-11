using System;
using NUnit.Framework;
using UnityEngine;

// Parts on the ground (DropArt): every body is a clean grid of known palette keys, every effect has
// a glyph, rarity adds layers in order, and the bob / ring / glint keep time with the beat.
public class DropArtTests
{
    static CityKit Kit {
        get {
            CityKit kit = CityKit.Default;
            if (kit == null || kit.PaletteNamed(DropArt.Palette) == null)
                Assert.Ignore("Import the Room Kit first: SynthGame > City > Import Room Kit (Soft Stone)");
            return kit;
        }
    }

    static DropLook[] AllLooks() {
        var looks = new System.Collections.Generic.List<DropLook>();
        foreach (ModuleKind kind in Enum.GetValues(typeof(ModuleKind)))
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity))) {
                bool modulator = kind == ModuleKind.Lfo || kind == ModuleKind.Envelope;
                looks.Add(new DropLook { shape = modulator ? DropShape.Modulator : DropShape.Effect, kind = kind, rarity = rarity });
            }
        looks.Add(new DropLook { shape = DropShape.Synth });
        looks.Add(new DropLook { shape = DropShape.Synth, drifting = true });
        return looks.ToArray();
    }

    [Test]
    public void EveryEffectHasItsOwnGlyph() {
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (ModuleKind kind in Enum.GetValues(typeof(ModuleKind))) {
            if (kind == ModuleKind.Lfo || kind == ModuleKind.Envelope)
                continue;
            Assert.That(DropArt.HasGlyph(kind), kind + " has no glyph");
            string[] glyph = DropArt.Glyph(kind);
            Assert.That(glyph.Length, Is.EqualTo(3), kind.ToString());
            foreach (string row in glyph)
                Assert.That(row.Length, Is.EqualTo(5), kind.ToString());
            Assert.That(seen.Add(string.Join("|", glyph)), kind + " shares a glyph");
        }
    }

    [Test]
    public void BodiesAreRectangularAndUseKnownColours() {
        CityKit kit = Kit;
        foreach (DropLook look in AllLooks()) {
            string[] rows = DropArt.BodyRows(look);
            var map = DropArt.BodyMap(look);
            foreach (string row in rows) {
                Assert.That(row.Length, Is.EqualTo(rows[0].Length), look.Key);
                foreach (char c in row)
                    Assert.That(c == '.' || map.ContainsKey(c), look.Key + ": '" + c + "' has no colour");
            }
            foreach (string key in map.Values)
                Assert.That(kit.ColorIndex(key.TrimStart('!')), Is.GreaterThanOrEqualTo(0), look.Key + ": " + key);
        }
        Assert.That(DropArt.BodySize(new DropLook { shape = DropShape.Effect }), Is.EqualTo(new Vector2Int(13, 12)));
        Assert.That(DropArt.BodySize(new DropLook { shape = DropShape.Modulator, kind = ModuleKind.Lfo }), Is.EqualTo(new Vector2Int(9, 15)));
        Assert.That(DropArt.BodySize(new DropLook { shape = DropShape.Synth }), Is.EqualTo(new Vector2Int(21, 11)));
    }

    [Test]
    public void RarityStripIsFlatSoItReadsInTheDark() {
        CityKit kit = Kit;
        var look = new DropLook { shape = DropShape.Effect, kind = ModuleKind.Delay, rarity = Rarity.Epic };
        Texture2D texture = DropArt.BodyTexture(kit, look);
        Vector2Int size = DropArt.BodySize(look);
        // Row 1 from the top is the strip; texture rows count from the bottom
        Color32 strip = texture.GetPixel(size.x / 2, size.y - 2);
        Assert.That(strip.g, Is.EqualTo(255), "strip is flat");
        Assert.That(strip.r, Is.EqualTo(kit.ColorIndex(DropArt.StripKey(look))));
        Color32 casing = texture.GetPixel(size.x / 2, size.y - 4);
        Assert.That(casing.g, Is.EqualTo(0), "the casing is lit like any prop");
        Assert.That(texture.GetPixel(0, 0).a, Is.EqualTo(0f), "rounded corner is clear");
    }

    [Test]
    public void RarityAddsLayersInOrder() {
        DropLook Of(Rarity r) => new DropLook { shape = DropShape.Effect, kind = ModuleKind.Filter, rarity = r };
        Assert.That(DropArt.BeamHeight(Of(Rarity.Common)), Is.EqualTo(0));
        Assert.That(DropArt.BeamHeight(Of(Rarity.Rare)), Is.GreaterThan(0));
        Assert.That(DropArt.BeamHeight(Of(Rarity.Epic)), Is.GreaterThan(DropArt.BeamHeight(Of(Rarity.Rare))));
        Assert.That(DropArt.BeamHeight(Of(Rarity.Legendary)), Is.GreaterThan(DropArt.BeamHeight(Of(Rarity.Epic))));
        Assert.That(DropArt.HasGlint(Of(Rarity.Rare)), Is.False);
        Assert.That(DropArt.HasGlint(Of(Rarity.Epic)), Is.True);
        Assert.That(DropArt.HasMotes(Of(Rarity.Epic)), Is.False);
        Assert.That(DropArt.HasMotes(Of(Rarity.Legendary)), Is.True);
        Assert.That(DropArt.BeamHeight(new DropLook { shape = DropShape.Synth }), Is.GreaterThan(0), "a synth gets a jade beam");
        Assert.That(DropArt.StripKey(new DropLook { shape = DropShape.Synth }), Is.EqualTo("ne1"));
        Assert.That(DropArt.StripKey(new DropLook { shape = DropShape.Synth, drifting = true }), Is.Not.EqualTo("ne1"));
    }

    [Test]
    public void EffectSheetsHaveTheirFrames() {
        CityKit kit = Kit;
        var look = new DropLook { shape = DropShape.Effect, kind = ModuleKind.Reverb, rarity = Rarity.Legendary };
        Assert.That(DropArt.Ring(kit, look).Length, Is.EqualTo(DropArt.RingFrames));
        Assert.That(DropArt.Shadow(kit).Length, Is.EqualTo(DropArt.ShadowFrames));
        Assert.That(DropArt.Motes(kit, look).Length, Is.EqualTo(DropArt.MoteFrames));
        Assert.That(DropArt.Glint(kit).Length, Is.EqualTo(DropArt.GlintFrames));
        Sprite beam = DropArt.Beam(kit, look);
        Assert.That(beam.rect.height, Is.EqualTo(DropArt.BeamHeight(look)));
        Assert.That(DropArt.Beam(kit, new DropLook { shape = DropShape.Effect, rarity = Rarity.Common }), Is.Null);
    }

    [Test]
    public void BobRingAndGlintKeepTimeWithTheBeat() {
        const double beat = 500.0;
        Assert.That(DropArt.BobHeights[DropArt.BobPose(0, beat)], Is.EqualTo(0), "lowest on the beat");
        Assert.That(DropArt.BobHeights[DropArt.BobPose(beat, beat)], Is.EqualTo(3), "highest between beats");
        Assert.That(DropArt.BobHeights[DropArt.BobPose(beat * 2, beat)], Is.EqualTo(0), "one bob per two beats");
        Assert.That(DropArt.BobHeights[DropArt.BobPose(beat * 2 - 1, beat)], Is.EqualTo(0));
        Assert.That(DropArt.RingFrame(0, beat), Is.EqualTo(1), "the pulse starts on the bar");
        Assert.That(DropArt.RingFrame(beat * 4 + 10, beat), Is.EqualTo(1), "and on the next bar");
        Assert.That(DropArt.RingFrame(beat * 2, beat), Is.EqualTo(0), "resting in between");
        Assert.That(DropArt.GlintFrame(0, beat), Is.EqualTo(-1));
        Assert.That(DropArt.GlintFrame(beat * 2, beat), Is.EqualTo(0), "glint half a bar after the ring");
        Assert.That(DropVisual.HopHeight(0f), Is.EqualTo(0f));
        Assert.That(DropVisual.HopHeight(0.16f), Is.EqualTo(14f).Within(0.01f));
        Assert.That(DropVisual.HopHeight(1f), Is.EqualTo(0f));
    }
}
