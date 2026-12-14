# 플레이 녹화(PlayRecorder)를 소리 있는 mp4 로 묶어요
#   python Tools/sound/make_play_video.py            → Temp/Recording 아래 다 끝난 녹화 전부
#   python Tools/sound/make_play_video.py 1챕터 4챕터 → 그 이름만
# 입력: Temp/Recording/<이름>/frame_*.jpg (초당 24장), audio.f32 (32비트 실수 PCM), audio.txt ("샘플레이트 채널수"), done.txt
# 출력: Recordings/플레이영상_<이름>.mp4 (git 에 안 올려요)
#
# 소리 크기 (12/13) : 영상마다 소리 크기가 들쭉날쭉했어요 (11/18 영상은 크고, 11/25 영상은 작거나 없음).
#   두 번 돌려서 맞춰요 : 1) ffmpeg loudnorm 으로 지금 크기를 재고 2) 그 값으로 전체를 같은 비율로 키우거나 줄여요.
#   목표 TARGET_LUFS(-24, 방송 기준 근처, 11/18 영상보다 2dB 작게), 가장 큰 순간은 PEAK_DB(-3) 아래로.
#   팀이 "소리가 너무 크다"고 하면 TARGET_LUFS 를 더 낮춰요 (예 -27).
#   소리가 거의 없으면(가장 큰 값이 -60dB 아래) 경고하고 크기는 그대로 둬요 → 녹음이 안 된 것이니 다시 찍어요.
import json
import os
import subprocess
import sys

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
REC = os.path.join(ROOT, "Temp", "Recording")
OUT = os.path.join(ROOT, "Recordings")
FPS = 24
TARGET_LUFS = -24.0
PEAK_DB = -3.0
LRA = 11.0
SILENT_DB = -60.0


def peak_db(path):
    """audio.f32 의 가장 큰 값 (dBFS). 조금씩 나눠 읽어요"""
    peak = 0.0
    with open(path, "rb") as f:
        while True:
            chunk = f.read(1 << 22)
            if not chunk:
                break
            a = np.frombuffer(chunk[: len(chunk) // 4 * 4], dtype="<f4")
            if a.size:
                peak = max(peak, float(np.abs(a).max()))
    return 20 * np.log10(peak) if peak > 0 else float("-inf")


def measure(audio_in):
    """loudnorm 1번째 : 지금 소리 크기를 재요"""
    cmd = ["ffmpeg", "-hide_banner", "-nostats", *audio_in,
           "-af", f"loudnorm=I={TARGET_LUFS}:TP={PEAK_DB}:LRA={LRA}:print_format=json", "-f", "null", "-"]
    err = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace").stderr
    return json.loads(err[err.rindex("{"): err.rindex("}") + 1])


def make(name):
    src = os.path.join(REC, name)
    if not os.path.exists(os.path.join(src, "done.txt")):
        print(f"{name} : 녹화가 끝나지 않았어요 (done.txt 없음), 건너뛰어요")
        return
    out = os.path.join(OUT, f"플레이영상_{name}.mp4")
    rate, ch = open(os.path.join(src, "audio.txt")).read().split()
    frames = len([f for f in os.listdir(src) if f.startswith("frame_")])
    audio_path = os.path.join(src, "audio.f32")
    audio_in = ["-f", "f32le", "-ar", rate, "-ac", ch, "-i", audio_path]

    peak = peak_db(audio_path)
    if peak < SILENT_DB:
        print(f"⚠ {name} : 소리가 거의 없어요 (가장 큰 값 {peak:.1f} dBFS). 녹음이 안 된 것 같아요 → 다시 찍어요")
        af = "anull"
    else:
        m = measure(audio_in)
        af = (f"loudnorm=I={TARGET_LUFS}:TP={PEAK_DB}:LRA={LRA}:linear=true"
              f":measured_I={m['input_i']}:measured_TP={m['input_tp']}:measured_LRA={m['input_lra']}"
              f":measured_thresh={m['input_thresh']}:offset={m['target_offset']},aresample={rate}")
        print(f"{name} : 소리 {float(m['input_i']):.1f} LUFS → {TARGET_LUFS} LUFS (가장 큰 값 {peak:.1f} dBFS)")

    cmd = ["ffmpeg", "-v", "error", "-y",
           "-framerate", str(FPS), "-i", os.path.join(src, "frame_%05d.jpg"),
           *audio_in,
           "-vf", "scale=trunc(iw/2)*2:trunc(ih/2)*2", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20",
           "-af", af, "-c:a", "aac", "-b:a", "192k", "-shortest", "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True)
    print(f"{out}  ({frames}장, {frames / FPS / 60:.1f}분)")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    names = sys.argv[1:] or sorted(d for d in os.listdir(REC) if os.path.isdir(os.path.join(REC, d)))
    for n in names:
        make(n)
