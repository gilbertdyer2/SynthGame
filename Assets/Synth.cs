using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Use for default flute, etc?
// public struct SynthParameters
// {
//     public float synth_freq { get; set; }
//     public float osc1_volume { get; set; }
//     public float osc2_volume { get; set; }
//     public string osc1_waveform { get; set; }
//     public string osc2_waveform { get; set; }
//     public float osc1_fine { get; set; }
//     public float osc2_fine { get; set; }
//     public float osc1_PWM { get; set; }
//     public float osc2_PWM { get; set; }
//     public float synth_FM { get; set; }
// }

public class Synth
{
    // Frequency, 50-1000
    public float Synth_Freq { get; set;}
    
    // Volume, 0: -96db, 50: -6db, 100: 0db,
    public float Osc1_Volume { get; set;}
    public float Osc2_Volume { get; set;}

    // Passed in as String, converted to f: 0-Sin, 25-Tri, 50-Square, 75-Saw
    public float Osc1_Waveform { get; set;}
    public float Osc2_Waveform { get; set;}

    // Fine, 0-14400, 0: -7200 fine, 7200: 0 fine, 100: 7200 fine
    public float Osc1_Fine { get; set;}
    public float Osc2_Fine { get; set;}

    // Pulse-Width Mod, 0-100
    public float Osc1_PWM { get; set;}
    public float Osc2_PWM { get; set;}

    // Freq Mod amount, 0-100
    public float Synth_FM { get; set;}
    

    // Weapon values e.g. Damage
    public float damage;


    public Synth(float synth_freq, float osc1_volume, float osc2_volume,
                string osc1_waveform, string osc2_waveform, 
                float osc1_fine, float osc2_fine,
                float osc1_PWM, float osc2_PWM, 
                float synth_FM) {

        Synth_Freq = synth_freq;
        Osc1_Volume = osc1_volume;
        Osc2_Volume = osc2_volume;
        Osc1_Fine = osc1_fine;
        Osc2_Fine = osc2_fine;
        Osc1_PWM = osc1_PWM;
        Osc2_PWM = osc2_PWM;
        Synth_FM = synth_FM;

        // Handle waveforms as strings (mainly redundant, and for string readability)
        Osc1_Waveform = stringToWave(osc1_waveform);
        Osc2_Waveform = stringToWave(osc2_waveform);
    }

    // *Passthrough of Synth -> Projectile -> Impact is handled elsewhere
    // So, only required to change base Synth
    //  - Currently a switch case mess, but dynamic solutions may cause Wwise to throw errors?
    public void SetRTPCValue(string RTPCName, float value) {
        switch(RTPCName) {
            case "Freq":
                Synth_Freq = value;
                AkSoundEngine.SetRTPCValue("Synth_FreqRTCP", Synth_Freq);
                return;
            case "Osc1_Volume":
                Osc1_Volume = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc1_Volume", Osc1_Volume);
                return;
            case "Osc2_Volume":
                Osc2_Volume = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc2_Volume", Osc2_Volume);
                return;
            case "Osc1_Waveform":
                Osc1_Waveform = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc1_Waveform", Osc1_Waveform);
                return;
            case "Osc2_Waveform":
                Osc2_Waveform = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc2_Waveform", Osc2_Waveform);
                return;
            case "Osc1_Fine":
                Osc1_Fine = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc1_Fine", Osc1_Fine);
                return;
            case "Osc2_Fine":
                Osc2_Fine = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc2_Fine", Osc2_Fine);
                return;
            case "Osc1_PWM":
                Osc1_PWM = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc1_PWM", Osc1_PWM);
                return;
            case "Osc2_PWM":
                Osc2_PWM = value;
                AkSoundEngine.SetRTPCValue("Synth_Osc2_PWM", Osc2_PWM);
                return;
            case "FreqModMix":
                Synth_FM = value;
                AkSoundEngine.SetRTPCValue("Synth_FreqModMix", Synth_FM);
                return;
            default:
                return;
        }
    }


    public void equip() {
        // Update values of RTPC
        AkSoundEngine.SetRTPCValue("Synth_FreqRTCP", Synth_Freq);
        AkSoundEngine.SetRTPCValue("Synth_Osc1_Volume", Osc1_Volume);
        AkSoundEngine.SetRTPCValue("Synth_Osc2_Volume", Osc2_Volume);
        AkSoundEngine.SetRTPCValue("Synth_Osc1_Waveform", Osc1_Waveform);
        AkSoundEngine.SetRTPCValue("Synth_Osc2_Waveform", Osc2_Waveform);
        AkSoundEngine.SetRTPCValue("Synth_Osc1_Fine", Osc1_Fine);
        AkSoundEngine.SetRTPCValue("Synth_Osc2_Fine", Osc2_Fine);
        AkSoundEngine.SetRTPCValue("Synth_Osc1_PWM", Osc1_PWM);
        AkSoundEngine.SetRTPCValue("Synth_Osc2_PWM", Osc2_PWM);
        AkSoundEngine.SetRTPCValue("Synth_FreqModMix", Synth_FM);
    }

