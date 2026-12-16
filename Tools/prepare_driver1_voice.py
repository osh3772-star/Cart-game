"""Rebuild the reviewed driver 1 clips from a local voice-pack checkout (requires ffmpeg)."""
import argparse
from array import array
from pathlib import Path
import subprocess
import sys
import wave


def extract(source, dest, start, duration):
    pcm = subprocess.check_output([
        "ffmpeg", "-loglevel", "error", "-ss", str(start), "-t", str(duration),
        "-i", str(source), "-ac", "1", "-ar", "44100", "-f", "s16le", "pipe:1",
    ])
    samples = array("h", pcm)
    if sys.byteorder != "little":
        samples.byteswap()
    peak = max(map(abs, samples), default=0)
    if not peak:
        raise ValueError(f"No audio in {source} at {start}s")
    gain = 27500 / peak
    count = len(samples)
    faded = array("h", (
        round(v * gain * min(1, i / 600, (count - i) / 1800))
        for i, v in enumerate(samples)
    ))
    if sys.byteorder != "little":
        faded.byteswap()
    dest.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(dest), "wb") as output:
        output.setparams((1, 2, 44100, 0, "NONE", ""))
        output.writeframes(faded.tobytes())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("voice_pack", type=Path)
    parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parents[1]
                        / "Assets/StreamingAssets/lobby-voice")
    args = parser.parse_args()
    vocals = args.voice_pack / "kr/work/vm_vocals"
    candidates = args.voice_pack / "work/candidates"
    clips = [
        (vocals / "ep109_vocals.flac", "ko/original1_sigh.wav", 34.22, 1.18),
        (vocals / "ep110_vocals.flac", "ko/original1_whimper.wav", 33.34, 1.84),
        (vocals / "ep110_vocals.flac", "ko/original1_dash.wav", 51.04, 0.53),
        (candidates / "cand_AzbyUghJdEw_018.wav", "ja/original1_hello.wav", 0, 1),
    ]
    for source, _, _, _ in clips:
        if not source.is_file():
            parser.error(f"Missing source file {source}")
    for source, target, start, duration in clips:
        extract(source, args.output / target, start, duration)


if __name__ == "__main__":
    main()
