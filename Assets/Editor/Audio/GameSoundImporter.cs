using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Turns the exported sounds into what GameAudio plays (SynthGame > Audio > Import Game Sounds):
// each chromatic export (70 BPM, one note every half measure, rising a semitone) is cut into its
// notes, each brought to the same peak and packed into one clip (Data/Audio/Sheet_*.wav); the loops
// and the hurt sound are copied as 16-bit; SoundBank.asset (Resources) lists them all. The exports
// stay outside Assets (default: dest_midi/temp_synthgame_sounds); run it again after re-exporting.
public static class GameSoundImporter
{
    const string DefaultSource = "dest_midi/temp_synthgame_sounds";
    const string OutputFolder = "Assets/Game/Data/Audio";
    const string BankPath = "Assets/Game/Resources/SynthGame/SoundBank.asset";
    const float SheetBpm = 70f, BeatsPerNote = 2f;
    // Every note is levelled to this peak (gain at most MaxGain)
    const float NotePeak = 0.5f, MaxGain = 12f;

    // Export file, its lowest note (MIDI, 60 = C4; the exports name it in Ableton's octaves, one lower)
    static readonly (string file, string sheet, int lowestMidi)[] Sheets = {
        ("cornet.wav", "Cornet", 52),            // E2 in Ableton
        ("niatiti_short.wav", "Nyatiti", 48),    // C2
        ("bassoon.wav", "Bassoon", 36),          // C1
        ("sousaphone_short.wav", "SousaphoneShort", 36),
        ("sousaphone_long.wav", "SousaphoneLong", 36),
    };

    static readonly (string file, string asset)[] Loops = {
        ("ambience_loop.wav", "Ambience"),
        ("niatiti_ambience1.wav", "NyatitiBuzz1"),
        ("niatiti_ambience2.wav", "NyatitiBuzz2"),
        ("player_damaged.wav", "PlayerHurt"),
    };

    [MenuItem("SynthGame/Audio/Import Game Sounds")]
    public static void ImportFromMenu() {
        string source = Path.Combine(ProjectRoot, DefaultSource);
        if (!Directory.Exists(source))
            source = EditorUtility.OpenFolderPanel("Folder with the exported sounds", ProjectRoot, "");
        if (string.IsNullOrEmpty(source))
            return;
        Import(source);
    }

