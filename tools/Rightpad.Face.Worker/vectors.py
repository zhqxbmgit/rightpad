"""V3 numerical test vectors only. No model, device, image, identity or output."""
import math
import struct
from types import SimpleNamespace as Record

BODY = struct.Struct("<II11d")
NAMES = ("eyeBlinkLeft", "eyeBlinkRight", "browInnerUp", "browOuterUpLeft",
         "browOuterUpRight", "jawLeft", "jawRight")
VISIBLE, COVER = 1, 2
WIDTH, HEIGHT = 640, 480


def pack_result(result, jaw_visible):
    """Read the named fields of a synthetic FaceLandmarkerResult-shaped object."""
    faces, groups = result.face_landmarks, result.face_blendshapes
    if len(faces) != len(groups) or len(faces) > 1:
        raise ValueError("unpaired face data")
    if not faces:
        return bytes(BODY.size)
    points = faces[0]
    if len(points) != 478:
        raise ValueError("landmark layout")
    scores = {}
    for cat in groups[0]:
        name = cat.category_name
        if name not in NAMES:
            continue
        if name in scores or not 0 <= cat.score <= 1:
            raise ValueError("invalid category")
        scores[name] = cat.score

    def xy(i):
        p = points[i]
        if not (0 <= p.x <= 1 and 0 <= p.y <= 1):
            raise ValueError("bad anchor")
        return p.x * WIDTH, p.y * HEIGHT

    # Only the generated, unmirrored test geometry has known visibility.
    x0, y0 = xy(33)
    x1, y1 = xy(263)
    dx, dy = x1-x0, y1-y0
    span = math.hypot(dx, dy)
    if dx <= 0 or span < 1:
        raise ValueError("degenerate eye axis")
    cx, cy = (x0+x1)/2, (y0+y1)/2
    flags = 0

    def distance(top, bottom):
        x, y = xy(top)
        u, v = xy(bottom)
        return ((v-y)*dx - (u-x)*dy) / (span*span)

    # Fixture-only consistency probes. Do not infer real visibility from a mesh.
    gaps = (distance(386,374), distance(159,145))
    if all(0 <= gap <= .25 and abs((1-scores.get(name,0))*.1-gap) <= .04
           for name, gap in zip(NAMES[:2], gaps)):
        flags |= 256
    lifts = (distance(334,263), distance(105,33))
    if all(abs(.12 + scores.get(name,0)*.1 - lift) <= .04
           for name, lift in zip(NAMES[3:5], lifts)):
        flags |= 512
    offset = None
    if jaw_visible:
        x, y = xy(152)
        offset = ((x-cx)*dx + (y-cy)*dy) / (span*span)
        flags |= 1024
    values = [scores.get(name) for name in NAMES] + [offset]
    flags |= sum(1 << i for i, value in enumerate(values) if value is not None)
    return BODY.pack(VISIBLE, flags, cx/WIDTH, cy/HEIGHT, span/WIDTH,
                     *(0 if value is None else value for value in values))


def check_adapter(result):
    # Exercise malformed input before encoding. The manager separately tests bad wire data.
    points, group = result.face_landmarks[0], result.face_blendshapes[0]

    def encode(faces, categories):
        return pack_result(Record(face_landmarks=faces, face_blendshapes=categories), True)

    invalid = points.copy()
    invalid[33] = invalid[263]
    for faces, groups in (([points], []), ([points]*2, [group]*2), ([points[:-1]], [group]),
                          ([invalid], [group]), ([points], [group+group[:1]]),
                          ([points], [[Record(category_name=NAMES[0], score=math.nan)]])):
        try:
            encode(faces, groups)
        except ValueError:
            continue
        raise ValueError("accepted invalid fixture")
    unknown = Record(category_name="unknown", score=.98)
    if encode([], []) != bytes(BODY.size) or encode([points], [group+[unknown]]) != pack_result(result, True):
        raise ValueError("empty or unrelated category")
    if BODY.unpack(encode([points], [group[:-1]]))[1] & 1:
        raise ValueError("missing category became zero")
    conflict = points.copy()
    conflict[374] = conflict[386]
    if BODY.unpack(encode([conflict], [group]))[1] & 256:
        raise ValueError("contradictory eye geometry")


def sample(step, scenario):
    # Schedule by dispatched result, independent of skipped waiting frames.
    s = [0.] * 7
    cx = 320
    jaw_visible = True
    if scenario == 'Observation':
        # Non-person fixtures only. Include independent strong actions, a
        # missing eye, mask, contradictory jaw geometry and a missing brow.
        stage = ((step - 1) // 5) % 11
        cx = 240
        if stage in (1, 2):
            s[stage - 1] = .95
        if stage in (3, 6, 7, 8):
            s[2:5] = [.9]*3
        if stage in (4, 5):
            s[stage+1] = .95
        if stage == 6:
            s[5], jaw_visible = .94, False
        if stage == 8:
            s[5:7] = [.86,.85]
        if stage == 9:
            s[0] = .95
    elif scenario == 'Sequence':
        for start, action in ((7,0),(16,1),(25,2),(34,5),(43,6)):
            if start <= step < start + 6:
                s[action] = .95
                if action < 2:
                    s[1-action] = .48
                if action == 2:
                    s[3:5] = [.93,.92]
    elif scenario == 'QuietJaw':
        if step >= 7:
            s[5:7] = [.12,.01]
    elif scenario == 'LateBrow':
        if step == 7:
            s[2:5] = [.9]*3
    elif scenario == 'Blink':
        if step == 7:
            s[0] = .95
        if step == 8:
            s[:2] = [.95,.98]
        if 9 <= step < 15:
            s[1] = .95
    elif scenario == 'Mask':
        s[5] = .97
        jaw_visible = False
        if 9 <= step < 13:
            s[2:5] = [.9]*3
    elif step >= 7:
        s[2:5] = [.9]*3
        if (step >= 10 and scenario in ('Jump','QuickJump')) or (10 <= step < 28 and scenario == 'Return'):
            cx = 480
        if step >= 10 and scenario == 'Cover':
            return BODY.pack(COVER, 0, *([0.]*11))

    points = [None]*478

    def point(i, x, y):
        points[i] = Record(x=(cx+160*x)/WIDTH, y=(190+160*y)/HEIGHT)
    point(33,-.5,0)
    point(263,.5,0)
    point(386,.3,0)
    point(374,.3,(1-s[0])*.1)
    point(159,-.3,0)
    point(145,-.3,(1-s[1])*.1)
    point(334,.5,-.12-s[3]*.1)
    point(105,-.5,-.12-s[4]*.1)
    point(152,.15*(s[5]-s[6]),.9)
    group = [Record(category_name=k,score=v) for k,v in zip(NAMES,s)]
    if scenario == 'Observation' and stage in (7, 9):
        del group[1 if stage == 7 else 2]
    result = Record(face_landmarks=[points],face_blendshapes=[group[::-1]])
    if scenario == 'Sequence' and step == 1:
        check_adapter(result)
    data = bytearray(pack_result(result, jaw_visible))
    if step == 10:
        if scenario == 'BadValue':
            struct.pack_into('<d', data, 32, float('nan'))
        if scenario == 'MissingFlag':
            data[4] &= ~4
        if scenario == 'BadFlags':
            data[7] |= 128
    return bytes(data)
