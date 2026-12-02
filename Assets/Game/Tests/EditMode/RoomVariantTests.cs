using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Authored variants: a generated room baked to a RoomLayout (the Room Generator window's Bake,
// RoomVariantBaker in the editor assembly) comes back as that type's interior in later stretches,
// walkable from the start, with the layout's spawns, mirrored for rooms on the other axis
public class RoomVariantTests
{
    const string TempPath = "Assets/Game/City/zz_variant_test.asset";

    [TearDown]
    public void TearDown() {
        AssetDatabase.DeleteAsset(TempPath);
    }

    static RoomLayout Bake(Stretch st, StretchRoom R) {
        Type baker = Type.GetType("RoomVariantBaker, Assembly-CSharp-Editor");
        Assert.That(baker, Is.Not.Null, "RoomVariantBaker");
        MethodInfo bake = baker.GetMethod("Bake", BindingFlags.Public | BindingFlags.Static);
        return (RoomLayout)bake.Invoke(null, new object[] { st, R, CityKit.Default, TempPath });
    }

    [Test]
    public void ABakedRoomComesBackAsAVariant() {
        var catalog = ScriptableObject.CreateInstance<RoomCatalog>();
        catalog.ResetToDefaults();
        RoomTypeDef plaza = catalog.Type("plaza");
        plaza.variantChance = 0f;
        Stretch st = StretchGenerator.Generate(new StretchSettings { seed = 3, area = "low", single = "plaza" }, catalog);
        StretchRoom R = st.rooms.Find(r => r.type == "plaza");
        Assert.That(R, Is.Not.Null);
        int spawns = st.spawns.FindAll(s => s.room == R.index).Count;

        RoomLayout layout = Bake(st, R);
        Assert.That(layout.spawns.Count, Is.EqualTo(spawns), "the room's spawns become the layout's");
        Assert.That(layout.props.Count, Is.GreaterThan(3), "benches, lamps, planting come along");
        Rect floor = RoomVariants.FloorBounds(layout);
        float length = R.axis == 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
        Assert.That(floor.width, Is.EqualTo(length).Within(0.6f), "travel runs along +x in the layout");

        plaza.variants.Add(layout);
        plaza.variantChance = 1f;
        foreach (int seed in new[] { 3, 4, 9 }) {
            Stretch again = StretchGenerator.Generate(new StretchSettings { seed = seed, area = "low", single = "plaza" }, catalog);
            StretchRoom V = again.rooms.Find(r => r.type == "plaza");
            Assert.That(V.variant, Is.EqualTo(layout), "seed " + seed + " uses the variant");
            Assert.That(again.stamps.Exists(s => s.room == V.index), "its voxels are stamped in");
            Assert.That(again.spawns.FindAll(s => s.room == V.index).Count, Is.GreaterThan(0), "with its own spawns");
            foreach (GenSpawn s in again.spawns.FindAll(s => s.room == V.index)) {
                Vector2 g = GenSpace.ToGround(s.x, s.y);
                Assert.That(again.walk.OwnerAt(g), Is.EqualTo(V.index), "spawn inside the room");
            }
            int[] reach = again.walk.Reach(GenSpace.ToGround(again.StartPoint.x, again.StartPoint.y));
            var seen = new HashSet<int>();
            for (int j = 0; j < again.walk.ny; j++)
                for (int i = 0; i < again.walk.nx; i++)
                    if (reach[again.walk.Index(i, j)] >= 0) seen.Add(again.walk.OwnerOf(i, j));
            foreach (StretchRoom q in again.rooms)
                Assert.That(seen.Contains(q.index), "seed " + seed + ": room " + q.index + " (" + q.type + (q.variant != null ? ", authored" : "") + ") reachable");
        }
        UnityEngine.Object.DestroyImmediate(catalog);
    }

    [Test]
    public void VariantPlacementMirrorsForTheOtherAxis() {
        var place = new VariantPlacement { floor = new Rect(0f, 0f, 10f, 6f), room = new GRect(20f, 40f, 26f, 50f), z = 3f, swap = true };
        // the layout's +x end (where you come in) lands on the room's front (+y) edge
        Vector3 entry = place.Point(new Vector3(10f, 3f, 0f));
        Assert.That(entry.y, Is.EqualTo(50f).Within(1e-4f));
        Assert.That(entry.z, Is.EqualTo(3f));
        GRect all = place.RectOf(new Rect(0f, 0f, 10f, 6f));
        Assert.That(all.x0, Is.EqualTo(20f).Within(1e-4f));
        Assert.That(all.x1, Is.EqualTo(26f).Within(1e-4f));
        Assert.That(all.y0, Is.EqualTo(40f).Within(1e-4f));
        Assert.That(all.y1, Is.EqualTo(50f).Within(1e-4f));
    }
}
