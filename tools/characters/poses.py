# Custom poses for SmuckoDome, exec'd by build_chars.py (arm, poses, fwd, up, left, aim_bone, derive, math).


def arms_forward(a, i):
    for side, s in (("Left", 1), ("Right", -1)):
        aim_bone(a, side + "Arm", fwd + up * 0.0 + left * s * 0.28)
        d2 = fwd + up * 0.3 + left * s * 0.02
        aim_bone(a, side + "ForeArm", d2)
        aim_bone(a, side + "Hand", d2)


n_idle = len(poses["idle"])
n_walk = len(poses["walk"])
poses["holding-both"] = derive(arm, poses["idle"], list(range(0, n_idle, 4)), arms_forward)
poses["holding-walk"] = derive(arm, poses["walk"], list(range(0, n_walk, 2)), arms_forward)


def hands_on_lap(a, i):
    for side, s in (("Left", 1), ("Right", -1)):
        aim_bone(a, side + "Arm", fwd * 0.45 - up * 1.0 + left * s * 0.12)
        aim_bone(a, side + "ForeArm", fwd * 1.0 - up * 0.25 - left * s * 0.05)
        aim_bone(a, side + "Hand", fwd * 1.0 - up * 0.3)


poses["sit"] = derive(arm, poses["drive"], list(range(0, len(poses["drive"]), 4)), hands_on_lap)


def flail(a, i):
    w = math.sin(i * 1.3) * 0.25
    for side, s in (("Left", 1), ("Right", -1)):
        aim_bone(a, side + "Arm", up * 1.0 + left * s * (0.9 + w * s) + fwd * 0.1)
        aim_bone(a, side + "ForeArm", up * 1.0 + left * s * (0.5 - w * s) - fwd * 0.1)
        aim_bone(a, side + "UpLeg", -up * 1.0 + left * s * 0.35 + fwd * (0.25 + w * s))
        aim_bone(a, side + "Leg", -up * 1.0 + left * s * 0.2 - fwd * (0.35 - w * s))


poses["fall"] = derive(arm, poses["idle"], list(range(0, n_idle, 4)), flail)
poses["emote-yes"] = poses["interact-right"]
poses["_steps"] = {"holding-both": 4, "holding-walk": 2, "sit": 4, "fall": 4}
