"""Tải mô hình giọng về .tools/tts/models, ghim theo commit và đối chiếu mã băm mà Hugging Face công bố cho đúng commit đó.

    python -I tools/audio/voice/fetch.py

Chỉ nhận onnx, json, txt và model.bin của CTranslate2 (dữ liệu thô, không phải pickle). Không chạy gì trong tệp tải về.
Môi trường: python -m venv .tools/tts/venv; .tools/tts/venv/Scripts/python -m pip install --only-binary=:all: -r tools/audio/voice/requirements.txt
"""
import hashlib
import json
import subprocess
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
MODELS = ROOT / ".tools/tts/models"
WANTED = {
    # Giọng: OpenRAIL-M, xem THIRD_PARTY_ASSETS.md.
    "supertonic-3": ("Supertone/supertonic-3", "3cadd1ee6394adea1bd021217a0e650ede09a323", ("onnx/", "voice_styles/", "LICENSE", "README.md", "config.json")),
    # Tai kiểm, không vào game: MIT.
    "whisper-turbo": ("dropbox-dash/faster-whisper-large-v3-turbo", "0a363e9161cbc7ed1431c9597a8ceaf0c4f78fcf", ("model.bin", "config.json", "tokenizer.json", "vocabulary.json", "preprocessor_config.json")),
}


def matches(path, entry):
    if not path.exists() or path.stat().st_size != entry["size"]:
        return False
    if "lfs" in entry:
        digest = hashlib.sha256()
        with open(path, "rb") as f:
            while block := f.read(1 << 20):
                digest.update(block)
        return digest.hexdigest() == entry["lfs"]["oid"]
    data = path.read_bytes()
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest() == entry["oid"]


def main():
    for folder, (repo, revision, prefixes) in WANTED.items():
        with urllib.request.urlopen(f"https://huggingface.co/api/models/{repo}/tree/{revision}?recursive=true", timeout=60) as answer:
            tree = json.load(answer)
        for entry in tree:
            if entry["type"] != "file" or not entry["path"].startswith(prefixes):
                continue
            path = MODELS / folder / entry["path"]
            if not matches(path, entry):
                path.parent.mkdir(parents=True, exist_ok=True)
                url = f"https://huggingface.co/{repo}/resolve/{revision}/{entry['path']}"
                subprocess.run(["curl", "-sL", "--fail", "--retry", "3", "-o", str(path), url], check=True)
                if not matches(path, entry):
                    path.unlink()
                    sys.exit(f"Sai mã băm, đã xóa: {folder}/{entry['path']}")
            print(f"{folder}/{entry['path']}  {entry['size'] / 1e6:.1f} MB  khớp", flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
