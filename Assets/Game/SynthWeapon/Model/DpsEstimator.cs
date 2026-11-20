using System.Collections.Generic;

// Simulates "playing the shape as intended" against one target to estimate sustained DPS.
// Used by the rack HUD preview and by the balance tests. LFOs are held at their base values.
public static class DpsEstimator
{
    public static float Estimate(PatchStats stats, SynthTuning tuning, float seconds = 10f, float dt = 1f / 60f) {
        float raw = SimulateRawDamage(stats.Envelope, stats.Layout, tuning, seconds, dt) / seconds;
        ToneStats tone = stats.Tone;
        float expectedCrit = 1f + tone.critChance * (tuning.critMultiplier - 1f);
        return raw * tone.damageMultiplier * expectedCrit;
    }

    // Envelope + signal chain only, before tone multipliers
    public static float SimulateRawDamage(EnvelopeParams envelope, RackLayout layout, SynthTuning tuning,
                                          float seconds, float dt) {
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
            foreach (var e in events) {
                hits.Add(new HitSpec { source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level });
            }
            SignalChain.Process(hits, layout, tuning);
            foreach (var hit in hits) {
                total += hit.Damage;
            }
        }
        return total;
    }
}
