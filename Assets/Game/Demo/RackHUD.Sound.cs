using System;
using UnityEngine;

// The dev panel's Sound section: what the harmony is and which notes enemies may sing, each
// enemy voice's octave and volume (with a button that plays its next note), the nyatiti buzz
// and hurt volumes, and the hit echo. Values live in SoundSettings.
public partial class RackHUD
{
    static readonly string[] PitchNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    void DrawSound() {
        GameAudio.Harmony(out int chord, out int allowed);
        GUILayout.Label("Chord " + Names(chord) + "   enemies sing " + Names(allowed), small);
        if (SoundBank.Load() == null)
            GUILayout.Label("No sound bank yet: SynthGame > Audio > Import Game Sounds", tiny);

        foreach (EnemyVoice voice in (EnemyVoice[])Enum.GetValues(typeof(EnemyVoice)))
            DrawVoiceRow(voice);
        SoundSettings.BuzzVolume = DevSlider("Nyatiti buzz", SoundSettings.BuzzVolume * 100f, 0f, 100f, "0", "%") / 100f;
        SoundSettings.HurtVolume = DevSlider("Player hurt", SoundSettings.HurtVolume * 100f, 0f, 100f, "0", "%") / 100f;
        if (GUILayout.Button("Reset enemy octaves and volumes", button))
            SoundSettings.ResetVoices();

        GUILayout.Space(6f * ds);
        SoundSettings.HitEcho = GUILayout.Toggle(SoundSettings.HitEcho, " Hit echo: a landed note plays again in another octave", toggle);
        if (SoundSettings.HitEcho) {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Octaves", small, GUILayout.Width(130f * ds));
            int octaves = SoundSettings.HitEchoOctaves;
            if (GUILayout.Button("-", button, GUILayout.Width(32f * ds)))
                octaves--;
            if (octaves == 0)
                octaves = -1;
            GUILayout.Label((octaves > 0 ? "+" : "") + octaves, small, GUILayout.Width(40f * ds));
            if (GUILayout.Button("+", button, GUILayout.Width(32f * ds)))
                octaves = octaves == -1 ? 1 : octaves + 1;
            SoundSettings.HitEchoOctaves = octaves;
            GUILayout.EndHorizontal();
            SoundSettings.HitEchoVolume = DevSlider("Echo volume", SoundSettings.HitEchoVolume * 100f, 0f, 100f, "0", "%") / 100f;
            SoundSettings.HitEchoSeconds = DevSlider("Echo length", SoundSettings.HitEchoSeconds, 0.05f, 1.5f, "0.00", " s");
        }
    }

    // Name, octave − / + (and the note it sang last), volume, play
    void DrawVoiceRow(EnemyVoice voice) {
        GUILayout.BeginHorizontal();
        GUILayout.Label(SoundSettings.VoiceNames[(int)voice], small, GUILayout.Width(120f * ds));
        int octave = SoundSettings.Octave(voice);
        if (GUILayout.Button("-", button, GUILayout.Width(28f * ds)))
            SoundSettings.SetOctave(voice, octave - 1);
        int last = GameAudio.LastMidi(voice);
        GUILayout.Label("C" + octave + (last >= 0 ? " " + MelodyTrack.NoteName(last) : ""), small, GUILayout.Width(64f * ds));
        if (GUILayout.Button("+", button, GUILayout.Width(28f * ds)))
            SoundSettings.SetOctave(voice, octave + 1);
        float volume = GUILayout.HorizontalSlider(SoundSettings.Volume(voice), 0f, 1f, GUILayout.ExpandWidth(true));
        if (!Mathf.Approximately(volume, SoundSettings.Volume(voice)))
            SoundSettings.SetVolume(voice, volume);
        GUILayout.Label((volume * 100f).ToString("0") + "%", small, GUILayout.Width(40f * ds));
        Vector2 at = PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : Vector2.zero;
        if (GUILayout.Button("Play", button, GUILayout.Width(44f * ds)))
            GameAudio.PlayEnemy(voice, at);
        if (voice == EnemyVoice.Sousaphone && GUILayout.Button("Blast", button, GUILayout.Width(50f * ds)))
            GameAudio.PlayEnemy(voice, at, longNote: true);
        GUILayout.EndHorizontal();
    }

    static string Names(int mask) {
        var text = new System.Text.StringBuilder();
        for (int pc = 0; pc < 12; pc++) {
            if ((mask & (1 << pc)) == 0)
                continue;
            if (text.Length > 0)
                text.Append(' ');
            text.Append(PitchNames[pc]);
        }
        return text.Length > 0 ? text.ToString() : "none";
    }
}
