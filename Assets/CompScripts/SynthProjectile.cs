using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SynthProjectile : ProjectileBehavior
{
    public Synth projectileSynth {get; set;}

    public void Initialize()
    {
        // If initialized with synth, set projectileSynth params and play
        if (projectileSynth != null) {
            projectileSynth.setProjectile();
            AkSoundEngine.PostEvent("Projectile_Play", gameObject);
        }
        
        // Destroy after lifetime
        // Destroy(gameObject, lifeTime);
    }
}
