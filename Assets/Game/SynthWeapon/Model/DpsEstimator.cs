using System.Collections.Generic;

// Simulates "playing the shape as intended" against one target to estimate sustained DPS.
// Used by the rack HUD, the hotswap prompt and the balance tests. Modulators are held at their
// set notches, and every voice and echo is assumed to land (one big target up close).
public static class DpsEstimator
{
    public static float Estimate(PatchStats stats, SynthTuning tuning, float seconds = 10f, float dt = 1f / 60f) {
        bool sub = stats.Patch != null && stats.Patch.subOsc;
        float raw = SimulateRawDamage(stats.Envelope, stats.Layout, tuning, seconds, dt, sub) / seconds;
        ToneStats tone = stats.Tone;
        float expectedCrit = 1f + tone.critChance * (tuning.critMultiplier - 1f);
        return raw * tone.damageMultiplier * expectedCrit;
    }

    // Envelope + signal chain only, before tone multipliers
    public static float SimulateRawDamage(EnvelopeParams envelope, RackLayout layout, SynthTuning tuning,
                                          float seconds, float dt, bool subOsc = false) {
        var runner = new EnvelopeRunner(envelope);
        var events = new List<EnvelopeEvent>();
        var hits = new List<HitSpec>();
        bool chargeShape = envelope.releaseShotDamage > 0f;
        bool gate = true;
        float total = 0f;

        for (float t = 0f; t < seconds; t += dt) {
            if (chargeShape) {
                // Hold to full charge, let go for one frame, press again
                if (gate && runner.Stage == EnvelopeStage.Sustain)
                    gate = false;
                else if (!gate)
                    gate = true;
            }

            events.Clear();
            runner.Tick(dt, gate, events);
            if (events.Count == 0)
                continue;

            hits.Clear();
            foreach (var e in events)
                hits.Add(new HitSpec { source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level });
            SignalChain.Process(hits, layout, tuning);
            foreach (var hit in hits)
                total += hit.Damage;

            if (subOsc) {
                hits.Clear();
                foreach (var e in events) {
                    if (SubPlays(e, runner.Stage))
                        hits.Add(SubHit(e, tuning));
                }
                SignalChain.ProcessFirst(hits, layout, tuning);
                foreach (var hit in hits)
                    total += hit.Damage;
            }
        }
        return total;
    }

    // The sub-oscillator stops early: it doesn't keep streaming through a held note's release
    public static bool SubPlays(EnvelopeEvent e, EnvelopeStage stage) {
        return !(e.type == EnvelopeEventType.Stream && stage == EnvelopeStage.Release);
    }

    public static HitSpec SubHit(EnvelopeEvent e, SynthTuning tuning) {
        return new HitSpec {
            source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level * tuning.subLevel, isSub = true,
        };
    }
}
