using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Projectile Instantiation and Impact Behavior + Audio Calls
public class Projectile : MonoBehaviour
{
    // Lifetime in seconds
    public float lifeTime = 3;
    public float damage;
    public Synth projectileSynth {get; set;}
    public void Initialize()
    {
        // If initialized with synth, set projectileSynth params and play
        if (projectileSynth != null) {
            projectileSynth.setProjectile();
            AkSoundEngine.PostEvent("Projectile_Play", gameObject);
        }
        
        // Destroy after lifetime
        Destroy(gameObject, lifeTime);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        // Set impactSynth params and play
        if (projectileSynth != null) {
            projectileSynth.setImpact();
            // Impact effect - lower, adjust fine val
            AkSoundEngine.SetRTPCValue("Impact_FreqRTCP", projectileSynth.Synth_Freq / 2);
            AkSoundEngine.SetRTPCValue("Impact_Osc1_Fine", projectileSynth.Osc1_Fine - 1200);
            
            AkSoundEngine.SetRTPCValue("Impact_VolumeRTCP", 75);
            AkSoundEngine.PostEvent("Impact_Play", gameObject);
        }
        
        // Damage object that was hit, if applicable
        // Destroy(collision.gameObject);
        
        Destroy(gameObject);
    }

    void OnDestroy() {
        // Stop playback of synth
        if (projectileSynth != null) {
            AkSoundEngine.PostEvent("Projectile_Stop", gameObject);
        }
        
    }
}
