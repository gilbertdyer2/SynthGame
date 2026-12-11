using UnityEngine;

// Headless runs (tests, scene builders, screenshots) stay silent: batch mode mutes Unity's audio
// output, so the backing tracks played as Unity clips don't come out of the speakers while the
// editor is used for something else. Wwise voices are muted by the tests (SynthAudio.Muted).
public static class BatchAudio
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void MuteInBatchMode() {
        if (Application.isBatchMode)
            AudioListener.volume = 0f;
    }
}
