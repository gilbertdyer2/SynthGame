using NUnit.Framework;
using UnityEngine;

// The Room Kit's Soft Stone look as imported into the CityKit (RoomKitImporter): its palette and
// LUT, its tiles and sprites under "rk/", and every time of day x weather composing into a
// usable TierLook.
public class RoomKitImportTests
{
    static CityKit Kit {
        get {
            CityKit kit = CityKit.Default;
            if (kit == null || kit.PaletteNamed("Soft Stone") == null)
                Assert.Ignore("Import the Room Kit first: SynthGame > City > Import Room Kit (Soft Stone)");
            return kit;
        }
    }

    [Test]
    public void SoftStoneHasItsOwnLutOverTheSameColourNames() {
        CityKit kit = Kit;
        CityKit.Palette stone = kit.PaletteNamed("Soft Stone");
        Assert.That(stone.colors.Length, Is.EqualTo(kit.ColorCount));
        Assert.That(kit.LutFor(""), Is.SameAs(kit.Lut), "empty name = the default palette");
        Assert.That(kit.LutFor(CityKit.DefaultPalette), Is.SameAs(kit.Lut));
        Texture2D lut = kit.LutFor("Soft Stone");
        Assert.That(lut, Is.Not.SameAs(kit.Lut));
        int differ = 0;
        for (int row = 0; row < kit.ColorCount; row++) {
            if (!lut.GetPixel(CityKit.LutSteps / 2, row).Equals(kit.Lut.GetPixel(CityKit.LutSteps / 2, row)))
                differ++;
        }
        Assert.That(differ, Is.GreaterThan(kit.ColorCount / 2), "Soft Stone's colours differ from Mountain City's");
        // Its ramps stay inside the palette and shadows fall to twilight
        int co3 = kit.ColorIndex("co3"), tw0 = kit.ColorIndex("tw0");
        Assert.That(stone.darker[co3], Is.EqualTo(kit.ColorIndex("co2")));
        int index = co3;
        for (int i = 0; i < 10; i++)
            index = stone.darker[index];
        Assert.That(index, Is.EqualTo(tw0));
        Assert.That(stone.emissive[kit.ColorIndex("ne0")], Is.True);
        Assert.That(lut.GetPixel(CityKit.LutSteps / 2, CityKit.WarningRed).a, Is.GreaterThan(0.5f), "warning reds stay emissive extras");
    }

    [Test]
    public void TilesAndSpritesResolveUnderTheirPrefix() {
        CityKit kit = Kit;
        foreach (string tile in new[] { "rk/plaster", "rk/paving", "rk/shopDoor", "rk/winLit", "rk/marbleTile", "rk/rug", "rk/tileFloor" }) {
            int index = kit.TileIndex(tile);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), tile);
            for (int cell = 0; cell < 8; cell++)
                Assert.That(kit.SlotFor(index, cell, cell * 5, 3), Is.InRange(1, CityKit.AtlasTiles * CityKit.AtlasTiles - 1), tile);
        }
        Assert.That(kit.Atlas.width, Is.EqualTo(CityKit.TileSize * CityKit.AtlasTiles));
        foreach (string sprite in new[] { "rk/bench", "rk/lamp", "rk/lampOff", "rk/rubble", "rk/planks", "rk/tree/fig/m/2", "rk/bush/fern/xs/0" }) {
            int index = kit.SpriteIndex(sprite);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), sprite);
            Assert.That(kit.sprites[index].pixelSize, Is.EqualTo(1f), sprite + " is drawn one view pixel per sprite pixel");
        }
        Assert.That(kit.sprites[kit.SpriteIndex("rk/crate")].solidRadius, Is.GreaterThan(0f));
        Assert.That(kit.sprites[kit.SpriteIndex("rk/bench")].solidRadius, Is.EqualTo(0f));
        // Room Kit sprites are half the world size per pixel of the lookbook's
        CityKit.SpriteDef bench = kit.sprites[kit.SpriteIndex("rk/bench")];
        Assert.That(VoxelRoom.SpriteSize(bench).x, Is.EqualTo(bench.width / PixelView.PixelsPerMetre).Within(1e-4f));
    }

    [Test]
    public void EveryTimeAndWeatherComposesALook() {
        CityKit kit = Kit;
        Assert.That(kit.times.Count, Is.EqualTo(4));
        Assert.That(kit.weathers.Count, Is.EqualTo(5));
        foreach (CityKit.TimeOfDay time in kit.times) {
            foreach (CityKit.Weather weather in kit.weathers) {
                TierLook look = kit.ComposeLook("Soft Stone", time.name, weather.name);
                string what = time.name + " / " + weather.name;
                Assert.That(look.palette, Is.EqualTo("Soft Stone"));
                foreach (float v in new[] { look.rampK, look.rampBias, look.tint, look.aoMin, look.ambient.x, look.ambient.y, look.ambient.z,
                         look.sunColor.x, look.sunColor.y, look.sunColor.z, look.sunDirection.x, look.sunDirection.y, look.sunDirection.z,
                         look.fogColor.r, look.fogBase, look.fogHeightScale, look.fogDepthScale, look.fogMax })
                    Assert.That(float.IsNaN(v) || float.IsInfinity(v), Is.False, what);
                Assert.That(look.sunDirection.magnitude, Is.EqualTo(1f).Within(1e-3f), what);
                Assert.That(look.sunDirection.z, Is.GreaterThan(0f), what + ": the sun is above the horizon");
                Assert.That(look.sky.Length, Is.GreaterThanOrEqualTo(2), what);
                Assert.That(look.fogMax, Is.InRange(0.1f, 1f), what);
            }
        }
        // Mist thickens the fog; night is darker than morning
        TierLook clear = kit.ComposeLook("Soft Stone", "morning", "clear"), mist = kit.ComposeLook("Soft Stone", "morning", "mist");
        Assert.That(mist.fogBase, Is.GreaterThan(clear.fogBase));
        TierLook night = kit.ComposeLook("Soft Stone", "night", "clear");
        Assert.That(night.ambient.magnitude, Is.LessThan(clear.ambient.magnitude));
        // Unknown names fall back instead of failing
        Assert.That(kit.ComposeLook("Soft Stone", "nope", "nope").sky.Length, Is.GreaterThan(0));
    }
}
