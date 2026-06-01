#!/bin/bash
PID=$(ps -eo pid,cmd | grep 'blender -b' | grep -v grep | awk '{print $1}' | head -1)
echo "PID=$PID"
ps -L -p $PID -o pid,tid,pcpu,stat,wchan:30,comm 2>/dev/null | head -20
echo "---STATUS---"
grep -E 'State|Threads|VmRSS' /proc/$PID/status 2>/dev/null
echo "---FILES---"
ls -la /app/media/firstmovie/cinematic3d/ 2>/dev/null
