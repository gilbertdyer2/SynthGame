using System;
using UnityEngine;

public enum EnvelopeShapeKind { Pluck, Pad, Swell }

public enum EnvelopeStage { Idle, Attack, Decay, Sustain, Release }

[Flags]
public enum StageMask { None = 0, Attack = 1, Decay = 2, Sustain = 4, Release = 8 }

// A shape is the run's "aspect": it decides how press/hold/release turn into hits.
// Damage values are tuned so every shape lands near the same baseline DPS when
// played as intended; shapes should differ in feel, not in raw power.
[Serializable]
public class EnvelopeShapeDef
{
    public EnvelopeShapeKind kind;
    public string displayName;
    [TextArea] public string description;

    [Header("Envelope (seconds / level)")]
    public float attack;
    public float decay;
    [Range(0, 1)] public float sustain;
    public float release;

    [Header("Hits")]
    [Tooltip("Hit fired when the attack peaks")]
    public float burstDamage;
    [Tooltip("Damage per second streamed while the note sounds, scaled by envelope level")]
    public float streamDamagePerSecond;
    public float streamRate;
    [Tooltip("Shot fired when the key is let go, scaled by charge (envelope level)")]
    public float releaseShotDamage;
    [Range(0, 1)] public float releaseShotMinCharge;
    public float releaseShotExponent = 1;

    [Tooltip("Replay the note as soon as it finishes while the key is held")]
    public bool retriggerWhileHeld;
    [Tooltip("Which stage notches rewards are allowed to push for this shape")]
    public StageMask upgradeable;

    public static EnvelopeShapeDef[] Defaults() {
        return new[] {
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Pluck,
                displayName = "Pluck",
                description = "",
                attack = 0.01f, decay = 0.24f, sustain = 0f, release = 0.05f,
                burstDamage = 12.5f,
                retriggerWhileHeld = true,
                upgradeable = StageMask.Decay,
            },
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Pad,
                displayName = "Pad",
                description = "",
                attack = 0.3f, decay = 0.2f, sustain = 0.7f, release = 0.4f,
                streamDamagePerSecond = 71.5f, streamRate = 12f,
                upgradeable = StageMask.Attack | StageMask.Sustain | StageMask.Release,
            },
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Swell,
                displayName = "Swell",
                description = "",
                attack = 0.8f, decay = 0f, sustain = 1f, release = 0.25f,
                releaseShotDamage = 41f, releaseShotMinCharge = 0.2f, releaseShotExponent = 1.5f,
                upgradeable = StageMask.Attack,
            },
        };
    }
}

// A shape with the patch's notch upgrades applied; this is what the runner plays
public struct EnvelopeParams
{
    public float attack, decay, sustain, release;
    public float burstDamage;
    public float streamDamagePerSecond, streamRate;
    public float releaseShotDamage, releaseShotMinCharge, releaseShotExponent;
    public bool retriggerWhileHeld;

    // A note with no sustain plays out fully even if the key is let go early
    public bool IsOneShot => sustain <= 0f;
}
