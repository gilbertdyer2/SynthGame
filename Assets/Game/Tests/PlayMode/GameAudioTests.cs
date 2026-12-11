#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// The game's Unity-audio sounds: every enemy attack sings its voice, the notes stay outside the
// music's chord, the nyatiti buzzes while alive, the hurt sound varies in pitch, the ambience plays
// in game, and the hit echo replays a landed note in another octave. Headless runs are silent
// (BatchAudio), so these check what was asked for rather than what was heard.
public class GameAudioTests
{
    const string PrefabFolder = "Assets/Game/Enemies/Prefabs/";
    static readonly string[] EnemyKinds = { "Flyer", "Stomper", "Grunt", "Shooter", "Mech" };

    readonly List<Object> spawned = new List<Object>();
    readonly List<(EnemyVoice voice, int midi)> notes = new List<(EnemyVoice, int)>();
    PlayerController player;
    Health playerHealth;

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        SoundSettings.Persist = false;
        SoundSettings.Reload();
        notes.Clear();
        GameAudio.NotePlayed += Record;
        var go = Track(new GameObject("Test Player"));
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        go.AddComponent<CircleCollider2D>().radius = 0.42f;
        playerHealth = go.AddComponent<Health>();
        go.AddComponent<Damageable>();
        player = go.AddComponent<PlayerController>();
    }

    [TearDown]
    public void TearDown() {
        GameAudio.NotePlayed -= Record;
        foreach (var o in spawned) {
            if (o != null)
                Object.Destroy(o);
        }
        spawned.Clear();
        foreach (var enemy in Enemy.Active.ToArray())
            Object.Destroy(enemy.gameObject);
        foreach (var debris in Object.FindObjectsOfType<ActorDebris>())
            Object.Destroy(debris.gameObject);
        foreach (var telegraph in Object.FindObjectsOfType<Telegraph>())
            Object.Destroy(telegraph.gameObject);
        foreach (var note in Object.FindObjectsOfType<NoteProjectile>())
            Object.Destroy(note.gameObject);
        EnemyProjectile.ClearAll();
        if (DamageNumbers.Instance != null)
            Object.Destroy(DamageNumbers.Instance.gameObject);
        SynthAudio.Muted = false;
        SoundSettings.Persist = true;
        SoundSettings.Reload();
    }

    void Record(EnemyVoice voice, int midi) => notes.Add((voice, midi));

    T Track<T>(T o) where T : Object {
        spawned.Add(o);
        return o;
    }

    Enemy SpawnEnemy(string kind, Vector2 position) {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + kind + ".prefab");
        Assert.That(prefab, Is.Not.Null, "missing prefab " + kind + ": run SynthGame > Build Run Demo Scene");
        return Track(Object.Instantiate(prefab, position, Quaternion.identity)).GetComponent<Enemy>();
    }

    static EnemyVoice VoiceOf(string kind) {
        switch (kind) {
            case "Flyer": return EnemyVoice.Nyatiti;
            case "Stomper": return EnemyVoice.Sousaphone;
            case "Grunt": return EnemyVoice.Cornet;
            case "Shooter": return EnemyVoice.Bassoon;
            default: return EnemyVoice.Mech;
        }
    }

    MusicConductor PlayDest(double atMs) {
        var dest = AssetDatabase.LoadAssetAtPath<MelodyTrack>("Assets/Game/Data/Music/Dest.mid");
        Assert.That(dest, Is.Not.Null);
        var music = Track(new GameObject("Test Music")).AddComponent<MusicConductor>();
        music.Play(dest);
        music.SetManualTime(atMs);
        return music;
    }

    [UnityTest]
    public IEnumerator EachEnemysAttackSingsItsVoice([ValueSource(nameof(EnemyKinds))] string kind) {
        SpawnEnemy(kind, new Vector2(6f, 1f));
        EnemyVoice voice = VoiceOf(kind);
        for (float t = 0f; t < 12f && !notes.Exists(n => n.voice == voice); t += Time.deltaTime)
            yield return null;
        Assert.That(notes.Exists(n => n.voice == voice), kind + " attacked without its sound");
        Assert.That(notes.TrueForAll(n => n.voice == voice), "only its own voice");
    }

    [UnityTest]
    public IEnumerator EnemyNotesStayOutsideTheChordInEveryOctave() {
        MusicConductor music = PlayDest(0);
        yield return null;
        foreach (double ms in new double[] { 1000, 8000, 15000, 20000, 26000 }) {
            music.SetManualTime(ms);
            int chord = OutsideChord.ChordAt(music.Melody, ms + 30);
            Assert.That(chord, Is.Not.EqualTo(0), "Dest has a chord at " + ms);
            foreach (EnemyVoice voice in System.Enum.GetValues(typeof(EnemyVoice))) {
                for (int i = 0; i < 6; i++) {
                    int midi = GameAudio.PlayEnemy(voice, Vector2.zero);
                    Assert.That(OutsideChord.Has(chord, midi), Is.False, voice + " sang " + MelodyTrack.NoteName(midi) + " over the chord at " + ms);
                    Assert.That(OutsideChord.Has(OutsideChord.DMajor, midi), Is.True, voice + " left D major");
                }
            }
        }
    }

    [UnityTest]
    public IEnumerator EachVoiceSingsInItsOctave() {
        yield return null;
        SoundSettings.SetOctave(EnemyVoice.Bassoon, 3);
        for (int i = 0; i < 10; i++)
            Assert.That(GameAudio.PlayEnemy(EnemyVoice.Bassoon, Vector2.zero), Is.InRange(48, 59));
        SoundSettings.SetOctave(EnemyVoice.Bassoon, 4);
        for (int i = 0; i < 10; i++)
            Assert.That(GameAudio.PlayEnemy(EnemyVoice.Bassoon, Vector2.zero), Is.InRange(60, 71));
    }

    [UnityTest]
    public IEnumerator TheNyatitiBuzzesUntilItDies() {
        Enemy flyer = SpawnEnemy("Flyer", new Vector2(8f, 0f));
        yield return null;
        yield return null;
        Assert.That(GameAudio.BuzzCount, Is.EqualTo(1));
        flyer.Kill();
        yield return new WaitForSeconds(0.8f);
        Assert.That(GameAudio.BuzzCount, Is.EqualTo(0), "the buzz fades out and goes");
    }

    [UnityTest]
    public IEnumerator TheHurtSoundVariesInPitch() {
        var pitches = new List<float>();
        void OnHurt(float pitch) => pitches.Add(pitch);
        GameAudio.HurtPlayed += OnHurt;
        try {
            yield return null;
            for (int i = 0; i < 4; i++) {
                player.GetComponent<Damageable>().TakeHit(new DamageInfo { amount = 1f, point = Vector2.zero });
                yield return new WaitForSeconds(0.7f);
            }
        }
        finally {
            GameAudio.HurtPlayed -= OnHurt;
        }
        Assert.That(pitches.Count, Is.EqualTo(4));
        Assert.That(pitches, Is.All.InRange(Mathf.Pow(2f, -2f / 12f) - 0.001f, Mathf.Pow(2f, 2f / 12f) + 0.001f));
        Assert.That(pitches.Exists(p => Mathf.Abs(p - pitches[0]) > 0.001f), "not the same pitch every time");
    }

    [UnityTest]
    public IEnumerator TheAmbienceFadesInWhilePlaying() {
        Assert.That(GameAudio.InGame, Is.True, "a player and no title screen");
        yield return new WaitForSeconds(0.5f);
        Assert.That(GameAudio.AmbienceLevel, Is.GreaterThan(0f));
        Object.Destroy(player.gameObject);
        yield return null;
        Assert.That(GameAudio.InGame, Is.False);
    }

    [UnityTest]
    public IEnumerator HitEchoReplaysTheLandedNoteOctavesAway() {
        SoundSettings.HitEcho = true;
        SoundSettings.HitEchoOctaves = -1;
        var echoes = new List<float>();
        void OnEcho(float hz) => echoes.Add(hz);
        HitEcho.Played += OnEcho;

        var target = Track(new GameObject("Test Target"));
        target.transform.position = new Vector3(2.5f, 0f, 0f);
        target.AddComponent<BoxCollider2D>().size = new Vector2(1f, 1f);
        target.AddComponent<Health>();
        target.AddComponent<Damageable>();
        var weapon = player.gameObject.AddComponent<EnvelopeWeapon>();
        weapon.AimDirection = Vector2.right;
        weapon.ApplyPatch(new SynthPatch { shape = EnvelopeShapeKind.Pad, waveform = Waveform.Sine });
        try {
            weapon.Gate = true;
            for (float t = 0f; t < 2f && echoes.Count == 0; t += Time.deltaTime)
                yield return null;
            weapon.Gate = false;
        }
        finally {
            HitEcho.Played -= OnEcho;
        }
        Assert.That(echoes.Count, Is.GreaterThan(0), "a note landed");
        Assert.That(echoes[0], Is.EqualTo(weapon.CurrentVoice.pitchHz * 0.5f).Within(0.01f), "an octave below the note");
    }
}
#endif
