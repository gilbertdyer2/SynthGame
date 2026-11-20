using System;
using System.Collections.Generic;

public struct MidiNote
{
    public int track;
    public int channel;
    public int note;
    public int velocity;
    public long startTick;
    public long endTick;
    public double startMs;
    public double endMs;
}

// A minimal Standard MIDI File reader: just the notes, the tempo map and the first time
// signature, which is all a melody reference needs. Times are converted to milliseconds
// through the tempo map so nothing downstream depends on BPM. Pure C# (no Unity types).
public class MidiFile
{
    const int DefaultTempo = 500000; // microseconds per quarter note = 120 BPM

    struct TempoChange
    {
        public long tick;
        public int microsPerQuarter;
    }

    readonly List<TempoChange> tempos = new List<TempoChange>();

    public int Format { get; private set; }
    public int TrackCount { get; private set; }
    public int TicksPerQuarter { get; private set; }
    public int Numerator { get; private set; } = 4;
    public int Denominator { get; private set; } = 4;
    // Notes of all tracks, ordered by start, then track, then the order they appear in the file
    public List<MidiNote> Notes { get; } = new List<MidiNote>();
    // The last end-of-track (or event) tick of any track
    public long EndTick { get; private set; }

    public bool HasTempo { get; private set; }
    public double Bpm => 60000000.0 / (tempos.Count > 0 ? tempos[0].microsPerQuarter : DefaultTempo);
    public double LengthMs => TicksToMs(EndTick);
    public long TicksPerBar => (long)TicksPerQuarter * 4 * Numerator / Math.Max(1, Denominator);

