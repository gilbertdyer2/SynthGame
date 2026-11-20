// Named reference points for the synth's Detune knob (cents between the oscillators).
// Values walk up the Plomp-Levelt roughness curve (see ToneModel); the top one is the
// knob's maximum and ToneModel's roughness normaliser.
public enum DetuneNotch { Clean, Chorus, Beating, Rough, Clash }

public static class DetuneInfo
{
    public static readonly float[] Cents = { 0f, 6f, 18f, 40f, 90f };

    public static float ToCents(DetuneNotch notch) {
        return Cents[(int)notch];
    }
}
