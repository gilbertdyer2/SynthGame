using System;

// Note values a grid can snap to, from off to a half note (the quarter note is one beat)
public enum NoteValue { Off, N64, N32, N16, N8, N4, N2 }

// The music's rhythmic grid, in music time (ms from the track's start, the melody's clock).
// Grid lines sit every step from the start of the track; a looping track restarts its grid at
// the loop point, so the loop's start is always a line. Pure C#: used by the weapon's quantize
// and by enemies timing their attacks to the beat.
public static class BeatGrid
{
    public static readonly NoteValue[] Values = (NoteValue[])Enum.GetValues(typeof(NoteValue));
    public static readonly string[] Labels = { "OFF", "1/64", "1/32", "1/16", "1/8", "1/4", "1/2" };

    public static string Label(NoteValue value) => Labels[(int)value];

    public static int Denominator(NoteValue value) {
        switch (value) {
            case NoteValue.N64: return 64;
            case NoteValue.N32: return 32;
            case NoteValue.N16: return 16;
            case NoteValue.N8:  return 8;
            case NoteValue.N4:  return 4;
            case NoteValue.N2:  return 2;
            default:            return 0;
        }
    }

    // Length of one grid step in ms (0 when off or without a tempo)
    public static double StepMs(NoteValue value, float bpm) {
        int denominator = Denominator(value);
        if (denominator == 0 || bpm <= 0f)
            return 0;
        return 60000.0 / bpm * 4.0 / denominator;
    }

    // Index of the grid step `ms` is in (lines are at index × step)
    public static long LineIndex(double ms, double stepMs) {
        return stepMs > 0 ? (long)Math.Floor(ms / stepMs + 1e-9) : 0;
    }

    // ms since the last line at or before `ms`
    public static double SinceLine(double ms, double stepMs) {
        return stepMs > 0 ? ms - LineIndex(ms, stepMs) * stepMs : 0;
    }

    // The first line at or after `ms`. With a loop (loopMs > 0) a line past the loop's end is
    // the loop point itself; the result can then exceed loopMs (it is on the next pass).
    public static double NextLine(double ms, double stepMs, double loopMs = 0) {
        if (stepMs <= 0)
            return ms;
        double line = Math.Ceiling(ms / stepMs - 1e-9) * stepMs;
        if (loopMs > 0 && line > loopMs) {
            if (ms <= loopMs)
                return loopMs;
            // Already on a later pass: the grid restarts at each loop point
            double passes = Math.Floor(ms / loopMs);
            return passes * loopMs + NextLine(ms - passes * loopMs, stepMs, loopMs);
        }
        return line;
    }
}