    // Passthrough of Synth -> Projectile -> Impact is handled elsewhere
    public void setProjectile() {
        // Update values of Projectile-Specific RTPC
        AkSoundEngine.SetRTPCValue("Projectile_FreqRTCP", Synth_Freq);
        AkSoundEngine.SetRTPCValue("Projectile_Osc1_Volume", Osc1_Volume);
        AkSoundEngine.SetRTPCValue("Projectile_Osc2_Volume", Osc2_Volume);
        AkSoundEngine.SetRTPCValue("Projectile_Osc1_Waveform", Osc1_Waveform);
        AkSoundEngine.SetRTPCValue("Projectile_Osc2_Waveform", Osc2_Waveform);
        AkSoundEngine.SetRTPCValue("Projectile_Osc1_Fine", Osc1_Fine);
        AkSoundEngine.SetRTPCValue("Projectile_Osc2_Fine", Osc2_Fine);
        AkSoundEngine.SetRTPCValue("Projectile_Osc1_PWM", Osc1_PWM);
        AkSoundEngine.SetRTPCValue("Projectile_Osc2_PWM", Osc2_PWM);
        AkSoundEngine.SetRTPCValue("Projectile_FreqModMix", Synth_FM);
    }

    public void setImpact() {
        // Update values of Impact-Specific RTPC
        AkSoundEngine.SetRTPCValue("Impact_FreqRTCP", Synth_Freq);
        AkSoundEngine.SetRTPCValue("Impact_Osc1_Volume", Osc1_Volume);
        AkSoundEngine.SetRTPCValue("Impact_Osc2_Volume", Osc2_Volume);
        AkSoundEngine.SetRTPCValue("Impact_Osc1_Waveform", Osc1_Waveform);
        AkSoundEngine.SetRTPCValue("Impact_Osc2_Waveform", Osc2_Waveform);
        AkSoundEngine.SetRTPCValue("Impact_Osc1_Fine", Osc1_Fine);
        AkSoundEngine.SetRTPCValue("Impact_Osc2_Fine", Osc2_Fine);
        AkSoundEngine.SetRTPCValue("Impact_FreqModMix", Synth_FM);
        AkSoundEngine.SetRTPCValue("Impact_Osc1_PWM", Osc1_PWM);
        AkSoundEngine.SetRTPCValue("Impact_Osc2_PWM", Osc2_PWM);
    }

    // Convert a string wave input to a float value
    // Strings: 0-Sin, 25-Tri, 50-Square, 75-Saw
    public float stringToWave (string waveform) {
        switch (waveform) {
            case "Sin":
                return 0;
            case "Tri":
                return 25;
            case "Square":
                return 50;
            case "Saw":
                return 75;
            default:
                return 0;
        }
    }
    // void Awake()
    // {
        
    // }
    // Current scale: 100 is lots of dmg ("max")
    public float calcDamage() {
        float fineDmg = calcFineDmg();
        float totalDmg = fineDmg;
        
        return totalDmg;
    }

    
    public float calcFineDmg() {
        float fineDiffPerf = Math.Abs(Osc1_Fine - Osc2_Fine) % 1200;
        float fineDmg = 50;
        // Piecewise, separated into 0-350, 350-500 ,500-600, 600-700, 700-950, 950-1200
        // https://www.desmos.com/calculator/rs577xwevh
        switch (fineDiffPerf) {
            // 0-350
            case float i when i >= 0 && i < 350:
                fineDmg = (float)(-0.0004 * Math.Pow(fineDiffPerf - 350, 2) + 100);
                break;
            case float i when i >= 350 && i < 500:
                fineDmg = (float)(-0.0217 * Math.Pow(fineDiffPerf - 350, 1.5) + 100);
                break;
            case float i when i >= 500 && i < 600:
                fineDmg = (float)(-0.004 * Math.Pow(fineDiffPerf - 600, 2) + 100);
                break;
            case float i when i >= 600 && i < 700:
                fineDmg = (float)(-0.0045 * Math.Pow(fineDiffPerf - 600, 2) + 100);
                break;
            case float i when i >= 700 && i < 950:
                fineDmg = (float)(-0.00072 * Math.Pow(fineDiffPerf - 950, 2) + 100);
                break;
            case float i when i >= 950 && i <= 1200:
                fineDmg = (float)(-0.0008 * Math.Pow(fineDiffPerf - 950, 2) + 100);
                break;
            default:
                break;
        }

        Debug.Log("CalcFineDmg = " + fineDmg);
        return fineDmg;
    }

}
