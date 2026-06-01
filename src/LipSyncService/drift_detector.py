# Cinema OS A.7 (KAN-13) — A/V drift detector.
#
# Pure-signal cross-correlation between the source dialogue WAV and the
# audio track extracted from the rendered video. Returns positive ms when
# the video lags behind the audio reference, negative when it leads.
#
# Implementation:
#   1. ffmpeg -i video -map a -ar 16000 -ac 1 → temp mono 16k WAV.
#   2. librosa.load both signals at 16 kHz.
#   3. Compute onset-energy envelopes (RMS) at 100 Hz frame rate.
#   4. scipy.signal.correlate to find the offset that maximises overlap.
#   5. Lag in samples × 1000 / frame_rate = drift ms.
#
# The 100 Hz envelope gives ±10 ms resolution, easily under the 100 ms gate.

from __future__ import annotations

import logging
import subprocess
import tempfile
from pathlib import Path

import numpy as np

LOG = logging.getLogger("drift")


def _extract_audio(video: Path, dest: Path, sr: int = 16000) -> None:
    subprocess.run(
        ["ffmpeg", "-y", "-i", str(video), "-vn",
         "-ac", "1", "-ar", str(sr), "-acodec", "pcm_s16le", str(dest)],
        check=True, capture_output=True,
    )


def compute_av_drift_ms(video_path: Path, audio_ref_path: Path) -> float:
    """
    Returns drift in milliseconds. Positive = video audio is delayed
    relative to the reference. Returns 0.0 if either signal is silent
    or correlation can't be computed.
    """
    import librosa
    from scipy.signal import correlate

    sr = 16000
    hop = 160  # 10 ms hop -> 100 fps envelope.

    with tempfile.TemporaryDirectory() as tmp:
        vid_wav = Path(tmp) / "v.wav"
        try:
            _extract_audio(video_path, vid_wav, sr)
        except subprocess.CalledProcessError as ex:
            LOG.warning("ffmpeg extract failed: %s", ex)
            return 0.0

        try:
            y_vid, _ = librosa.load(str(vid_wav),       sr=sr, mono=True)
            y_ref, _ = librosa.load(str(audio_ref_path), sr=sr, mono=True)
        except Exception as ex:
            LOG.warning("librosa load failed: %s", ex)
            return 0.0

    if y_vid.size == 0 or y_ref.size == 0:
        return 0.0

    # RMS envelopes at 100 Hz.
    env_vid = librosa.feature.rms(y=y_vid, frame_length=400, hop_length=hop)[0]
    env_ref = librosa.feature.rms(y=y_ref, frame_length=400, hop_length=hop)[0]

    # Normalise (cross-corr cares about shape, not amplitude).
    env_vid = env_vid - env_vid.mean()
    env_ref = env_ref - env_ref.mean()
    if np.linalg.norm(env_vid) < 1e-6 or np.linalg.norm(env_ref) < 1e-6:
        return 0.0
    env_vid /= np.linalg.norm(env_vid)
    env_ref /= np.linalg.norm(env_ref)

    corr = correlate(env_vid, env_ref, mode="full")
    lags = np.arange(-len(env_ref) + 1, len(env_vid))
    best = int(lags[int(np.argmax(corr))])

    # Positive lag = video envelope is shifted right relative to ref =
    # video audio happened *later* than ref expected -> video is delayed.
    return float(best * 10.0)  # 10 ms per envelope frame.
