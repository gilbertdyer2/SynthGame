using UnityEngine;

// The weapon's held note: one sustained Wwise Synth One voice whose volume follows the
// gameplay envelope every frame.
public class SynthVoice : MonoBehaviour
{
    [SerializeField] string playEvent = "Synth_Play";
    [SerializeField] string stopEvent = "Synth_Stop";
    [Tooltip("Overall voice volume (0-1) at envelope level 1")]
    [SerializeField] float masterLevel = 0.8f;
    [Tooltip("Keep the voice alive this long after the envelope goes idle to avoid restart clicks")]
    [SerializeField] float idleStopDelay = 0.3f;

    SynthPatch patch;
    bool playing;
    float idleTime;

    public void ApplyPatch(SynthPatch newPatch) {
        patch = newPatch;
        SynthAudio.ApplyPatch(SynthAudio.VoicePrefix, gameObject, patch, patch.pitchHz);
    }

    public void Follow(EnvelopeStage stage, float level, float pitchCents) {
        if (patch == null)
            return;

        if (stage != EnvelopeStage.Idle) {
            idleTime = 0f;
            if (!playing) {
                // Re-send the patch: Wwise may not have been ready when it was first applied
                SynthAudio.ApplyPatch(SynthAudio.VoicePrefix, gameObject, patch, patch.pitchHz);
                SynthAudio.SetVolume(SynthAudio.VoicePrefix, gameObject, 0f);
                playing = SynthAudio.Post(playEvent, gameObject) != 0;
            }
        }
        else if (playing) {
            idleTime += Time.deltaTime;
            if (idleTime >= idleStopDelay)
                Stop();
        }

        if (playing) {
            SynthAudio.SetVolume(SynthAudio.VoicePrefix, gameObject, level * masterLevel);
            SynthAudio.SetPitch(SynthAudio.VoicePrefix, gameObject, patch.pitchHz * Mathf.Pow(2f, pitchCents / 1200f));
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
