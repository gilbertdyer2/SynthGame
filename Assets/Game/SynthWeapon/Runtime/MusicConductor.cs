using UnityEngine;

// A music track: the backing audio and the melody the weapon follows, on one timeline.
// The audio is a Wwise event when the project has one; a Unity AudioClip is the dev route
// (no Wwise authoring needed to try a track).
[System.Serializable]
public class MusicTrack
{
    public string name;
    public MelodyTrack melody;
    [Tooltip("Wwise event that starts the backing track (preferred when set and the sound engine is up)")]
    public string playEvent = "";
    [Tooltip("Optional Wwise event posted on Stop; otherwise the playing event is faded out")]
    public string stopEvent = "";
    [Tooltip("Dev: the backing track as a Unity clip, played through an AudioSource")]
    public AudioClip clip;
    [Range(0f, 1f)] public float clipVolume = 0.7f;
}

// Plays the music and keeps the melody in step with it. The backing track's play position
// (ms) is the clock that indexes the MelodyTrack, so the two can't drift: Wwise's segment
// position when the track is a Wwise event, the AudioSource's sample position when it is a
// clip. The weapon asks for the next melody note whenever it starts a note. With neither
// (or no sound engine, as in tests) an internal clock runs the melody on its own.
[DisallowMultipleComponent]
public class MusicConductor : MonoBehaviour
{
    [SerializeField] MusicTrack[] tracks = new MusicTrack[0];
    [Tooltip("Track to start with (-1: none)")]
    [SerializeField] int startTrack = 0;
    [SerializeField] bool playOnStart = true;
    [SerializeField] int stopFadeMs = 400;

    public static MusicConductor Active { get; private set; }

    MusicTrack current;
    MelodySequencer sequencer;
    AudioSource source;
    uint playingId;
    bool postFailed;
    bool manualClock;
    double timeMs;
    int clockFrame = -1;

    public MusicTrack Current => current;
    public MelodyTrack Melody => current?.melody;
    public MusicTrack[] Tracks => tracks;
    public int CurrentIndex => System.Array.IndexOf(tracks, current);
    public bool Playing { get; private set; }
    public bool HasMelody => Playing && sequencer != null && sequencer.HasNotes;
    public MelodySequencer Sequencer => sequencer;
    // Which clock drives the melody right now
    public enum Clock { None, Internal, Clip, Wwise }
    public Clock ClockSource { get; private set; }
    public bool OnMusicClock => ClockSource == Clock.Clip || ClockSource == Clock.Wwise;

    // Music time in ms: the position inside the track (wraps when the music loops)
    public double TimeMs {
        get {
            Refresh();
            return timeMs;
        }
    }

    void OnEnable() {
        Active = this;
    }

    void OnDisable() {
        Stop();
        if (Active == this)
            Active = null;
    }

    void Start() {
        if (playOnStart && !Playing && tracks != null && startTrack >= 0 && startTrack < tracks.Length)
            PlayTrack(startTrack);
    }

    void Update() {
        Refresh();
    }

    public void PlayTrack(int index) {
        if (tracks == null || index < 0 || index >= tracks.Length)
            return;
        Play(tracks[index]);
    }

    // Convenience for tests and tools: a melody alone, on the internal clock or a Wwise event
    public void Play(MelodyTrack melody, string wwisePlayEvent = "", string wwiseStopEvent = "") {
        Play(new MusicTrack { name = melody != null ? melody.name : "", melody = melody, playEvent = wwisePlayEvent, stopEvent = wwiseStopEvent });
    }

