using UnityEngine;

// How rare a module drop is. Rarer modules roll wider knob windows and can level higher
// (the numbers live in SynthTuning).
public enum Rarity { Common, Rare, Epic, Legendary }

public static class RarityInfo
{
    public static Color DisplayColor(Rarity rarity) {
        switch (rarity) {
            case Rarity.Rare:      return new Color(0.35f, 0.65f, 1f);
            case Rarity.Epic:      return new Color(0.75f, 0.45f, 1f);
            case Rarity.Legendary: return new Color(1f, 0.7f, 0.2f);
            default:               return new Color(0.75f, 0.75f, 0.78f);
        }
    }

    public static string Short(Rarity rarity) {
        return rarity.ToString().Substring(0, 1);
    }
}
