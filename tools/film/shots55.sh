# Takes of the trailer and of the pictures for the shop, from the build 0.5.5. The most important ones come first: the first 12 are
# enough for the whole film, every other one takes the place of a filler. Each asks for the heavy seat by itself (.tmp/turn.sh), so
# others get their turn in between. A take that is there already, from the same build with the same options, is left alone.
#   bash tools/film/shots55.sh                       the first 12
#   FIRST=99 bash tools/film/shots55.sh              all of the list
#   bash tools/film/shots55.sh hem the-en            only these; the ones without a number are made only this way
#   LOOK=1 bash tools/film/shots55.sh [name...]      small and quick: .tmp/film/look-<name>/stills_1.jpg has three pictures of every shot
#   SCOUT="13 15 20" bash tools/film/shots55.sh hem  no pictures: one line for each seed with what happens and when
#   FORCE=1  again, although it is there       WANT=0.5.6  the version they are for ("" is any)       LIST=1  only prints the list
#   ROOM=6   gigabytes that must be free before a take, instead of 12
#   WANT=0.6.0 bash tools/film/shots55.sh bat lmg phong bomxang      the takes of the guns that lie about, new in 0.6
# Every take: .tmp/film/<name>/ with film.mp4, camera.jsonl and film.shots_1.jpg. The raw pictures are deleted at once.
cd "$(dirname "$0")/../.." || exit 1
P=$PWD want=" $* " number=0 missing=
shoot=${SHOOT:-python -X utf8 -I tools/film/shoot.py} turn=${TURN-$([ -f .tmp/turn.sh ] && echo bash .tmp/turn.sh film)}      # others only to try this file without the game
free(){ df -BG --output=avail "$P" | tail -1 | tr -dc 0-9; }
if [ -z "$LIST" ]; then
  now=$($shoot build)
  [ -z "${WANT=0.5.5}" ] || [ "${now%% *}" = "$WANT" ] || { echo "shots55: Builds/Windows is $now, not $WANT"; exit 1; }
fi

# name  number or -  most seconds  camera file, - for none, or "tour"  options
one(){
  local n=$1 rank=$2 most=$3 cam=$4 kind= t0 code log; shift 4
  [ "$rank" = - ] || number=$((number + 1))
  if [ -n "${want// /}" ]; then [[ "$want" == *" $n "* ]] || return
  else [ "$rank" != - ] && [ "$number" -le "${FIRST:-12}" ] || return; fi
  [ -n "$LIST" ] && { printf '%-10s %-3s %3s s  %-8s %s\n' "$n" "$([ "$rank" = - ] && echo - || echo $number)" "$most" "$cam" "$*"; return; }
  while [ -e .tmp/locks/quiet ]; do sleep 20; done                       # somebody measures
  [ "$(free)" -lt "${ROOM:-12}" ] && { echo "$n: less than ${ROOM:-12} GB free, left out"; missing="$missing $n"; return; }
  log=.tmp/film-$n.log; t0=$(date +%s)
  if [ -n "$SCOUT" ]; then
    [ "$cam" = tour ] && return
    for seed in $SCOUT; do
      set -- "$@"; local options=() skip=; for o in "$@"; do [ -n "$skip" ] && { options+=("$seed"); skip=; continue; }; options+=("$o"); [ "$o" = -gz-seed ] && skip=1; done
      RAM_MB=${RAM_MB:-4500} $turn $shoot look "$n-$seed" "${LOOKS:-150}" "${options[@]}" > "$log" 2>&1
      echo "$n seed $seed: $(tail -2 "$log" | grep -v '^turn:' | cut -c1-900)"
    done
    return
  fi
  if [ "$cam" = tour ]; then kind=tour                                  # LOOK=1 makes these as they are: the trial film needs them too
  else [ -n "$LOOK" ] && kind=small; [ "$cam" = - ] || set -- "$@" -gz-camera "tools/film/cameras/$cam.json"; set -- -gz-quality ultra "$@"; fi
  if [ -z "$FORCE" ] && $shoot is $kind "$n" "$most" "$@"; then echo "$n: there already"; return; fi
  RAM_MB=${RAM_MB:-4500} $turn $shoot $kind "$n" "$most" "$@" > "$log" 2>&1; code=$?
  [ $code = 0 ] || missing="$missing $n"
  echo "$n: code $code, $(( $(date +%s) - t0 )) s, $(free) GB free. $(grep -v '^turn:' "$log" | grep -E 'MB, |pictures,|no film|never came|Error' | tail -1 | cut -c1-200)"
}

