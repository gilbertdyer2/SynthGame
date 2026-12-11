using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Imports a .mid file as a MelodyTrack: the note reference the synth weapon follows while
// the matching audio track plays. Export the MIDI from the same session as the audio,
// starting at the same bar, so both share one timeline.
// A song whose synths are separate .mid files (one per part, same timeline) lists the other
// files under Parts; with Harmony = Sounding the weapon may play any note any part is holding
// at that moment (MelodyTrack.Sounding), not only notes that start together.
[ScriptedImporter(2, new[] { "mid", "midi" })]
public class MidiMelodyImporter : ScriptedImporter
{
    public enum Harmony { StartingTogether, Sounding }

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
    [Tooltip("StartingTogether: a chord is the notes that start together. Sounding: every note held at that moment, across this file and its parts")]
    public Harmony harmony = Harmony.StartingTogether;
    [Tooltip("Other .mid files of the same song (paths relative to this file's folder), read with the same BPM and laid over this one")]
    public string[] parts = new string[0];

    public override void OnImportAsset(AssetImportContext ctx) {
        MelodyTrack melody;
        try {
            MidiFile midi = MidiFile.Parse(File.ReadAllBytes(ctx.assetPath), bpm);
            if (bpm <= 0f && !midi.HasTempo)
                ctx.LogImportWarning($"{ctx.assetPath} has no tempo; assuming 120 BPM. Set BPM on the importer to match the audio.");
            melody = MelodyTrack.FromMidi(midi, track, channel, lengthBars, loops, chordWindowMs);
            if ((parts != null && parts.Length > 0) || harmony == Harmony.Sounding) {
                var notes = new List<MelodyNote>(melody.notes);
                float length = melody.lengthMs, tempo = melody.bpm;
                string folder = Path.GetDirectoryName(ctx.assetPath);
                foreach (string part in parts ?? new string[0]) {
                    if (string.IsNullOrWhiteSpace(part))
                        continue;
                    string path = Path.Combine(folder, part).Replace('\\', '/');
                    ctx.DependsOnSourceAsset(path);
                    if (!File.Exists(path)) {
                        ctx.LogImportWarning($"{ctx.assetPath}: part {path} not found");
                        continue;
                    }
                    MelodyTrack other = MelodyTrack.FromMidi(MidiFile.Parse(File.ReadAllBytes(path), bpm), track, channel, lengthBars, loops, chordWindowMs);
                    notes.AddRange(other.notes);
                    length = Mathf.Max(length, other.lengthMs);
                    UnityEngine.Object.DestroyImmediate(other);
                }
                UnityEngine.Object.DestroyImmediate(melody);
                melody = harmony == Harmony.Sounding
                    ? MelodyTrack.Sounding(notes, length, loops, chordWindowMs)
                    : MelodyTrack.Create(notes, length, loops, chordWindowMs);
                melody.bpm = tempo;
            }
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
