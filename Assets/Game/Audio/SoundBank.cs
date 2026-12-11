using UnityEngine;

// Every sound GameAudio plays: the enemies' sample sheets (cut and levelled by the sound importer,
// SynthGame > Audio > Import Game Sounds), the nyatiti's buzz loops, the player's hurt sound and
// the ambience loop. Lives in Resources so it needs no scene wiring.
public class SoundBank : ScriptableObject
{
    public const string ResourcePath = "SynthGame/SoundBank";

    public SampleSheet cornet = new SampleSheet();
    public SampleSheet nyatiti = new SampleSheet();
    public SampleSheet bassoon = new SampleSheet();
    public SampleSheet sousaphoneShort = new SampleSheet();
    public SampleSheet sousaphoneLong = new SampleSheet();
    public AudioClip[] nyatitiBuzz = new AudioClip[0];
    public AudioClip playerHurt;
    public AudioClip ambience;

    static SoundBank loaded;

    public static SoundBank Load() {
        if (loaded == null)
            loaded = Resources.Load<SoundBank>(ResourcePath);
        return loaded;
    }

    // The sheet a voice sings from; the sousaphone has a long note for its air blast
    public SampleSheet Sheet(EnemyVoice voice, bool longNote = false) {
        switch (voice) {
            case EnemyVoice.Cornet: return cornet;
            case EnemyVoice.Nyatiti: return nyatiti;
            case EnemyVoice.Bassoon: return bassoon;
            case EnemyVoice.Sousaphone: return longNote ? sousaphoneLong : sousaphoneShort;
            default: return sousaphoneShort;
        }
    }
}
