"""5챕터 흑화 도깨비 : 아트팀 그림(11/30, C-69)을 게임 규격에 맞춰요.

원본 : Tools/art_temp/source/DarkDokkaebi_1130/ (아트팀이 보낸 그대로)
  몸 4장 → Assets/Sprites/Chapter5/Char_Dokkaebi_Dark*.png
    예전 도깨비 그림(980 x 956)과 같은 캔버스 · 같은 키(머리 끝 ~ 발끝) · 같은 머리 위치로 맞춰요.
    그래서 씬 배치 값은 그대로예요.
  얼굴 3장 → Assets/Sprites/Chapter5/Char_DokkaebiFace_<표정>_Dark.png
    몸 그림에서 머리만 오려요. 아트팀 얼굴(Characters/Char_DokkaebiFace_Normal)과 머리 모양이 같아서
    그 얼굴의 테두리를 틀로 써요 : 틀 밖은 지우고, 목도리 · 방망이 · 손 · 쪽지가 가린 턱은
    옆 피부색으로 채운 뒤 틀의 검은 테두리로 닫아요.
실행 : py -3 Tools/art_temp/fit_dark_dokkaebi_art.py
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SRC = "Tools/art_temp/source/DarkDokkaebi_1130"
OUT = "Assets/Sprites/Chapter5"
OLD = "Assets/Sprites/Characters"

# (아트팀 파일, 게임 파일, 크기 · 자리를 맞출 예전 그림)
BODIES = [
    ("Dokkaebi_EmptyHand", "Char_Dokkaebi_Dark", "Char_Dokkaebi_NoBat"),
    ("DarkDokkaebi", "Char_Dokkaebi_DarkBat", "Char_Dokkaebi_Normal"),
    ("DarkDokkaebi_Think", "Char_Dokkaebi_DarkThink", "Char_Dokkaebi_Think"),
    ("DarkDokkaebi_Swing", "Char_Dokkaebi_DarkSwing", "Char_Dokkaebi_Swing"),
]
# 대사 얼굴 : 표정마다 어느 몸 그림의 얼굴을 쓰는지 (결정 기록 C-69)
FACES = [
    ("Normal", "DarkDokkaebi"),         # 송곳니 · 찡그린 눈썹
    ("Proud", "Dokkaebi_EmptyHand"),    # 혀를 살짝 내밀고 뿌듯
    ("Tease", "DarkDokkaebi_Swing"),    # 입을 벌리고 혀를 내밀며 놀림
]


def load(path):
    a = np.array(Image.open(path).convert("RGBA"))
    a[a[..., 3] <= 3] = 0                       # 거의 안 보이는 먼지 점은 지워요
    return a


def hair(a, red):
    """머리 불(맨 위 덩어리)의 위치 : 왼쪽, 위, 오른쪽, 아래, 가운데 x"""
    r, g, b, al = (a[..., i].astype(int) for i in range(4))
    if red:
        m = (r > 200) & (g < 60) & (b < 60) & (al > 200)
    else:
        m = (r > 220) & (g > 190) & (b < 180) & (b > 100) & (al > 200) & (r - b > 60)
    lab, _ = ndimage.label(m)
    ys, xs = np.nonzero(m)
    k = lab[ys[ys.argmin()], xs[ys.argmin()]]
    ys, xs = np.nonzero(lab == k)
    return xs.min(), ys.min(), xs.max(), ys.max(), xs.mean()


def feet(a):
    return np.nonzero(a[..., 3].max(1) > 128)[0].max()


def place(a, scale, ox, oy, size):
    """그림을 scale 배로 줄여 캔버스의 (ox, oy)에 놓아요"""
    im = Image.fromarray(a)
    if abs(scale - 1) > 1e-3:
        im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
    can = Image.new("RGBA", size, (0, 0, 0, 0))
    can.alpha_composite(im, (round(ox), round(oy)))
    return np.array(can), im.size


def fit_body(src, out, old):
    a = load(f"{SRC}/{src}.png")
    o = load(f"{OLD}/{old}.png")
    _, oy0, _, _, ocx = hair(o, False)
    ofeet = feet(o)
    _, y0, _, _, cx = hair(a, True)
    s = (ofeet - oy0) / (feet(a) - y0)          # 머리 끝 ~ 발끝 키를 예전과 같게
    ox, oy = ocx - cx * s, oy0 - y0 * s
    # 방망이 끝이 캔버스 밖으로 나가면 안쪽으로 조금 밀어요
    ys, xs = np.nonzero(a[..., 3] > 0)
    left, right = ox + xs.min() * s, ox + xs.max() * s
    W, H = o.shape[1], o.shape[0]
    if left < 2:
        ox += 2 - left
    elif right > W - 3:
        ox -= right - (W - 3)
    res, _ = place(a, s, ox, oy, (W, H))
    Image.fromarray(res).save(f"{OUT}/{out}.png")
    print(f"{out}: {W}x{H}, 배율 {s:.3f}, 위치 ({ox:.0f}, {oy:.0f})")


def make_face(expr, src):
    t = np.array(Image.open(f"{OLD}/Char_DokkaebiFace_Normal.png").convert("RGBA"))
    th, tw = t.shape[:2]
    tx0, ty0, tx1, ty1, tcx = hair(t, False)
    a = load(f"{SRC}/{src}.png")
    x0, y0, x1, _, cx = hair(a, True)
    s = (tx1 - tx0) / (x1 - x0)                 # 머리 불 너비로 크기를 맞춰요
    c, _ = place(a, s, tcx - cx * s, ty0 - y0 * s, (tw, th))

    rgb = c[..., :3].astype(int)
    al = c[..., 3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    tmask = t[..., 3] > 128                      # 아트팀 얼굴의 머리 모양 (틀)
    line = (al > 128) & (rgb.max(-1) < 90)       # 검은 테두리 · 선
    paint = (al > 128) & ~line
    lab, n = ndimage.label(paint)

    # 얼굴 피부 : 두 눈 사이(이마 아래) 한 점에서 이어진 피부 덩어리
    eye = (r > 200) & (g < 60) & (b < 60) & (al > 200)
    eye[: ty1 + 20] = False                      # 머리 불은 빼고 눈만
    ey = np.nonzero(eye)[0]
    eye_top = ey.min()
    seed = (eye_top - 10, int(tcx))
    face_id = lab[seed]
    assert face_id, f"{expr}: 얼굴 피부 시작점을 못 찾았어요 {seed}"

    # 가리는 것 : 눈 아래쪽에 있는 큰 덩어리 중 얼굴 피부 · 눈 · 혀가 아닌 것 (목도리, 손, 쪽지, 방망이)
    cover = np.zeros_like(paint)
    sizes = ndimage.sum(paint, lab, range(1, n + 1))
    objs = ndimage.find_objects(lab)
    for i, sl in enumerate(objs, start=1):
        if i == face_id:
            continue
        m = lab[sl] == i
        if sizes[i - 1] >= 80 and tmask[sl][m].mean() < 0.5:   # 대부분 머리 밖 (방망이 가시 등)
            cover[sl] |= m
            continue
        if sizes[i - 1] < 600:
            continue
        cr, cg, cb = (ch[sl][m].mean() for ch in (r, g, b))
        red = cr > 200 and cg < 80 and cb < 80
        pink = cr > 200 and cr - cg > 50 and cb < 200
        brown = cr > 110 and cr - cb > 45 and cg < 150 and not pink
        top = sl[0].start
        if red or pink:
            continue
        if brown or top > eye_top:
            cover[sl] |= m
    # 가리는 것의 테두리도 같이 지워요 (선 두께만큼)
    near = ndimage.binary_dilation(cover, iterations=9)
    cover |= near & line
    # 눈 아래에서 가리는 것이 시작되면 그 아래 줄은 모두 가린 곳이에요 (목도리 밑 조각 · 그림자까지)
    low = cover.copy()
    low[:eye_top] = False
    cover |= np.maximum.accumulate(low, axis=0)
    clip = ndimage.binary_dilation(tmask, iterations=8)   # 틀보다 조금 넓게 : 새 그림의 테두리를 살려요
    cover = ndimage.binary_dilation(cover, iterations=4) & clip   # 선 가장자리의 흐린 자국까지

    # 턱 : 새 그림의 옆 선이 끝나는 곳에서 같은 기울기로 이어지는 곡선을 그려 닫아요
    keep = (al > 128) & clip & ~cover
    dark = rgb.max(-1) < 90

    def side(sign):
        """옆 선(왼쪽 -1, 오른쪽 +1)이 눈 아래로 남아 있는 곳 : [(바깥 x, y)]. 손 · 방망이에 가려 끊긴 곳은 건너뛰어요"""
        pts = []
        for y in range(eye_top, th):
            xs = np.nonzero(keep[y])[0]
            if len(xs) == 0:
                break
            x = xs.min() if sign < 0 else xs.max()
            if pts and abs(x - pts[-1][0]) > 4 + 2 * (y - pts[-1][1]):
                continue                               # 갑자기 튀는 점은 선이 아니에요
            if dark[y, x - 3 * sign]:
                pts.append((x, y))
        return pts

    def width(pts, sign):
        runs = []
        for x, y in pts:
            k = 0
            while dark[y, x - k * sign]:
                k += 1
            runs.append(k)
        return float(np.median(runs))

    L, R = side(-1), side(1)
    w = (width(L, -1) + width(R, 1)) / 2
    (xl, yl), (xr, yr) = L[-1], R[-1]
    xl, xr = xl + w / 2, xr - w / 2                    # 선의 가운데
    yb = np.nonzero(tmask.any(1))[0].max() - w / 2     # 턱 끝 높이는 아트팀 얼굴과 같게
    cxb = (xl + xr) / 2

    def curve(x0, y0, pts, toward):
        n = min(25, len(pts) - 1)
        dx, dy = pts[-1][0] - pts[-1 - n][0], pts[-1][1] - pts[-1 - n][1]
        d = np.hypot(dx, dy)
        dx, dy = dx / d, dy / d
        l1, l2 = (yb - y0) * 0.6, abs(cxb - x0) * 0.55
        p0, p1 = np.array([x0, y0]), np.array([x0 + dx * l1, y0 + dy * l1])
        p2, p3 = np.array([cxb - toward * l2, yb]), np.array([cxb, yb])
        tt = np.linspace(0, 1, 80)[:, None]
        return ((1 - tt) ** 3 * p0 + 3 * (1 - tt) ** 2 * tt * p1 + 3 * (1 - tt) * tt ** 2 * p2 + tt ** 3 * p3)

    cl = curve(xl, yl, L, 1)
    cr = curve(xr, yr, R, -1)
    K = 4                                              # 4배로 그려 줄이면 가장자리가 부드러워요
    poly = [tuple(p * K) for p in np.vstack([cl, cr[::-1]])]
    chin_im = Image.new("L", (tw * K, th * K), 0)
    ImageDraw.Draw(chin_im).polygon(poly, fill=255)
    chin = np.array(chin_im.resize((tw, th), Image.LANCZOS)).astype(float) / 255
    stroke_im = Image.new("L", (tw * K, th * K), 0)
    sd = ImageDraw.Draw(stroke_im)
    for cv in (cl, cr):
        pts = [tuple(p * K) for p in cv]
        sd.line(pts, fill=255, width=round(w * K), joint="curve")
        for p in (pts[0], pts[-1]):
            r0 = w * K / 2
            sd.ellipse([p[0] - r0, p[1] - r0, p[0] + r0, p[1] + r0], fill=255)
    stroke = np.array(stroke_im.resize((tw, th), Image.LANCZOS)).astype(float) / 255

    yy, xx = np.mgrid[0:th, 0:tw]
    above = yy < yl + (xx - xl) * (yr - yl) / (xr - xl)   # 두 옆 선 끝을 잇는 줄 위쪽

    # 채우기 : 가려진 곳은 가장 가까운 얼굴 피부 색으로 (선 옆 어두운 가장자리는 빼고)
    skin = ndimage.binary_erosion(lab == face_id, iterations=5)
    _, (iy, ix) = ndimage.distance_transform_edt(~skin, return_indices=True)
    out = c.copy()
    fill = (cover & (above & tmask | (chin > 0))) | ((chin > 0) & ~keep)
    out[fill, :3] = c[iy[fill], ix[fill], :3]
    alpha = np.where(above, np.where(cover, t[..., 3], np.where(clip, al, 0)), 0).astype(float)
    alpha = np.maximum(alpha, chin * 255)
    out[..., 3] = alpha.astype(np.uint8)
    # 턱 위에서 가려졌던 곳(방망이 · 손에 가린 귀 등)은 아트팀 얼굴의 테두리로 닫아요
    tline = (t[..., 3] > 0) & (t[..., :3].max(-1) < 90)
    zone = ndimage.binary_dilation(cover & above, iterations=2) & tline
    zone &= yy < np.where(xx < cxb, yl, yr) - w
    out[zone] = t[zone]
    # 턱 선
    ink = np.array([38, 25, 12], float)
    res = Image.fromarray(out)
    line_layer = np.zeros_like(out)
    line_layer[..., :3] = ink
    line_layer[..., 3] = (stroke * 255).astype(np.uint8)
    res.alpha_composite(Image.fromarray(line_layer))
    out = np.array(res)
    Image.fromarray(out).save(f"{OUT}/Char_DokkaebiFace_{expr}_Dark.png")
    print(f"Char_DokkaebiFace_{expr}_Dark: {src} 얼굴, 배율 {s:.3f}")


if __name__ == "__main__":
    for row in BODIES:
        fit_body(*row)
    for row in FACES:
        make_face(*row)
