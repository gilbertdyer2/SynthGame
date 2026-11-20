using NUnit.Framework;
using UnityEngine;

public class ToneModelTests
{
    static readonly Waveform[] Waves = (Waveform[])System.Enum.GetValues(typeof(Waveform));
    static readonly DetuneNotch[] Notches = (DetuneNotch[])System.Enum.GetValues(typeof(DetuneNotch));

    [Test]
    public void BrightnessOrdersWaveformsFromSineToSaw() {
        Assert.That(ToneModel.Brightness(Waveform.Sine), Is.EqualTo(0f).Within(1e-5f));
        Assert.That(ToneModel.Brightness(Waveform.Triangle), Is.GreaterThan(ToneModel.Brightness(Waveform.Sine)));
        Assert.That(ToneModel.Brightness(Waveform.Square), Is.GreaterThan(ToneModel.Brightness(Waveform.Triangle)));
        Assert.That(ToneModel.Brightness(Waveform.Saw), Is.EqualTo(1f).Within(1e-5f));
    }

    [Test]
    public void CleanDetuneHasNoRoughness() {
        foreach (var a in Waves)
            foreach (var b in Waves)
                Assert.That(ToneModel.Roughness(a, b, 0f), Is.EqualTo(0f).Within(1e-4f), a + "/" + b);
    }

    [Test]
    public void RoughnessRisesWithEveryDetuneNotch() {
        foreach (var wave in Waves) {
            float previous = -1f;
            foreach (var notch in Notches) {
                float roughness = ToneModel.Roughness(wave, wave, DetuneInfo.ToCents(notch));
                Assert.That(roughness, Is.GreaterThan(previous), wave + " at " + notch);
                previous = roughness;
            }
        }
    }

    [Test]
    public void HarshnessStaysBetweenZeroAndOne() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        foreach (var a in Waves)
            foreach (var b in Waves)
                foreach (var notch in Notches) {
                    var patch = new SynthPatch { waveform = a, layerHasOwnWaveform = true, layerWaveform = b }
                        .With(KnobIds.Detune, DetuneInfo.ToCents(notch))
                        .WithModules(ModuleInstance.Create(tuning.GetModule(ModuleKind.Distortion)),
                                     ModuleInstance.Create(tuning.GetModule(ModuleKind.Distortion)));
                    float h = PatchStats.Compute(patch, tuning).Tone.harshness;
                    Assert.That(h, Is.InRange(0f, 1f));
                }
        Object.DestroyImmediate(tuning);
    }

    [Test]
    public void PureSineAndHarshSawSitAtTheEndsOfTheAxis() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        var pure = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }, tuning).Tone;
        var harsh = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw }.With(KnobIds.Detune, 90f), tuning).Tone;
        Assert.That(pure.harshness, Is.EqualTo(0f).Within(1e-4f));
        Assert.That(harsh.harshness, Is.EqualTo(1f).Within(0.02f));
        Object.DestroyImmediate(tuning);
    }
}
