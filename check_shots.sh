#!/bin/bash
for f in /data/firstmovie/shots/b*.mp4; do
  has_audio=$(ffprobe -v error -select_streams a -show_entries stream=codec_name -of csv=p=0 "$f")
  dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$f")
  echo "$(basename $f) audio='${has_audio:-NONE}' dur=$dur"
done
