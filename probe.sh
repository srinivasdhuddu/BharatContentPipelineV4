#!/bin/bash
for f in /app/media/firstmovie/cinematic3d/*.mp4; do
  echo "==> $f"
  ffprobe -v error -show_entries stream=codec_name,width,height,nb_frames -show_entries format=duration -of default=nw=1 "$f"
done
