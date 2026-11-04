using System;
using System.Collections.Generic;
using UnityEngine;

// Thin wrapper over the Wwise calls the synth weapon makes. All RTPCs are set on a
// specific game object so several voices with different patches can play at once
// (the old Synth.setProjectile/setImpact used global RTPCs that overwrite each other).
public static class SynthAudio
{
    // Same RTPC families that exist in the Wwise project: Synth_*, Projectile_*, Impact_*
    public const string VoicePrefix = "Synth";
    public const string ProjectilePrefix = "Projectile";
    public const string ImpactPrefix = "Impact";

    // Fine RTPCs are cents offset by 7200 (7200 = no detune)
    const float FineCenter = 7200f;
    const float OscVolume = 50f;
    const float ImpactSeconds = 0.25f;
    const float ImpactMinInterval = 0.08f;

    static bool unavailable;
    static readonly Dictionary<int, float> lastImpactTime = new Dictionary<int, float>();

    // Lets tests run the weapon without touching the sound engine
    public static bool Muted { get; set; }

    public static bool Ready {
        get {
            if (unavailable || Muted)
                return false;
            try {
                return AkSoundEngine.IsInitialized();
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is TypeInitializationException) {
                // e.g. batchmode / tests without the native plugin
                unavailable = true;
                return false;
            }
        }
    }

    public static void ApplyPatch(string prefix, GameObject target, SynthPatch patch, float pitchHz) {
        if (!Ready)
            return;
        Set(prefix, "_FreqRTCP", pitchHz, target);
        Set(prefix, "_Osc1_Waveform", WaveformInfo.RtpcValue(patch.waveform), target);
        Set(prefix, "_Osc2_Waveform", WaveformInfo.RtpcValue(patch.LayerWaveform), target);
        Set(prefix, "_Osc1_Fine", FineCenter, target);
        Set(prefix, "_Osc2_Fine", FineCenter + DetuneInfo.ToCents(patch.detune), target);
        Set(prefix, "_Osc1_PWM", patch.pulseWidth, target);
        Set(prefix, "_Osc2_PWM", patch.pulseWidth, target);
        Set(prefix, "_Osc1_Volume", OscVolume, target);
        Set(prefix, "_Osc2_Volume", OscVolume, target);
        // FM is not a patch parameter yet; keep it off so a sine stays pure
        Set(prefix, "_FreqModMix", 0f, target);
    }

    public static void SetVolume(string prefix, GameObject target, float level01) {
        if (!Ready)
            return;
        Set(prefix, "_VolumeRTCP", Mathf.Clamp01(level01) * 100f, target);
    }

    public static void SetPitch(string prefix, GameObject target, float pitchHz) {
        if (!Ready)
            return;
        Set(prefix, "_FreqRTCP", pitchHz, target);
    }

    public static uint Post(string eventName, GameObject target) {
        if (!Ready)
            return 0;
        return AkSoundEngine.PostEvent(eventName, target);
    }

    // The Impact synth's built-in envelope decays to silence but its voice never ends,
    // so each impact is stopped explicitly (and rate limited per target)
    public static void PlayImpact(GameObject target, SynthPatch patch, float level, MonoBehaviour runner) {
        if (!Ready || target == null || runner == null)
            return;

        int id = target.GetInstanceID();
        if (lastImpactTime.TryGetValue(id, out float last) && Time.time - last < ImpactMinInterval)
            return;
        lastImpactTime[id] = Time.time;

        // Lower and detuned compared to the voice, as in the original Projectile impact
        ApplyPatch(ImpactPrefix, target, patch, patch.pitchHz * 0.5f);
        Set(ImpactPrefix, "_Osc1_Fine", FineCenter - 1200f, target);
        SetVolume(ImpactPrefix, target, 0.5f + 0.25f * level);

        uint playingId = AkSoundEngine.PostEvent("Impact_Play", target);
        if (playingId != 0)
            runner.StartCoroutine(StopAfter(playingId, ImpactSeconds));
    }

    static System.Collections.IEnumerator StopAfter(uint playingId, float seconds) {
        yield return new WaitForSeconds(seconds);
        if (Ready)
            AkSoundEngine.StopPlayingID(playingId, 30);
    }

    static void Set(string prefix, string param, float value, GameObject target) {
        AkSoundEngine.SetRTPCValue(prefix + param, value, target);
    }
}