# Seeds of 0.7: with the karaoke house among the pieces a seed leads somewhere else than before.
ALLEY="-gz-stage 1 -gz-seed 4"                                           # Hẻm Gấp, then Phố Quán
JOBS=R-01-jobs,R-01-jobs-nurse,R-01-jobs-doctor,R-01-jobs-guard,R-01-jobs-vendor,R-01-jobs-mechanic       # the first shows the worker
one dien     1  40 dien     -gz-stage 3 -gz-road mua -gz-seed 21 -gz-special cable       # Câu Điện in the rain, Hẻm Gấp
one trum     1  55 trum     -gz-stage 4 -gz-seed 3                                       # Bầu Sô, Bến Xe
one hem      1  56 hem      $ALLEY                                                       # the empty alley, the six
one bay      1  45 bay      $ALLEY                                                       # the horde at the gate
one ganh     1  36 ganh     -gz-stage 2 -gz-seed 27 -gz-special porter                   # Gánh, Sân Chợ
one xe55     1  60 xe55     -gz-stage 4 -gz-seed 5 -gz-difficulty 0                      # the coach comes; with the rules of 0.7 seeds 3, 4 and 8 are lost
one baixe    1  60 baixe    -gz-stage 2 -gz-road ketxe -gz-seed 10 -gz-special guard     # Bãi Giữ Xe, Ông Gác, the jam
one sung     1  30 mat      -gz-seed 5 -gz-weapon Shotgun -gz-no-hud                     # through the eyes: zombies reel
one the      1  11 the      -gz-seed 3                                                   # cards, then the wheel of words
one giong    1  24 giong    -gz-seed 5 -gz-voice 230                                     # the microphone on the HUD, and who hears it
one duong    1   9 -        -gz-view room -gz-stage 1 -gz-seed 29 -gz-duration 10        # two roads: Mưa or Kẹt Xe
one nghe     1 420 tour     $JOBS                                                        # the six jobs
one keo      1  36 keo      -gz-stage 1 -gz-seed 6 -gz-special speaker                   # Kẹo Kéo, Phố Quán
one non      1  32 non      -gz-stage 2 -gz-seed 14 -gz-special helmet                   # Nón Bảo Hiểm, Bãi Giữ Xe
one nom      1  36 nom      -gz-stage 2 -gz-seed 47 -gz-special mannequin                # Ma-nơ-canh, Sân Chợ
one cuu      1  24 cuu      -gz-stage 3 -gz-seed 14 -gz-difficulty 2                     # somebody gets up again
one mua      1  45 mua      -gz-stage 3 -gz-road mua -gz-seed 20                         # Xóm Trọ in the rain
one cho      1  40 cho      -gz-view market-wide -gz-perf -gz-duration 50 -gz-seed 3     # 150 of them in the market
one dao      1  30 mat      -gz-seed 7 -gz-weapon Machete -gz-no-hud
one smg      1  30 mat      -gz-seed 3 -gz-weapon Smg -gz-no-hud
one ben      1  40 ben      -gz-view holdout -gz-perf -gz-duration 50 -gz-seed 3         # Bến Xe holds
# Only by name. For the English film, whose interface is English then.
one the-en   -  11 the      -gz-seed 3 -gz-language en
one duong-en -   9 -        -gz-view room -gz-stage 1 -gz-seed 29 -gz-duration 10 -gz-language en
one giong-en -  24 giong    -gz-seed 5 -gz-voice 230 -gz-language en
one nghe-en  - 420 tour     $JOBS -gz-language en
# Pictures for the shop with the HUD, through the eyes of somebody in the team.
one hud-hem  -  16 mat      $ALLEY
one sung-hem -  16 mat      $ALLEY -gz-no-hud                                         # the same without the signs, for the film
one hud-baixe - 26 mat-som  -gz-stage 2 -gz-road ketxe -gz-seed 10
one hud-trum -  30 mat-trum -gz-stage 4 -gz-seed 3
# 0.6: guns and gear from the ground.
one thebai   - 600 tour     R-02-own                                                     # a picture: three cards, each with its price
one thebai-en - 600 tour    R-02-own -gz-language en
one bat      -  19 bat      -gz-view room -gz-stage 1 -gz-seed 4 -gz-no-hud              # the tarp at the start; for a player the bots leave it alone
one lmg      -  30 mat      -gz-seed 5 -gz-weapon Lmg -gz-no-hud
one phong    -  30 mat      -gz-seed 5 -gz-weapon Launcher -gz-no-hud                    # shells into the horde
one bomxang  -  30 mat      -gz-seed 5 -gz-weapon Carbine -gz-gear Molotov -gz-no-hud    # a bottle of petrol, then the carbine
one luudan   -  30 mat      -gz-seed 5 -gz-weapon Sniper -gz-gear Grenade
# 0.7: the karaoke house, and the road without power.
one karaoke  -  60 karaoke  -gz-stage 2 -gz-road dong -gz-seed 2                         # Karaoke Ngõ Nhỏ, after Sân Chợ
one cupdien  -  45 cupdien  -gz-stage 2 -gz-road cupdien -gz-seed 6                      # Xóm Trọ, only the moon and the flashlights
# More of the same, should one of the others not please.
one gac      -  36 gac      -gz-stage 1 -gz-seed 4 -gz-special guard                     # Ông Gác in the alley
one ketxe    -  45 baixe    -gz-stage 2 -gz-road ketxe -gz-seed 21                       # the same lot, another night
one chomua   -  45 chomua   -gz-stage 2 -gz-road mua -gz-seed 49                         # Sân Chợ in the rain
[ -n "$LIST" ] || echo "shots55: done $(date +%H:%M)${missing:+, missing:$missing}"
[ -z "$missing" ]
