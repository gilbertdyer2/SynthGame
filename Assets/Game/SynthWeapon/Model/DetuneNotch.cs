// Gameplay-facing detune between the two oscillators, snapped to notches.
// Values are chosen to walk up the Plomp-Levelt roughness curve (see ToneModel).
public enum DetuneNotch { Clean, Chorus, Beating, Rough, Clash }

public static class DetuneInfo
{
    public static readonly float[] Cents = { 0f, 6f, 18f, 40f, 90f };

    public static float ToCents(DetuneNotch notch) {
        return Cents[(int)notch];
    }
}
