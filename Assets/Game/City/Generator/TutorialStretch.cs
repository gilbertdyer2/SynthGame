using UnityEngine;

// The tutorial's stretch: always the same rooms in the same order (StretchGenerator.RunTutorial),
// built with these settings. Also the numbers its lessons share with the game.
public static class TutorialStretch
{
    public const int Seed = 7;

    // Chorus as the tutorial hands it out: its Spread knob on this notch gives three voices, fanned
    // (ChorusSpread degrees apart) so that from a few metres away they cover three things standing
    // StretchGenerator.TrioSpacing apart. TutorialStretchTests checks the two agree.
    public const int ChorusNotch = 5;
    public const int ChorusVoices = 3;
    public const float ChorusSpread = 19.375f;
    // The Distortion the tutorial hands out: Grit well up, so the order shows plainly in its bonus numbers
    public const int DistortionNotch = 6;

    public static StretchSettings Settings() => new StretchSettings {
        tutorial = true, seed = Seed, area = "terraces", flow = "breathing", size = 1f, alleys = 0f, indoor = 0f, indoorRuns = 0f,
        specials = 0f, time = "morning", weather = "clear", veils = "all", fights = true, ending = false, useVariants = false,
    };

    public static Stretch Generate() => StretchGenerator.Generate(Settings(), RoomCatalog.Default, Seed);
}
