using System;
using UnityEngine;

// Hit echo (a dev option, F1 > Sound): when a note lands it also replays the synth some octaves
// up or down from the note that hit, on top of the impact sound (SoundSettings has the toggle,
// octaves, volume and length).
public static class HitEcho
{
    // Asked for (pitch in Hz), also when the sound engine is off: tests
    public static event Action<float> Played;

    public static void Play(GameObject target, Vector2 point, VoiceSettings voice, float level, MonoBehaviour runner) {
        if (!SoundSettings.HitEcho || target == null)
            return;
        float hz = voice.pitchHz * Mathf.Pow(2f, SoundSettings.HitEchoOctaves);
        Played?.Invoke(hz);
        float volume = SoundSettings.HitEchoVolume * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(level));
        SynthAudio.PlayEcho(target, View.Lift(point, View.ShotHeight), voice, hz, volume, SoundSettings.HitEchoSeconds, runner);
    }
}
