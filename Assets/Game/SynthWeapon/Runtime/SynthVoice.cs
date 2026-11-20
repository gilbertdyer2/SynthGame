using UnityEngine;

// The weapon's held note: one sustained Wwise Synth One voice whose volume follows the
// gameplay envelope every frame, and whose oscillator settings follow the patch's live
// knob values (so LFOs on detune / pulse width / pitch are audible).
public class SynthVoice : MonoBehaviour
{
    [SerializeField] string playEvent = "Synth_Play";
    [SerializeField] string stopEvent = "Synth_Stop";
    [Tooltip("Overall voice volume (0-1) at envelope level 1")]
    [SerializeField] float masterLevel = 0.8f;
    [Tooltip("Keep the voice alive this long after the envelope goes idle to avoid restart clicks")]
    [SerializeField] float idleStopDelay = 0.3f;

    VoiceSettings voice;
    bool hasVoice;
    bool playing;
    float idleTime;

    public void ApplyPatch(VoiceSettings settings) {
        voice = settings;
        hasVoice = true;
        SynthAudio.ApplyVoice(SynthAudio.VoicePrefix, gameObject, voice, voice.pitchHz);
    }

    public void Follow(EnvelopeStage stage, float level, VoiceSettings settings, float pitchCents) {
        if (!hasVoice)
            return;

        bool changed = !settings.Equals(voice);
        voice = settings;

        if (stage != EnvelopeStage.Idle) {
            idleTime = 0f;
            if (!playing) {
                // Re-send the patch: Wwise may not have been ready when it was first applied
                SynthAudio.ApplyVoice(SynthAudio.VoicePrefix, gameObject, voice, voice.pitchHz);
                SynthAudio.SetVolume(SynthAudio.VoicePrefix, gameObject, 0f);
                playing = SynthAudio.Post(playEvent, gameObject) != 0;
                changed = false;
            }
        }
        else if (playing) {
            idleTime += Time.deltaTime;
            if (idleTime >= idleStopDelay)
                Stop();
        }

        if (playing) {
            if (changed)
                SynthAudio.ApplyVoice(SynthAudio.VoicePrefix, gameObject, voice, voice.pitchHz);
            SynthAudio.SetVolume(SynthAudio.VoicePrefix, gameObject, level * masterLevel);
            SynthAudio.SetPitch(SynthAudio.VoicePrefix, gameObject, voice.pitchHz * Mathf.Pow(2f, pitchCents / 1200f));
        }
    }

    void Stop() {
        SynthAudio.Post(stopEvent, gameObject);
        playing = false;
    }

    void OnDisable() {
        if (playing)
            Stop();
    }
}