    // overrideBpm > 0 replaces the file's tempo map (DAW clip exports often carry no tempo)
    public static MidiFile Parse(byte[] data, double overrideBpm = 0) {
        if (data == null || data.Length < 14 || !IsChunk(data, 0, "MThd"))
            throw new FormatException("Not a MIDI file (no MThd header)");

        var file = new MidiFile();
        int pos = 4;
        int headerLength = ReadInt(data, ref pos, 4);
        int headerEnd = pos + headerLength;
        file.Format = ReadInt(data, ref pos, 2);
        int tracks = ReadInt(data, ref pos, 2);
        int division = ReadInt(data, ref pos, 2);
        if ((division & 0x8000) != 0)
            throw new NotSupportedException("SMPTE-timed MIDI files are not supported; export with ticks per quarter note");
        if (division <= 0)
            throw new FormatException("MIDI file has no ticks-per-quarter division");
        file.TicksPerQuarter = division;
        pos = headerEnd;

        bool haveTimeSignature = false;
        int trackIndex = 0;
        while (pos + 8 <= data.Length) {
            bool isTrack = IsChunk(data, pos, "MTrk");
            pos += 4;
            int length = ReadInt(data, ref pos, 4);
            int end = Math.Min(data.Length, pos + length);
            if (isTrack)
                file.ReadTrack(data, pos, end, trackIndex++, ref haveTimeSignature);
            pos = end;
        }
        file.TrackCount = Math.Max(tracks, trackIndex);

        if (overrideBpm > 0) {
            file.tempos.Clear();
            file.tempos.Add(new TempoChange { tick = 0, microsPerQuarter = (int)Math.Round(60000000.0 / overrideBpm) });
        }
        // Stable sorts: equal keys keep their file order
        file.tempos.Sort((a, b) => a.tick.CompareTo(b.tick));
        if (file.tempos.Count == 0 || file.tempos[0].tick > 0)
            file.tempos.Insert(0, new TempoChange { tick = 0, microsPerQuarter = DefaultTempo });

        var order = new int[file.Notes.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        var unsorted = file.Notes.ToArray();
        Array.Sort(order, (a, b) => {
            int byStart = unsorted[a].startTick.CompareTo(unsorted[b].startTick);
            return byStart != 0 ? byStart : a.CompareTo(b);
        });
        file.Notes.Clear();
        foreach (int i in order) {
            MidiNote note = unsorted[i];
            note.startMs = file.TicksToMs(note.startTick);
            note.endMs = file.TicksToMs(note.endTick);
            file.Notes.Add(note);
        }
        return file;
    }

    public double TicksToMs(long tick) {
        double micros = 0;
        for (int i = 0; i < tempos.Count; i++) {
            long from = tempos[i].tick;
            if (tick <= from)
                break;
            long to = i + 1 < tempos.Count ? Math.Min(tick, tempos[i + 1].tick) : tick;
            micros += (double)(to - from) * tempos[i].microsPerQuarter / TicksPerQuarter;
        }
        return micros / 1000.0;
    }

    void ReadTrack(byte[] data, int pos, int end, int track, ref bool haveTimeSignature) {
        long tick = 0;
        int status = 0;
        // Open notes per channel+key, oldest first, as indices into Notes
        var open = new Dictionary<int, Queue<int>>();

        while (pos < end) {
            tick += ReadVarLen(data, ref pos, end);
            if (pos >= end)
                break;

            int first = data[pos];
            if (first == 0xFF) {
                pos++;
                int type = pos < end ? data[pos++] : 0x2F;
                int length = (int)ReadVarLen(data, ref pos, end);
                if (type == 0x51 && length >= 3 && pos + 3 <= end) {
                    int micros = (data[pos] << 16) | (data[pos + 1] << 8) | data[pos + 2];
                    if (micros > 0) {
                        HasTempo = true;
                        tempos.Add(new TempoChange { tick = tick, microsPerQuarter = micros });
                    }
                }
                else if (type == 0x58 && length >= 2 && pos + 2 <= end && !haveTimeSignature) {
                    Numerator = Math.Max(1, (int)data[pos]);
                    Denominator = 1 << data[pos + 1];
                    haveTimeSignature = true;
                }
                pos += length;
                if (type == 0x2F)
                    break;
                continue;
            }
            if (first == 0xF0 || first == 0xF7) {
                pos++;
                pos += (int)ReadVarLen(data, ref pos, end);
                continue;
            }

            if (first >= 0x80) {
                status = first;
                pos++;
            }
            else if (status == 0) {
                // Data byte with no running status: skip it
                pos++;
                continue;
            }

            int kind = status & 0xF0;
            int channel = status & 0x0F;
            int data1 = pos < end ? data[pos++] : 0;
            int data2 = 0;
            if (kind != 0xC0 && kind != 0xD0)
                data2 = pos < end ? data[pos++] : 0;

            int key = (channel << 8) | data1;
            if (kind == 0x90 && data2 > 0) {
                if (!open.TryGetValue(key, out var queue))
                    open[key] = queue = new Queue<int>();
                queue.Enqueue(Notes.Count);
                Notes.Add(new MidiNote {
                    track = track, channel = channel, note = data1, velocity = data2,
                    startTick = tick, endTick = -1,
                });
            }
            else if (kind == 0x80 || kind == 0x90) {
                if (open.TryGetValue(key, out var queue) && queue.Count > 0)
                    Close(queue.Dequeue(), tick);
            }
        }

        // Notes never released last until the track ends
        foreach (var queue in open.Values) {
            while (queue.Count > 0)
                Close(queue.Dequeue(), tick);
        }
        EndTick = Math.Max(EndTick, tick);
    }

    void Close(int index, long tick) {
        MidiNote note = Notes[index];
        note.endTick = Math.Max(tick, note.startTick);
        Notes[index] = note;
    }

    static bool IsChunk(byte[] data, int pos, string id) {
        if (pos + 4 > data.Length)
            return false;
        for (int i = 0; i < 4; i++) {
            if (data[pos + i] != id[i])
                return false;
        }
        return true;
    }

    static int ReadInt(byte[] data, ref int pos, int bytes) {
        int value = 0;
        for (int i = 0; i < bytes && pos < data.Length; i++)
            value = (value << 8) | data[pos++];
        return value;
    }

    static long ReadVarLen(byte[] data, ref int pos, int end) {
        long value = 0;
        for (int i = 0; i < 4 && pos < end; i++) {
            int b = data[pos++];
            value = (value << 7) | (uint)(b & 0x7F);
            if ((b & 0x80) == 0)
                break;
        }
        return value;
    }
}
