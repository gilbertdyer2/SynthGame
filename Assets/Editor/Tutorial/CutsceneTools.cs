#if UNITY_EDITOR
using System.IO;
using UnityEngine;

// tools/unity.sh method CutsceneTools.WritePngs -cutsceneOut <folder>: every state of every still
// of the intro cutscene as a PNG (to look at them without playing)
public static class CutsceneTools
{
    public static void WritePngs() {
        string[] args = System.Environment.GetCommandLineArgs();
        string folder = "Logs/cutscene";
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-cutsceneOut") folder = args[i + 1];
        }
        Directory.CreateDirectory(folder);
        CutsceneStills.Still[] stills = CutsceneStills.All();
        for (int s = 0; s < stills.Length; s++) {
            for (int k = 0; k < stills[s].states.Length; k++) {
                var canvas = new CutsceneCanvas();
                stills[s].states[k](canvas);
                Texture2D t = canvas.ToTexture();
                File.WriteAllBytes(Path.Combine(folder, (s + 1).ToString("00") + "-" + k + ".png"), t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
        }
        Debug.Log("SymphonyCI: cutscene stills written to " + folder);
    }
}
#endif
