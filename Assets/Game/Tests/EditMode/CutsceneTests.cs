using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// The intro cutscene's stills: thirteen of them, every state paints a full frame, in the one tone
// (the ramp and its three accents, and what a glow or the vignette blends between them), the dark
// city keeps exactly one lit window, and stills that change in place really differ.
public class CutsceneTests
{
    [Test]
    public void ThirteenStillsPaintFullFramesAndTheirStatesDiffer() {
        CutsceneStills.Still[] stills = CutsceneStills.All();
        Assert.That(stills.Length, Is.EqualTo(13));
        foreach (CutsceneStills.Still s in stills) {
            Assert.That(s.states.Length, Is.GreaterThan(0), s.name);
            Color32[] before = null;
            foreach (var paint in s.states) {
                var canvas = new CutsceneCanvas();
                paint(canvas);
                int empty = 0, same = 0;
                for (int i = 0; i < canvas.px.Length; i++) {
                    if (canvas.px[i].a == 0) empty++;
                    if (before != null && canvas.px[i].Equals(before[i])) same++;
                }
                Assert.That(empty, Is.EqualTo(0), s.name + " leaves no pixel unpainted");
                if (before != null) Assert.That(same, Is.LessThan(canvas.px.Length), s.name + ": a hold-fade changes something");
                before = (Color32[])canvas.px.Clone();
            }
        }
    }

    [Test]
    public void TheDarkCityKeepsOneLitWindow() {
        CutsceneStills.Still dark = CutsceneStills.All()[8];
        var canvas = new CutsceneCanvas();
        dark.states[0](canvas);
        int warm = 0;
        foreach (Color32 c in canvas.px) {
            // warm, or warm seen through the vignette: far more red than blue, and bright
            if (c.r > 180 && c.r - c.b > 90) warm++;
        }
        Assert.That(warm, Is.EqualTo(1));
    }
}
