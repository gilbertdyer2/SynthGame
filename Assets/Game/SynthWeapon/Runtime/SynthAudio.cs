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
    static AkSegmentInfo segmentInfo;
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

    public static void ApplyVoice(string prefix, GameObject target, VoiceSettings voice, float pitchHz) {
        if (!Ready)
            return;
        Set(prefix, "_FreqRTCP", pitchHz, target);
        Set(prefix, "_Osc1_Waveform", WaveformInfo.RtpcValue(voice.osc1), target);
        Set(prefix, "_Osc2_Waveform", WaveformInfo.RtpcValue(voice.osc2), target);
        Set(prefix, "_Osc1_Fine", FineCenter, target);
        Set(prefix, "_Osc2_Fine", FineCenter + voice.detuneCents, target);
        Set(prefix, "_Osc1_PWM", voice.pulseWidth, target);
        Set(prefix, "_Osc2_PWM", voice.pulseWidth, target);
        Set(prefix, "_Osc1_Volume", OscVolume, target);
        Set(prefix, "_Osc2_Volume", OscVolume, target);
        // FM is not a patch parameter yet; keep it off so a sine stays pure
        Set(prefix, "_FreqModMix", 0f, target);
    }

    // Every synth voice (held note, flying notes, impacts) is scaled by the synth volume setting
    public static void SetVolume(string prefix, GameObject target, float level01) {
        if (!Ready)
            return;
        Set(prefix, "_VolumeRTCP", Mathf.Clamp01(level01) * GameSettings.SynthVolume * 100f, target);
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

    // Starts a music event so its play position can be read back (the melody's clock).
    // Wwise drops the position flag when there is no callback, hence onEnd.
    public static uint PlayMusic(string eventName, GameObject target, Action onEnd) {
        if (!Ready || string.IsNullOrEmpty(eventName))
            return 0;
        return AkSoundEngine.PostEvent(eventName, target, (uint)AkCallbackType.AK_EnableGetMusicPlayPosition,
            (cookie, type, info) => { if (type == AkCallbackType.AK_EndOfEvent) onEnd?.Invoke(); }, null);
    }

    public static void StopPlaying(uint playingId, int fadeMs) {
        if (Ready && playingId != 0)
            AkSoundEngine.StopPlayingID(playingId, fadeMs);
    }

    // Position of the playing music segment in ms from its entry cue (negative in the pre-entry)
    public static bool TryGetMusicPosition(uint playingId, out double ms) {
        ms = 0;
        if (!Ready || playingId == 0)
            return false;
        segmentInfo = segmentInfo ?? new AkSegmentInfo();
        if (AkSoundEngine.GetPlayingSegmentInfo(playingId, segmentInfo, true) != AKRESULT.AK_Success)
            return false;
        // No segment is active between segments (all durations are zero)
        if (segmentInfo.iActiveDuration <= 0)
            return false;
        ms = segmentInfo.iCurrentPosition;
        return true;
    }

    // The Impact synth's built-in envelope decays to silence but its voice never ends,
    // so each impact is stopped explicitly (and rate limited per target)
    public static void PlayImpact(GameObject target, VoiceSettings voice, float level, MonoBehaviour runner) {
        if (!Ready || target == null || runner == null)
            return;

        int id = target.GetInstanceID();
        if (lastImpactTime.TryGetValue(id, out float last) && Time.time - last < ImpactMinInterval)
            return;
        lastImpactTime[id] = Time.time;

        // Lower and detuned compared to the voice, as in the original Projectile impact
        ApplyVoice(ImpactPrefix, target, voice, voice.pitchHz * 0.5f);
        Set(ImpactPrefix, "_Osc1_Fine", FineCenter - 1200f, target);
        SetVolume(ImpactPrefix, target, 0.5f + 0.25f * level);

        uint playingId = AkSoundEngine.PostEvent("Impact_Play", target);
        if (playingId != 0)
            runner.StartCoroutine(StopAfter(playingId, ImpactSeconds));
    }

    static System.Collections.IEnumerator StopAfter(uint playingId, float seconds, int fadeMs = 30) {
        yield return new WaitForSeconds(seconds);
        if (Ready)
            AkSoundEngine.StopPlayingID(playingId, fadeMs);
    }

    // Hit echo (HitEcho): the flying-note synth again at another pitch, stopped after `seconds`.
    // It plays on a few emitters of its own, because RTPCs are per game object and the impact
    // already uses the target's.
    const int EchoEmitters = 6;
    static GameObject[] echoEmitters;
    static readonly uint[] echoIds = new uint[EchoEmitters];
    static int nextEcho;
    static readonly Dictionary<int, float> lastEchoTime = new Dictionary<int, float>();

    public static void PlayEcho(GameObject target, Vector3 position, VoiceSettings voice, float pitchHz, float level01, float seconds, MonoBehaviour runner) {
        if (!Ready || target == null || runner == null)
            return;
        int id = target.GetInstanceID();
        if (lastEchoTime.TryGetValue(id, out float last) && Time.time - last < ImpactMinInterval)
            return;
        lastEchoTime[id] = Time.time;

        if (echoEmitters == null)
            echoEmitters = new GameObject[EchoEmitters];
        int i = nextEcho;
        nextEcho = (nextEcho + 1) % EchoEmitters;
        if (echoEmitters[i] == null) {
            echoEmitters[i] = new GameObject("SynthEcho" + i);
            UnityEngine.Object.DontDestroyOnLoad(echoEmitters[i]);
        }
        GameObject emitter = echoEmitters[i];
        emitter.transform.position = position;
        if (echoIds[i] != 0)
            AkSoundEngine.StopPlayingID(echoIds[i], 20);
        ApplyVoice(ProjectilePrefix, emitter, voice, pitchHz);
        SetVolume(ProjectilePrefix, emitter, level01);
        echoIds[i] = AkSoundEngine.PostEvent("Projectile_Play", emitter);
        if (echoIds[i] != 0)
            runner.StartCoroutine(StopAfter(echoIds[i], seconds, 80));
    }

    // Puts an effect ShareSet (or nothing, for null) into a rack slot bus. Returns false on failure.
    public static bool SetSlotEffect(int slot, string shareSet) {
        if (!Ready)
            return false;
        uint id = string.IsNullOrEmpty(shareSet) ? 0u : AkSoundEngine.GetIDFromString(shareSet);
        return AkSoundEngine.SetBusEffect("FX_Slot" + slot, 0, id) == AKRESULT.AK_Success;
    }

    // The rack busses carry only the player's sounds, so their knob RTPCs are global
    public static void SetRackKnob(int slot, int knob, float value0to100) {
        if (!Ready)
            return;
        AkSoundEngine.SetRTPCValue("FX_S" + slot + "_K" + knob, value0to100);
    }

    static void Set(string prefix, string param, float value, GameObject target) {
        AkSoundEngine.SetRTPCValue(prefix + param, value, target);
    }
}
