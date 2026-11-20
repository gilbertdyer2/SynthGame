#!/usr/bin/env python3
"""Creates the Wwise objects the rack needs, idempotently, through WAAPI.

  FX_Slot3 > FX_Slot2 > FX_Slot1   busses under the Master Audio Bus (audio flows 1 -> 2 -> 3)
  FX_S{s}_K{k}                     RTPCs (0-100): knob k of the module in post-synth slot s
  FX_{Effect}_S{s}                 effect ShareSets, one per effect per slot, knobs bound to
                                   that slot's RTPCs (Delay has FX_Delay{Short,Mid,Long}_S{s}:
                                   Wwise Delay's time can't take an RTPC)
  Shoot/Projectile/Impact_Synth    routed into FX_Slot1; the Rack folder is added to bank Main

The game (RackAudio.cs) swaps ShareSets onto the slot busses with SetBusEffect and sends
each knob as its fraction of the knob's span x 100. Knob order per effect must match
ModuleDef.Defaults() in Assets/Game/SynthWeapon/Model/Rack/ModuleDef.cs.

Usage (Wwise Authoring closed, or point it at another copy of the project):
  WwiseConsole.sh waapi-server <project.wproj> --wamp-port 8095 --http-port 0 &
  python3 -m pip install waapi-client
  python3 tools/wwise_rack_setup.py --port 8095
  WwiseConsole.sh generate-soundbank <project.wproj> --platform Mac Windows
"""
import argparse
from waapi import WaapiClient

SLOTS = 3
KNOBS = 3

# plugin class ids: (pluginID << 16) | (companyID << 4) | type(3 = effect)
DELAY, DISTORTION, PARAM_EQ, FLANGER, COMPRESSOR, ROOMVERB = (106 << 16) | 3, (126 << 16) | 3, (105 << 16) | 3, \
    (125 << 16) | 3, (108 << 16) | 3, (118 << 16) | 3

# effect -> (class, fixed properties, [(knob index, property, [(fraction 0-1, value), ...])])
EFFECTS = {
    "Distortion": (DISTORTION, {"DistortionType": 1, "OutputLevel": -6},
                   [(0, "DistortionDrive", [(0, 10), (1, 90)]),
                    (1, "WetDryMix", [(0, 20), (1, 100)])]),
    "Filter": (PARAM_EQ, {"OnOffBand1": True, "FilterTypeBand1": 0, "OnOffBand2": False, "OnOffBand3": False},
               # cutoff sweeps ~250 Hz .. 16 kHz roughly exponentially
               [(0, "FrequencyBand1", [(0, 250), (0.25, 700), (0.5, 2000), (0.75, 5600), (1, 16000)]),
                (1, "QFactorBand1", [(0, 0.7), (1, 8)])]),
    "Chorus": (FLANGER, {"EnableLFO": True, "DelayTime": 12, "FeedBackLevel": 0, "ModWaveform": 1},
               [(0, "ModFrequency", [(0, 0.3), (1, 1.2)]),
                (1, "ModDepth", [(0, 20), (1, 90)]),
                (2, "WetDryMix", [(0, 20), (1, 60)])]),
    "Compressor": (COMPRESSOR, {"OutputGain": 4, "AttackTime": 0.01, "ReleaseTime": 0.15},
                   [(0, "Threshold", [(0, -24), (1, -2)]),
                    (1, "Ratio", [(0, 1.5), (1, 10)])]),
    "Reverb": (ROOMVERB, {"DryLevel": 0, "ERLevel": -20},
               [(0, "DecayTime", [(0, 0.6), (1, 3.5)]),
                (1, "ReverbLevel", [(0, -30), (1, -4)])]),
}
DELAY_KNOBS = [(1, "Feedback", [(0, 15), (1, 80)]),
               (2, "WetDryMix", [(0, 15), (1, 60)])]
# Must match RackAudio.DelayVariants
DELAY_VARIANTS = {"DelayShort": 0.12, "DelayMid": 0.22, "DelayLong": 0.38}

GP_ROOT = "\\Game Parameters\\Default Work Unit"
FX_ROOT = "\\Effects\\Default Work Unit"
MASTER = "\\Master-Mixer Hierarchy\\Default Work Unit\\Master Audio Bus"
SOUNDS = ["Shoot_Synth", "Projectile_Synth", "Impact_Synth"]


