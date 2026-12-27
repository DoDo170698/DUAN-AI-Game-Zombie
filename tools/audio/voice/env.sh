# Mọi cache và mô hình của phần giọng nằm trong dự án. Dùng trong Git Bash:   source tools/audio/voice/env.sh
P=$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd -W)
export HF_HOME=$P/.tools/tts/cache/hf PIP_CACHE_DIR=$P/.tools/tts/cache/pip TORCH_HOME=$P/.tools/tts/cache/torch NUMBA_CACHE_DIR=$P/.tools/tts/cache/numba
export TMP=$P/.tmp/sys TEMP=$P/.tmp/sys TMPDIR=$P/.tmp/sys HF_HUB_DISABLE_TELEMETRY=1 HF_HUB_OFFLINE=1 PYTHONUTF8=1 PYTHONNOUSERSITE=1
export USERPROFILE_KEEP=1 XDG_CACHE_HOME=$P/.tools/tts/cache/xdg SUPERTONIC_CACHE_DIR=$P/.tools/tts/models
PY=$P/.tools/tts/venv/Scripts/python.exe
