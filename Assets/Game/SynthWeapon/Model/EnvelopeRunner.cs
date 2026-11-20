using System.Collections.Generic;
using UnityEngine;

public enum EnvelopeEventType { Burst, Stream, ReleaseShot }

public struct EnvelopeEvent
{
    public EnvelopeEventType type;
    public float damageAtFullLevel;
    public float level;
}

// Plays an ADSR envelope from a single key (the attack button) and reports the hits it
// produces. This owns the envelope clock; audio just follows Level, so sound and damage
// can't drift apart. Pure C# so it can be simulated in tests.
public class EnvelopeRunner
{
    const float MinStageTime = 0.0001f;

    public EnvelopeParams Params { get; set; }
    public EnvelopeStage Stage { get; private set; } = EnvelopeStage.Idle;
    public float Level { get; private set; }
    // Seconds spent in the current stage
    public float StageTime { get; private set; }
    // Seconds since the current note started
    public float NoteTime { get; private set; }
    // Notes started so far (press, retrigger or reload); changes exactly when a new note begins
    public int NoteCount { get; private set; }

    bool gateWasHeld;
    bool retriggerQueued;
    float releaseStartLevel;
    float streamClock;
    int stageVersion;

    public EnvelopeRunner(EnvelopeParams envelopeParams) {
        Params = envelopeParams;
    }

    public void Reset() {
        SetStage(EnvelopeStage.Idle);
        Level = 0f;
        NoteTime = 0f;
        gateWasHeld = false;
        retriggerQueued = false;
        streamClock = 0f;
    }

    public void Tick(float dt, bool gateHeld, List<EnvelopeEvent> events) {
        bool pressed = gateHeld && !gateWasHeld;
        bool letGo = !gateHeld && gateWasHeld;
        gateWasHeld = gateHeld;

        if (pressed)
            OnPress();
        if (letGo)
            OnLetGo(events);

        float remaining = dt;
        // Each pass consumes time up to the next stage boundary so that events
        // (e.g. the burst at the attack peak) land on the right frame
        for (int guard = 0; remaining > 0f && guard < 16; guard++) {
            remaining = Advance(remaining, gateHeld, events);
        }
    }

    void OnPress() {
        if (Stage == EnvelopeStage.Idle || (Stage == EnvelopeStage.Release && !Params.releaseIsReload)) {
            StartNote();
        }
        else if (Params.retriggerWhileHeld) {
            // A tap during a one-shot note is buffered rather than cutting the note short,
            // so tapping is never faster than holding
            retriggerQueued = true;
        }
    }

    void OnLetGo(List<EnvelopeEvent> events) {
        if (Stage == EnvelopeStage.Idle || Stage == EnvelopeStage.Release)
            return;
        // One-shot notes ring out on their own
        if (Params.IsOneShot)
            return;

        if (Params.releaseShotDamage > 0f && Level >= Params.releaseShotMinCharge) {
            float charge = Level;
            events.Add(new EnvelopeEvent {
                type = EnvelopeEventType.ReleaseShot,
                // damage = full * charge^exponent, with charge kept as the level so
                // modules can reshape it
                damageAtFullLevel = Params.releaseShotDamage * Mathf.Pow(charge, Params.releaseShotExponent - 1f),
                level = charge,
            });
        }
        EnterRelease();
    }

    void StartNote() {
        NoteCount++;
        SetStage(EnvelopeStage.Attack);
        Level = 0f;
        NoteTime = 0f;
        streamClock = 0f;
        retriggerQueued = false;
    }

    void SetStage(EnvelopeStage stage) {
        Stage = stage;
        StageTime = 0f;
        stageVersion++;
    }

    void EnterRelease() {
        SetStage(EnvelopeStage.Release);
        releaseStartLevel = Level;
    }

    void FinishNote(bool gateHeld) {
        if (Params.retriggerWhileHeld && (gateHeld || retriggerQueued)) {
            StartNote();
        }
        else {
            SetStage(EnvelopeStage.Idle);
            Level = 0f;
        }
    }

    // Advances within the current stage and returns the time left over after a stage change
    float Advance(float dt, bool gateHeld, List<EnvelopeEvent> events) {
        float step = dt;
        int versionBefore = stageVersion;
        switch (Stage) {
            case EnvelopeStage.Idle:
                return 0f;

            case EnvelopeStage.Attack: {
                float rate = 1f / Mathf.Max(Params.attack, MinStageTime);
                bool peaked = Ramp(ref step, 1f, rate);
                Stream(step, events);
                if (peaked) {
                    if (Params.burstDamage > 0f) {
                        events.Add(new EnvelopeEvent {
                            type = EnvelopeEventType.Burst,
                            damageAtFullLevel = Params.burstDamage,
                            level = 1f,
                        });
                    }
                    SetStage(Params.sustain < 1f ? EnvelopeStage.Decay : EnvelopeStage.Sustain);
                }
                break;
            }

            case EnvelopeStage.Decay: {
                float rate = (1f - Params.sustain) / Mathf.Max(Params.decay, MinStageTime);
                bool settled = Ramp(ref step, Params.sustain, rate);
                Stream(step, events);
                if (settled) {
                    if (Params.IsOneShot)
                        FinishNote(gateHeld);
                    else
                        SetStage(EnvelopeStage.Sustain);
                }
                break;
            }

            case EnvelopeStage.Sustain:
                Level = Params.sustain;
                Stream(step, events);
                break;

            case EnvelopeStage.Release: {
                float rate = releaseStartLevel / Mathf.Max(Params.release, MinStageTime);
                bool silent = Ramp(ref step, 0f, rate);
                Stream(step, events);
                if (silent) {
                    // A reload finishing with the key held starts the next note straight away
                    if (Params.releaseIsReload && gateHeld)
                        StartNote();
                    else
                        FinishNote(false);
                }
                break;
            }
        }

        NoteTime += step;
        if (stageVersion == versionBefore)
            StageTime += step;
        return dt - step;
    }

    // Moves Level toward target at rate (per second) for up to step seconds. If the target is
    // reached, step is shortened to the time it took and Level snaps exactly onto the target.
    bool Ramp(ref float step, float target, float rate) {
        float distance = Mathf.Abs(target - Level);
        if (rate <= 0f || distance <= rate * step) {
            step = rate > 0f ? distance / rate : 0f;
            Level = target;
            return true;
        }
        Level += Mathf.Sign(target - Level) * rate * step;
        return false;
    }

    void Stream(float dt, List<EnvelopeEvent> events) {
        if (Params.streamDamagePerSecond <= 0f || Params.streamRate <= 0f)
            return;

        streamClock += dt;
        float interval = 1f / Params.streamRate;
        while (streamClock >= interval) {
            streamClock -= interval;
            events.Add(new EnvelopeEvent {
                type = EnvelopeEventType.Stream,
                damageAtFullLevel = Params.streamDamagePerSecond / Params.streamRate,
                level = Level,
            });
        }
    }
}