    // tools/unity.sh method GameSoundImporter.ImportFromCommandLine [-soundSource <folder>]
    public static void ImportFromCommandLine() {
        string source = Path.Combine(ProjectRoot, DefaultSource);
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-soundSource")
                source = args[i + 1];
        }
        Import(source);
    }

    static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    public static void Import(string source) {
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException("GameSoundImporter: no folder " + source);
        Directory.CreateDirectory(Path.Combine(ProjectRoot, OutputFolder));

        var sheets = new Dictionary<string, NoteSlice[]>();
        foreach (var (file, sheet, lowest) in Sheets) {
            string path = Path.Combine(source, file);
            if (!File.Exists(path)) {
                Debug.LogWarning("GameSoundImporter: missing " + path);
                continue;
            }
            Wav wav = Wav.Read(path);
            List<SheetCutter.Cut> cuts = SheetCutter.Find(wav.samples, wav.channels, wav.rate, SheetCutter.SlotSeconds(SheetBpm, BeatsPerNote));
            float[] packed = SheetCutter.Pack(wav.samples, wav.channels, wav.rate, cuts, lowest, NotePeak, MaxGain, out NoteSlice[] slices);
            Wav.Write16(Path.Combine(ProjectRoot, OutputFolder, "Sheet_" + sheet + ".wav"), packed, wav.channels, wav.rate);
            sheets[sheet] = slices;
            Debug.Log($"GameSoundImporter: {sheet} {slices.Length} notes, {MelodyTrack.NoteName(slices[0].midi)}–{MelodyTrack.NoteName(slices[slices.Length - 1].midi)}");
        }
        foreach (var (file, asset) in Loops) {
            string path = Path.Combine(source, file);
            if (!File.Exists(path)) {
                Debug.LogWarning("GameSoundImporter: missing " + path);
                continue;
            }
            Wav wav = Wav.Read(path);
            Wav.Write16(Path.Combine(ProjectRoot, OutputFolder, asset + ".wav"), wav.samples, wav.channels, wav.rate);
        }
        AssetDatabase.Refresh();

        foreach (var (_, sheet, _) in Sheets)
            Configure(OutputFolder + "/Sheet_" + sheet + ".wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
        Configure(OutputFolder + "/Ambience.wav", AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis);
        Configure(OutputFolder + "/NyatitiBuzz1.wav", AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
        Configure(OutputFolder + "/NyatitiBuzz2.wav", AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
        Configure(OutputFolder + "/PlayerHurt.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);

        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (bank == null) {
            bank = ScriptableObject.CreateInstance<SoundBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
        }
        bank.cornet = Sheet(sheets, "Cornet");
        bank.nyatiti = Sheet(sheets, "Nyatiti");
        bank.bassoon = Sheet(sheets, "Bassoon");
        bank.sousaphoneShort = Sheet(sheets, "SousaphoneShort");
        bank.sousaphoneLong = Sheet(sheets, "SousaphoneLong");
        var buzz = new List<AudioClip>();
        foreach (string name in new[] { "NyatitiBuzz1", "NyatitiBuzz2" }) {
            AudioClip clip = Clip(name);
            if (clip != null)
                buzz.Add(clip);
        }
        bank.nyatitiBuzz = buzz.ToArray();
        bank.playerHurt = Clip("PlayerHurt");
        bank.ambience = Clip("Ambience");
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log("GameSoundImporter: wrote " + BankPath);
    }

    static SampleSheet Sheet(Dictionary<string, NoteSlice[]> sheets, string name) {
        return new SampleSheet { clip = Clip("Sheet_" + name), notes = sheets.TryGetValue(name, out NoteSlice[] slices) ? slices : new NoteSlice[0] };
    }

    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(OutputFolder + "/" + name + ".wav");

    static void Configure(string path, AudioClipLoadType load, AudioCompressionFormat format) {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = load;
        settings.compressionFormat = format;
        settings.quality = 0.7f;
        settings.preloadAudioData = load != AudioClipLoadType.Streaming;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = load == AudioClipLoadType.Streaming;
        importer.SaveAndReimport();
    }

    // Minimal RIFF WAVE reader (PCM 16/24/32-bit or 32-bit float) and 16-bit writer
    public class Wav
    {
        public float[] samples;
        public int channels, rate;

        public static Wav Read(string path) {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 12 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F')
                throw new InvalidDataException(path + " is not a WAVE file");
            int format = 0, channels = 0, rate = 0, bits = 0, at = 12;
            while (at + 8 <= data.Length) {
                string id = System.Text.Encoding.ASCII.GetString(data, at, 4);
                int size = BitConverter.ToInt32(data, at + 4);
                int body = at + 8;
                if (id == "fmt ") {
                    format = BitConverter.ToUInt16(data, body);
                    channels = BitConverter.ToUInt16(data, body + 2);
                    rate = BitConverter.ToInt32(data, body + 4);
                    bits = BitConverter.ToUInt16(data, body + 14);
                    if (format == 0xFFFE && size >= 26)
                        format = BitConverter.ToUInt16(data, body + 24);
                }
                else if (id == "data") {
                    if (channels == 0)
                        throw new InvalidDataException(path + ": data before fmt");
                    int bytes = bits / 8;
                    int count = Math.Min(size, data.Length - body) / bytes;
                    var samples = new float[count - count % channels];
                    for (int i = 0; i < samples.Length; i++)
                        samples[i] = Sample(data, body + i * bytes, bits, format == 3);
                    return new Wav { samples = samples, channels = channels, rate = rate };
                }
                at = body + size + (size & 1);
            }
            throw new InvalidDataException(path + ": no data chunk");
        }

        static float Sample(byte[] d, int i, int bits, bool isFloat) {
            switch (bits) {
                case 16: return BitConverter.ToInt16(d, i) / 32768f;
                case 24: return ((d[i] | (d[i + 1] << 8) | (d[i + 2] << 16)) << 8 >> 8) / 8388608f;
                case 32: return isFloat ? BitConverter.ToSingle(d, i) : BitConverter.ToInt32(d, i) / 2147483648f;
                default: throw new InvalidDataException(bits + "-bit WAVE isn't supported");
            }
        }

        public static void Write16(string path, float[] samples, int channels, int rate) {
            using (var writer = new BinaryWriter(File.Create(path))) {
                int bytes = samples.Length * 2;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + bytes);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(rate);
                writer.Write(rate * channels * 2);
                writer.Write((short)(channels * 2));
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(bytes);
                foreach (float s in samples)
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
        }
    }
}