    public void Play(MusicTrack track) {
        Stop();
        current = track;
        sequencer = track?.melody != null ? new MelodySequencer(track.melody) : null;
        timeMs = 0;
        clockFrame = Time.frameCount;
        postFailed = false;
        manualClock = false;
        Playing = track != null;
        ClockSource = Playing ? Clock.Internal : Clock.None;
        if (!Playing)
            return;
        TryPost();
        if (playingId == 0 && track.clip != null) {
            // The scenes use Wwise's listener; Unity audio needs its own to be heard
            if (FindObjectOfType<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();
            source = source ?? gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = track.clip;
            source.loop = track.melody == null || track.melody.loops;
            source.volume = track.clipVolume * GameSettings.MusicVolume;
            source.Play();
            if (AudioSettings.GetConfiguration().sampleRate == 0 || !source.isPlaying)
                Debug.LogWarning("MusicConductor: Unity audio is not running (Project Settings > Audio > Disable Unity Audio must be off, then restart the editor); the melody runs on the internal clock", this);
        }
    }

    public void Stop() {
        if (playingId != 0) {
            if (!string.IsNullOrEmpty(current?.stopEvent))
                SynthAudio.Post(current.stopEvent, gameObject);
            else
                SynthAudio.StopPlaying(playingId, stopFadeMs);
        }
        if (source != null)
            source.Stop();
        playingId = 0;
        Playing = false;
        ClockSource = Clock.None;
    }

    // Tests (and scrubbing tools) set the music time directly; the clock then stops running
    public void SetManualTime(double ms) {
        manualClock = true;
        timeMs = ms;
    }

    // The melody note a shot fired now plays, stepping through a chord's notes (backwards with reverse)
    public MelodyNote NextNote(float lookaheadMs = 0f, bool reverse = false) {
        return sequencer != null ? sequencer.Next(TimeMs + lookaheadMs, reverse) : default;
    }

    public MelodyNote PeekNote(float lookaheadMs = 0f, bool reverse = false) {
        return sequencer != null ? sequencer.Peek(TimeMs + lookaheadMs, reverse) : default;
    }

    // Aim sweep: the melody's harmony, the player's contour (see MelodySequencer.NextContour)
    public MelodyNote NextContour(float lookaheadMs, int steps, int fromMidi, float poolMs) {
        return sequencer != null ? sequencer.NextContour(TimeMs + lookaheadMs, steps, fromMidi, poolMs) : default;
    }

    public MelodyNote PeekContour(float lookaheadMs, int steps, int fromMidi, float poolMs) {
        return sequencer != null ? sequencer.PeekContour(TimeMs + lookaheadMs, steps, fromMidi, poolMs) : default;
    }

    // ms per beat of the playing melody (0 without one)
    public float BeatMs => Playing && Melody != null && Melody.bpm > 0f ? 60000f / Melody.bpm : 0f;

    // One step of the grid for `value` in ms, 0 when off or nothing is playing
    public double GridStepMs(NoteValue value) {
        return Playing && Melody != null ? BeatGrid.StepMs(value, Melody.bpm) : 0;
    }

    // Seconds from now to the first grid line at least `minSeconds` away; `minSeconds` itself
    // when the grid is off or no music is playing
    public float SecondsToLine(NoteValue value, float minSeconds) {
        double step = GridStepMs(value);
        if (step <= 0)
            return minSeconds;
        double now = TimeMs;
        MelodyTrack melody = Melody;
        double loop = melody.loops ? melody.lengthMs : 0;
        double line = BeatGrid.NextLine(now + minSeconds * 1000.0, step, loop);
        return (float)((line - now) / 1000.0);
    }

    // Has the melody moved to a new note or chord since the last NextNote?
    public bool MelodyMoved(float lookaheadMs = 0f) {
        return sequencer != null && sequencer.Moved(TimeMs + lookaheadMs);
    }

    void TryPost() {
        if (playingId != 0 || postFailed || current == null || string.IsNullOrEmpty(current.playEvent) || !SynthAudio.Ready)
            return;
        playingId = SynthAudio.PlayMusic(current.playEvent, gameObject, OnMusicEnded);
        if (playingId == 0) {
            postFailed = true;
            Debug.LogWarning($"MusicConductor: Wwise event '{current.playEvent}' did not start; falling back", this);
        }
    }

    void OnMusicEnded() {
        playingId = 0;
    }

    void Refresh() {
        if (!Playing || manualClock || clockFrame == Time.frameCount)
            return;
        clockFrame = Time.frameCount;

        // The sound engine may not have been ready when Play was called (only without a clip)
        if (source == null || !source.isPlaying)
            TryPost();
        if (SynthAudio.TryGetMusicPosition(playingId, out double position)) {
            timeMs = position;
            ClockSource = Clock.Wwise;
            return;
        }
        if (source != null && source.isPlaying && source.clip != null) {
            source.volume = current.clipVolume * GameSettings.MusicVolume;
            timeMs = source.timeSamples * 1000.0 / source.clip.frequency;
            ClockSource = Clock.Clip;
            return;
        }

        ClockSource = Clock.Internal;
        timeMs += Time.deltaTime * 1000.0;
        MelodyTrack melody = Melody;
        if (melody != null && melody.lengthMs > 0f) {
            if (melody.loops)
                timeMs %= melody.lengthMs;
            else if (timeMs > melody.lengthMs)
                timeMs = melody.lengthMs;
        }
    }
}
