using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

// The synth's pitch reaches Wwise as Hz on *_FreqRTCP, bound to each Synth One's Base Frequency.
// Those RTPC curves must be linear and 1:1. Wwise gives frequency properties log-scaled curves by
// default: with endpoints 50->50 and 1000->1000 a log curve still bends everything in between
// (440 Hz played as ~171 Hz, octaves stretched), and the projectile's curve once topped out at
// 58.5 Hz, so every fired note droned at ~53 Hz. This reads the Wwise work units to keep it fixed.
public class WwiseTuningTests
{
    static string Project => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "WwiseSynthTest_WwiseProject"));

    static string Read(string relative) {
        string path = Path.Combine(Project, relative);
        if (!File.Exists(path))
            Assert.Ignore("No Wwise project at " + path);
        return File.ReadAllText(path);
    }

    [Test]
    public void FrequencyCurvesAreLinearAndOneToOne() {
        string music = Read(Path.Combine("Actor-Mixer Hierarchy", "Music.wwu"));
        var curves = Regex.Matches(music, @"Value=""BaseFrequency""/>[\s\S]*?<ObjectRef Name=""(\w+_FreqRTCP)""[\s\S]*?<Curve [^>]*>\s*<PropertyList>\s*<Property Name=""Flags"" Type=""int32"" Value=""(\d+)""/>[\s\S]*?</Curve>");
        Assert.That(curves.Count, Is.EqualTo(3), "Synth, Projectile and Impact each bind Base Frequency");
        foreach (Match curve in curves) {
            string name = curve.Groups[1].Value;
            Assert.That(curve.Groups[2].Value, Is.EqualTo("1"), name + ": linear curve scaling (5 = log)");
            var points = Regex.Matches(curve.Value, @"<XPos>([^<]+)</XPos>\s*<YPos>([^<]+)</YPos>");
            Assert.That(points.Count, Is.EqualTo(2), name);
            foreach (Match p in points)
                Assert.That(float.Parse(p.Groups[2].Value), Is.EqualTo(float.Parse(p.Groups[1].Value)).Within(1e-3f), name + ": Hz in = Hz out");
            Assert.That(float.Parse(points[0].Groups[1].Value), Is.LessThanOrEqualTo(30f), name + " reaches low notes");
            Assert.That(float.Parse(points[1].Groups[1].Value), Is.GreaterThanOrEqualTo(4000f), name + " reaches high notes and the Octave knob");
        }
    }

    [Test]
    public void FrequencyParametersCoverTheMelodies() {
        string parameters = Read(Path.Combine("Game Parameters", "Default Work Unit.wwu"));
        foreach (string name in new[] { "Synth_FreqRTCP", "Projectile_FreqRTCP", "Impact_FreqRTCP" }) {
            Match m = Regex.Match(parameters, @"<GameParameter Name=""" + name + @"""[\s\S]*?</GameParameter>");
            Assert.That(m.Success, name);
            float min = float.Parse(Regex.Match(m.Value, @"Name=""Min"" Type=""Real64"" Value=""([^""]+)""").Groups[1].Value);
            float max = float.Parse(Regex.Match(m.Value, @"Name=""Max"" Type=""Real64"" Value=""([^""]+)""").Groups[1].Value);
            Assert.That(min, Is.LessThanOrEqualTo(30f), name + " min (values below are clamped)");
            Assert.That(max, Is.GreaterThanOrEqualTo(4000f), name + " max (values above are clamped)");
        }
    }
}
