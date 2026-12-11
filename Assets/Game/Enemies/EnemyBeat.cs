using UnityEngine;

// Enemy quantize (a dev setting): with music playing, attacks land on the music's grid. An
// attack asks Fit for the time from now to the moment it lands (the hit, the shot, the slam)
// and gets back the time to the first grid line at least most of that wind-up away, so its
// telegraph fills exactly onto the beat; the attack's own timing stretches to match.
public static class EnemyBeat
{
    public static NoteValue Quantize = NoteValue.Off;

    // A wind-up may be squeezed to this fraction of its length to reach a line
    const float Squeeze = 0.8f;

    public static bool On => Quantize != NoteValue.Off && MusicConductor.Active != null && MusicConductor.Active.GridStepMs(Quantize) > 0;

    // Seconds from now to the moment the attack lands, moved onto the grid
    public static float Fit(float secondsToHit) {
        if (!On || secondsToHit <= 0f)
            return secondsToHit;
        return Mathf.Max(secondsToHit * Squeeze, MusicConductor.Active.SecondsToLine(Quantize, secondsToHit * Squeeze));
    }
}
