using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Imports a .mid file as a MelodyTrack: the note reference the synth weapon follows while
// the matching audio track plays. Export the MIDI from the same session as the audio,
// starting at the same bar, so both share one timeline.
[ScriptedImporter(1, new[] { "mid", "midi" })]
public class MidiMelodyImporter : ScriptedImporter
{
    [Tooltip("Tempo to time the notes with; 0 uses the file's own tempo (120 BPM if it has none, as Ableton clip exports don't)")]
    public float bpm = 0f;
    [Tooltip("MIDI track to take notes from (0-based); -1 takes every track")]
    public int track = -1;
    [Tooltip("MIDI channel to take notes from (0-15); -1 takes every channel")]
    public int channel = -1;
    [Tooltip("Length of the music in bars; 0 rounds the end of the MIDI file up to a whole bar")]
    public float lengthBars = 0f;
    public bool loops = true;
    [Tooltip("Notes starting within this many ms of each other are one chord the weapon steps through")]
    public float chordWindowMs = 20f;

    public override void OnImportAsset(AssetImportContext ctx) {
        MelodyTrack melody;
        try {
            MidiFile midi = MidiFile.Parse(File.ReadAllBytes(ctx.assetPath), bpm);
            if (bpm <= 0f && !midi.HasTempo)
                ctx.LogImportWarning($"{ctx.assetPath} has no tempo; assuming 120 BPM. Set BPM on the importer to match the audio.");
            melody = MelodyTrack.FromMidi(midi, track, channel, lengthBars, loops, chordWindowMs);
            if (melody.notes.Length == 0)
                ctx.LogImportWarning($"No notes found in {ctx.assetPath} (track {track}, channel {channel})");
        }
        catch (Exception e) when (e is FormatException || e is NotSupportedException) {
            ctx.LogImportError($"Could not read {ctx.assetPath}: {e.Message}");
            melody = ScriptableObject.CreateInstance<MelodyTrack>();
        }
        melody.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
        ctx.AddObjectToAsset("melody", melody);
        ctx.SetMainObject(melody);
    }
}
