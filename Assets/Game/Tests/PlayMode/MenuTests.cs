#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The title screen and the pause menu in the city demo: Return to Main Menu asks before leaving
// a city run and goes straight back from the training room; the title screen freezes the game
public class MenuTests
{
    const string ScenePath = "Assets/Scenes/City_Demo.unity";

    RunManager run;
    PauseMenu pause;
    LaunchMenu title;

    IEnumerator Load() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > City > Build City Demo Scene");
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = RunManager.Instance;
        pause = PauseMenu.Current;
        title = LaunchMenu.Current;
        Assert.That(run, Is.Not.Null);
        Assert.That(pause, Is.Not.Null, "the scene has a pause menu");
        Assert.That(title, Is.Not.Null, "the scene has a title screen");
        Assert.That(title.IsOpen, Is.False, "batch mode skips the title screen");
    }

    // Leave an empty scene behind: tests that build their own objects run in whatever is loaded
    [UnityTearDown]
    public IEnumerator TearDown() {
        Time.timeScale = 1f;
        SynthAudio.Muted = false;
        DevMode.Reset();
        Scene city = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("Empty"));
        yield return SceneManager.UnloadSceneAsync(city);
        Time.timeScale = 1f;
    }

    [UnityTest]
    public IEnumerator LeavingACityRunAsksFirst() {
        yield return Load();
        run.StartGenerated(new StretchSettings { seed = 7, rooms = 3 });
        yield return null;
        pause.SetOpen(true);
        pause.ReturnToMainMenu();
        Assert.That(pause.AskingToLeave, Is.True, "a city run asks before leaving");
        Assert.That(title.IsOpen, Is.False);
        pause.ReturnToMainMenu(true);
        Assert.That(pause.Open, Is.False);
        Assert.That(title.IsOpen, Is.True);
        Assert.That(Time.timeScale, Is.EqualTo(0f), "the title screen freezes the game");
    }

    [UnityTest]
    public IEnumerator TrainingRoomGoesStraightBack() {
        yield return Load();
        if (!run.HasTraining)
            Assert.Ignore("No training room in the scene");
        run.StartTraining();
        yield return null;
        pause.SetOpen(true);
        pause.ReturnToMainMenu();
        Assert.That(pause.AskingToLeave, Is.False);
        Assert.That(title.IsOpen, Is.True);
    }
}
#endif
