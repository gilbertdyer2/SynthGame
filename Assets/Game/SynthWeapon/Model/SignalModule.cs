// Effect pedals slotted into the patch's signal chain. Order matters: each module
// processes every hit produced by the modules before it.
public enum SignalModule { None, Delay, Distortion }

// The Special button's mod slot (a meta-progression unlock)
public enum ModTarget { None, Vibrato }