def rtpc_name(slot, knob):
    return f"FX_S{slot}_K{knob + 1}"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8080)
    args = parser.parse_args()
    c = WaapiClient(url=f"ws://127.0.0.1:{args.port}/waapi", allow_exception=True)

    def call(uri, payload=None, options=None):
        return c.call(uri, payload or {}, options=options or {})

    rtpc_support = {}

    def support(class_id, prop):
        key = (class_id, prop)
        if key not in rtpc_support:
            info = call("ak.wwise.core.object.getPropertyInfo", {"classId": class_id, "property": prop})
            rtpc_support[key] = info["supports"]["rtpc"]
        return rtpc_support[key]

    # RTPCs
    params = [{"type": "GameParameter", "name": rtpc_name(s, k),
               "@Min": 0, "@Max": 100, "@InitialValue": 0}
              for s in range(1, SLOTS + 1) for k in range(KNOBS)]
    call("ak.wwise.core.object.set", {
        "objects": [{"object": GP_ROOT, "children": [{"type": "Folder", "name": "Rack", "children": params}]}],
        "onNameConflict": "merge", "listMode": "replaceAll"})

    # Slot busses, nested so audio flows Slot1 -> Slot2 -> Slot3 -> Master
    call("ak.wwise.core.object.set", {
        "objects": [{"object": MASTER, "children": [
            {"type": "Bus", "name": "FX_Slot3", "children": [
                {"type": "Bus", "name": "FX_Slot2", "children": [
                    {"type": "Bus", "name": "FX_Slot1"}]}]}]}],
        "onNameConflict": "merge"})

    def share_set(name, class_id, fixed, knobs, slot):
        props = {"@" + k: v for k, v in fixed.items()}
        rtpcs = []
        for knob, prop, points in knobs:
            mode = support(class_id, prop)
            if mode == "None":
                raise SystemExit(f"{prop} on {name} can't take an RTPC")
            lo = min(v for _, v in points)
            if mode == "Additive":
                # final value = base + curve, so put the base at the bottom of the range
                props["@" + prop] = lo
                ys = [(x, v - lo) for x, v in points]
            else:
                ys = points
            rtpcs.append({
                "type": "RTPC", "name": "",
                "@PropertyName": prop,
                "@ControlInput": f"{GP_ROOT}\\Rack\\{rtpc_name(slot, knob)}",
                "@Curve": {"type": "Curve", "points": [{"x": x * 100, "y": y, "shape": "Linear"} for x, y in ys]},
            })
        obj = {"type": "Effect", "name": name, "classId": class_id, **props}
        if rtpcs:
            obj["@RTPC"] = rtpcs
        return obj

    effects = []
    for slot in range(1, SLOTS + 1):
        for effect, (class_id, fixed, knobs) in EFFECTS.items():
            effects.append(share_set(f"FX_{effect}_S{slot}", class_id, fixed, knobs, slot))
        for variant, seconds in DELAY_VARIANTS.items():
            fixed = {"DelayTime": seconds, "FeedbackEnabled": True}
            effects.append(share_set(f"FX_{variant}_S{slot}", DELAY, fixed, DELAY_KNOBS, slot))
    call("ak.wwise.core.object.set", {
        "objects": [{"object": FX_ROOT, "children": [{"type": "Folder", "name": "Rack", "children": effects}]}],
        "onNameConflict": "merge", "listMode": "replaceAll"})

    # Route the player's synth sounds into the chain
    slot1 = f"{MASTER}\\FX_Slot3\\FX_Slot2\\FX_Slot1"
    for sound in SOUNDS:
        found = call("ak.wwise.core.object.get", {"waql": f'$ from type Sound where name = "{sound}"'},
                     options={"return": ["path"]})["return"]
        for obj in found:
            call("ak.wwise.core.object.set", {"objects": [{"object": obj["path"],
                                                           "@OverrideOutput": True, "@OutputBus": slot1}]})

    # ShareSets not used by any object must be included in a bank explicitly
    call("ak.wwise.core.soundbank.setInclusions", {
        "soundbank": "\\SoundBanks\\Default Work Unit\\Main", "operation": "add",
        "inclusions": [{"object": f"{FX_ROOT}\\Rack", "filter": ["structures"]}]})

    call("ak.wwise.core.project.save")
    print(f"rack: {len(params)} RTPCs, 3 slot busses, {len(effects)} ShareSets, routed {', '.join(SOUNDS)}")
    c.disconnect()


if __name__ == "__main__":
    main()
