# 5챕터 부적 그림 8장 만들기 (C-73, C-82 무늬를 빨간 글씨로)
#   원본 : Tools/art_temp/source/Bujeok_1213/original.png (네모) · circle.png (동그라미), Antigravity CLI(agy) 그림 도구로 만든 흰 배경 그림 (C-82)
#          (예전 C-73 원본은 source/Bujeok_1130, 사용자가 Gemini 앱으로 만든 그림)
#   결과 : Assets/Sprites/Chapter5/Ch5_Bujeok_Original.png + Ch5_Bujeok_Wrong_{OOX..XXX}.png (1024×1024, 투명 배경)
#   O/X 순서 : F1 네모 외곽 · F2 안쪽 무늬 · F3 갈색 테두리
#     F1 X = 동그라미 그림, F2 X = 안쪽 무늬를 종이색으로 지움, F3 X = 테두리를 파랑으로
#   두 그림의 색을 맞춰요 : 종이 노랑 · 테두리 갈색은 네모 그림 색, 무늬는 부적 글씨처럼 빨강 (C-82, 무늬 색은 판정 안 함)
# 실행 : py -3 Tools/art_temp/make_bujeok_variants.py
import os
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Tools", "art_temp", "source", "Bujeok_1213")
OUT = os.path.join(ROOT, "Assets", "Sprites", "Chapter5")

PAPER = np.array([251, 189, 78], float)     # 종이 노랑 (네모 그림)
BROWN = np.array([114, 68, 32], float)      # 테두리 갈색 (네모 그림)
BLUE = np.array([47, 107, 224], float)      # 틀린 테두리 색
RED = np.array([214, 38, 32], float)        # 부적 글씨 빨강 (C-82)
CANVAS, SIZE = 1024, 820                     # 예전 부적과 같은 캔버스 · 긴 변 크기


def median(a, mask):
    return np.median(a[mask], axis=0)


def analyse(path):
    """흰 배경 · 테두리 · 무늬 · 종이로 나눠요"""
    rgb = np.asarray(Image.open(path).convert("RGB"), float)
    near_white = rgb.min(axis=2) > 215
    lab, _ = ndimage.label(near_white)
    edge = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    bg = np.isin(lab, edge[edge > 0])
    obj = ~bg

    # 종이색 : 물체 안의 밝은 색
    bright = obj & (rgb.mean(axis=2) > 140)
    paper_src = median(rgb, bright)
    ink = obj & (np.linalg.norm(rgb - paper_src, axis=2) > 60)
    lab, n = ndimage.label(ink)
    touch = ndimage.binary_dilation(bg, iterations=2)
    ring_ids = np.unique(lab[touch & ink])
    ring = np.isin(lab, ring_ids[ring_ids > 0])
    pattern = ink & ~ring
    return rgb, bg, obj, paper_src, ring, pattern


def render(path, erase_pattern, border):
    rgb, bg, obj, paper_src, ring, pattern = analyse(path)
    ring_src = median(rgb, ring & (np.linalg.norm(rgb - paper_src, axis=2) > 120))
    pat_src = median(rgb, pattern & (np.linalg.norm(rgb - paper_src, axis=2) > 120)) if pattern.any() else ring_src

    ring_zone = ndimage.binary_dilation(ring, iterations=3)
    pat_zone = ndimage.binary_dilation(pattern, iterations=3) & ~ring_zone

    def mix(src_ink):
        d = src_ink - paper_src
        return np.clip(((rgb - paper_src) @ d) / (d @ d), 0, 1)[..., None]

    out = np.empty_like(rgb)
    out[:] = PAPER
    t = mix(ring_src)
    out = np.where(ring_zone[..., None], PAPER + (border - PAPER) * t, out)
    tp = mix(pat_src)
    pat_color = PAPER if erase_pattern else PAPER + (RED - PAPER) * tp
    out = np.where(pat_zone[..., None], pat_color, out)

    # 바깥 가장자리 : 흰 배경과 섞인 테두리 → 테두리 색 + 반투명
    white = median(rgb, bg)
    band = bg & ndimage.binary_dilation(obj, iterations=4)
    g = (white - rgb) @ (white - ring_src) / ((white - ring_src) @ (white - ring_src))
    alpha = np.where(obj, 1.0, np.where(band, np.clip(g, 0, 1), 0.0))
    out = np.where(band[..., None], border, out)

    img = Image.fromarray(np.dstack([np.clip(out, 0, 255), alpha * 255]).astype(np.uint8), "RGBA")
    img = img.crop(img.getchannel("A").point(lambda a: 255 if a > 12 else 0).getbbox())
    scale = SIZE / max(img.size)
    img = img.convert("RGBa").resize((round(img.width * scale), round(img.height * scale)), Image.LANCZOS).convert("RGBA")
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.paste(img, ((CANVAS - img.width) // 2, (CANVAS - img.height) // 2))
    return canvas


def main():
    for f1 in "OX":
        for f2 in "OX":
            for f3 in "OX":
                src = os.path.join(SRC, "original.png" if f1 == "O" else "circle.png")
                img = render(src, erase_pattern=f2 == "X", border=BROWN if f3 == "O" else BLUE)
                name = "Ch5_Bujeok_Original.png" if f1 + f2 + f3 == "OOO" else f"Ch5_Bujeok_Wrong_{f1}{f2}{f3}.png"
                img.save(os.path.join(OUT, name))
                print(name, img.size, img.getchannel("A").getbbox())


if __name__ == "__main__":
    main()
