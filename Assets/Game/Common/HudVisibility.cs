// Whether the game's HUD is drawn at all (the dev panel's Hide HUD, F2): the rack strip, health,
// dash and wave readouts, the help plate, damage numbers, enemy health bars and the range ring.
// Menus (pause, launch) and the dev panel itself stay, so the HUD can always be brought back.
public static class HudVisibility
{
    public static bool Hidden { get; private set; }
    public static event System.Action Changed;

    public static void Set(bool hidden) {
        if (hidden == Hidden)
            return;
        Hidden = hidden;
        Changed?.Invoke();
    }

    public static void Toggle() => Set(!Hidden);
}
