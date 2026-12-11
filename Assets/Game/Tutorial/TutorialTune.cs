using System.Collections.Generic;
using UnityEngine;

// What the music box sings: phrases made from the notes of the melody the synth follows, so its
// tune and the player's notes belong together. The scale is the melody's own set of pitches
// (rooted on the one it uses most); without a melody it is A minor pentatonic. The call is the
// motif without its last note, which is the note the box waits for the player to play.
public class TutorialTune
{
    static readonly int[] Fallback = { 0, 3, 5, 7, 10 };
    static readonly int[] Motif = { 0, 2, 1, 3, 4 };

    readonly List<int> scale = new List<int>();
    int root = 69;

    public TutorialTune(MelodyTrack melody = null) {
        var counts = new int[12];
        int total = 0;
        if (melody != null) {
            foreach (MelodyNote n in melody.notes) {
                counts[((n.midiNote % 12) + 12) % 12]++;
                total++;
            }
        }
        if (total < 4) {
            scale.AddRange(Fallback);
            return;
        }
        int best = 0;
        for (int i = 1; i < 12; i++) {
            if (counts[i] > counts[best]) best = i;
        }
        // the root in the octave above middle C
        root = 60 + best;
        for (int i = 0; i < 12; i++) {
            if (counts[(best + i) % 12] > 0) scale.Add(i);
        }
        if (scale.Count < 3) {
            scale.Clear();
            scale.AddRange(Fallback);
        }
    }

    // The pitch of a scale degree (degrees past the top wrap into the next octave)
    public float Degree(int degree) {
        int n = scale.Count, octave = Mathf.FloorToInt(degree / (float)n), step = ((degree % n) + n) % n;
        return MelodyTrack.MidiToHz(root + scale[step] + 12 * octave);
    }

    public float Root => Degree(0);
    // A triad on the root from the scale's own notes (the workshop's three bells)
    public float[] Triad() => new[] { Degree(0), Degree(Mathf.Min(2, scale.Count - 1)), Degree(Mathf.Min(4, scale.Count)) };

    List<float> Notes(IList<int> degrees, int count) {
        var list = new List<float>();
        for (int i = 0; i < count && i < degrees.Count; i++) list.Add(Degree(degrees[i]));
        return list;
    }

    // The motif, and the motif one note short
    public List<float> Whole() => Notes(Motif, Motif.Length);
    public List<float> Call() => Notes(Motif, Motif.Length - 1);
    // The note that finishes the call
    public float Answer => Degree(Motif[Motif.Length - 1]);

    // A quick run up the scale
    public List<float> Joy() {
        var list = new List<float>();
        for (int i = 0; i < 6; i++) list.Add(Degree(i + (i > 3 ? 1 : 0)));
        return list;
    }

    // Two low notes, close together
    public List<float> Fear() => new List<float> { Degree(-scale.Count + 1), Degree(-scale.Count), Degree(-scale.Count + 1) };

    public List<float> Random(int count) {
        var list = new List<float>();
        int at = UnityEngine.Random.Range(0, scale.Count);
        for (int i = 0; i < count; i++) {
            list.Add(Degree(at));
            at += UnityEngine.Random.Range(-2, 3);
            at = Mathf.Clamp(at, -1, scale.Count + 3);
        }
        return list;
    }
}
