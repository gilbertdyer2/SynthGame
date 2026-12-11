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
    [Tooltip("Release is a reload: a new note can't start until it has finished")]
    public bool releaseIsReload;
    [Tooltip("Bursts and charged shots scale with (attack + decay) / default, to this power, so a longer note hits harder per note")]
    public float damageFollowsLength;

    [Tooltip("Stretches this shape's attack, decay and release (and thins its stream): higher is a slower attack speed. Damage per note stays")]
    public float timeScale = 1f;

    [Header("Projectiles (x the global SynthTuning values; don't change damage)")]
    [Tooltip("x SynthTuning.projectileSpeed")]
    public float projectileSpeedScale = 1f;
    [Tooltip("x SynthTuning.baseRange (after the tone's range multiplier)")]
    public float rangeScale = 1f;
    [Tooltip("x projectile radius (visual and hit size)")]
    public float projectileSizeScale = 1f;

    [Header("Synth knobs")]
    [Tooltip("Envelope stages this shape exposes as synth knobs")]
    public StageMask knobs;
    public Vector2 attackRange = new Vector2(0.01f, 1f);
    public Vector2 decayRange = new Vector2(0.05f, 1f);
    public Vector2 sustainRange = new Vector2(0f, 1f);
    public Vector2 releaseRange = new Vector2(0.05f, 1.5f);

    public float DefaultLength => attack + decay;

    public static EnvelopeShapeDef[] Defaults() {
        return new[] {
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Pluck,
                displayName = "Pluck",
                description = "Tap or hold: every note is a sharp burst at the attack peak. Attack is wind-up, decay is cadence; longer notes hit harder.",
                attack = 0.01f, decay = 0.24f, sustain = 0f, release = 0.05f,
                burstDamage = 12.5f,
                retriggerWhileHeld = true,
                damageFollowsLength = 0.85f,
                knobs = StageMask.Attack | StageMask.Decay,
                attackRange = new Vector2(0.01f, 0.25f),
                decayRange = new Vector2(0.1f, 0.6f),
            },
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Pad,
                displayName = "Pad",
                description = "Hold to channel a stream: attack spins it up, decay is the opening surge, sustain the steady flow, release keeps it firing as it winds down.",
                attack = 0.3f, decay = 0.2f, sustain = 0.7f, release = 0.4f,
                streamDamagePerSecond = 71.5f, streamRate = 12f,
                knobs = StageMask.Attack | StageMask.Decay | StageMask.Sustain | StageMask.Release,
                attackRange = new Vector2(0.05f, 1f),
                decayRange = new Vector2(0.05f, 0.6f),
                sustainRange = new Vector2(0.4f, 1f),
                releaseRange = new Vector2(0.1f, 1.5f),
            },
            new EnvelopeShapeDef {
                kind = EnvelopeShapeKind.Swell,
                displayName = "Swell",
                description = "Hold to charge, release to fire; letting go early fires a weaker shot. Attack is charge time (longer hits harder), release is the reload.",
                attack = 0.8f, decay = 0f, sustain = 1f, release = 0.2f,
                releaseShotDamage = 51f, releaseShotMinCharge = 0.2f, releaseShotExponent = 1.5f,
                releaseIsReload = true,
                damageFollowsLength = 0.85f,
                knobs = StageMask.Attack | StageMask.Release,
                attackRange = new Vector2(0.3f, 2f),
                releaseRange = new Vector2(0.08f, 1f),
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
    public bool releaseIsReload;

    // A note with no sustain plays out fully even if the key is let go early
    public bool IsOneShot => sustain <= 0f;
}
