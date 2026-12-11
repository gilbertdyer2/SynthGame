using System.Collections.Generic;
using UnityEngine;

// Signal Stages: everything the weapon puts into the world is one kind of object. A pool is a
// signal that doesn't move and hits every tick; an echo waits, then hits once where it is.
public enum SignalKind { Note, Pool, Echo }

// When a Spawn fires: when its signal hits something, when it ends, or on the music's beat
public enum SignalHook { Hit, End, Beat }

public struct HookSpec
{
    public SignalHook hook;
    // Layout device index of the Spawn module
    public int device;
    // Beat hooks fire every `division` beats
    public int division;
}

// A signal as the rack describes it, before it exists in the world. StageProgram fills these in;
// the runtime turns each into a note, pool or echo.
public class SignalSpec
{
    public SignalKind kind;
    // Stage depth: 0 is the played note, 1 its children, ...
    public int depth;
    // Has passed a Feedback module (it only loops once; children inherit this)
    public bool looped;

    // Notes and echoes: damage per hit. Pools: damage per tick.
    public float damage;
    // The part of `damage` a Distortion added (shown as its own number)
    public float bonus;
    // Damage of the played note this signal descends from (Compressor evens toward it)
    public float rootDamage;
    public float critChance;
    // Envelope level it was played at (visuals, sound)
    public float level = 1f;

    // Metres per second (0 = still)
    public float speed;
    public float range;
    public float radius;
    // Seconds (pools, echoes; notes use range)
    public float life;
    public int pierce;

    // Degrees per second a note turns (Spatial); still signals drift at `drift` m/s
    public float turn;
    public float drift;
    // Phaser: seek radius (m) and snaps per second
    public float seekRadius;
    public float seekRate;

    // Placement relative to where and which way it is launched: degrees off the heading, and
    // (forward, side) metres for still copies split by a Chorus
    public float angle;
    public Vector2 offset;
    // Seconds to wait before it acts (echoes)
    public float delay;
    // Arpeggiator notes fly at the nearest enemy (and don't spawn without one)
    public bool aimNearest;
    public bool isSplit;
    // Distortion: drawn rougher
    public bool harsh;
    // Semitones (Pitch); only colours the sound and trace
    public float pitchShift;

    // Hit effects (applied to whatever it hits)
    public float slowFactor = 1f;
    public float slowSeconds;
    public int decayTicks;
    public float decayShare;

    public List<HookSpec> hooks = new List<HookSpec>();

    public bool HasHook(SignalHook hook) {
        foreach (var h in hooks) {
            if (h.hook == hook)
                return true;
        }
        return false;
    }

    public SignalSpec Clone() {
        var copy = (SignalSpec)MemberwiseClone();
        copy.hooks = new List<HookSpec>(hooks);
        return copy;
    }
}
