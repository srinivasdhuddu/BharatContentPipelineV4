#!/bin/bash
set -e
cd /data/firstmovie/shots
for f in b*.mp4; do
  has_audio=$(ffprobe -v error -select_streams a -show_entries stream=codec_name -of csv=p=0 "$f")
  if [ -z "$has_audio" ]; then
    dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$f")
    echo "patching $f dur=$dur (no audio -> adding silent aac)"
    ffmpeg -y -hide_banner -loglevel error \
      -i "$f" \
      -f lavfi -i "anullsrc=channel_layout=mono:sample_rate=48000" \
      -c:v copy -c:a aac -b:a 192k -ar 48000 -shortest \
      -map 0:v:0 -map 1:a:0 \
      -t "$dur" \
      -f mp4 \
      "$f.tmp"
    mv "$f.tmp" "$f"
  fi
done
echo "---verify---"
for f in b*.mp4; do
  has_audio=$(ffprobe -v error -select_streams a -show_entries stream=codec_name -of csv=p=0 "$f")
  echo "$f audio=${has_audio:-NONE}"
done
