using UnityEngine;
using static ActorDraw;

// A checkpoint sentry (the tutorial's bridge): a squat organ pipe on a block, lying level and
// aimed down the deck. Its mouth glows as it draws breath (`charge`) and the pipe kicks back
// when it fires (`recoil`). Asleep, the glow is gone and the pipe sags.
public class SentryPipeRig : ActorRig
{
    // 0..1: the breath it is drawing (the glow at its mouth grows)
    [System.NonSerialized] public float charge;
    // 1 at the shot, easing back to 0
    [System.NonSerialized] public float recoil;
    [System.NonSerialized] public bool asleep;

    public const float MuzzleHeight = 0.5f, MuzzleForward = 0.42f;

    protected override void Model(ActorDraw d) {
        d.Push();
        if (d.Part("Base")) {
            d.Push(); d.T(0f, 0f, 0.09f); d.Box(0.36f, 0.36f, 0.18f, ActorMat.Iron); d.Pop();
            d.Tube(V(0f, 0f, 0.18f), V(0f, 0f, 0.42f), 0.07f, ActorMat.BrassDark);
        }
        d.Push();
        d.T(0f, -0.1f * recoil, MuzzleHeight);
        d.RX(asleep ? -0.28f : 0f);
        if (d.Part("Pipe")) {
            d.Tube(V(0f, -0.26f, 0f), V(0f, 0.3f, 0f), 0.1f, ActorMat.Brass, 1);
            // the pipe's lip and its flared mouth
            d.Push(); d.T(0f, 0.08f, 0.1f); d.Box(0.15f, 0.03f, 0.05f, ActorMat.BrassDark); d.Pop();
            d.Push(); d.T(0f, 0.28f, 0f); d.RX(-Mathf.PI / 2f); d.Bell(0.14f, 0.1f, 0.16f, ActorMat.Brass, 2.5f); d.Pop();
        }
        d.T(0f, MuzzleForward - 0.04f, 0f);
        d.S(0.5f + 0.9f * Mathf.Clamp01(charge));
        if (d.Part("Glow", -1, charge > 0.04f && !asleep))
            d.Ball(0.085f, ActorMat.Glow);
        d.Pop();
        d.Pop();
    }
}
