# Cinema OS A.4 — ParallaxComposer.
# Node + Three.js + headless-gl + ffmpeg. Builds native modules for canvas/gl.
FROM node:20-bookworm-slim

ENV NODE_ENV=production

WORKDIR /app

# Native build deps for headless-gl + canvas + ffmpeg.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ffmpeg python3 make g++ pkg-config \
        libgl1 libglu1-mesa libxi-dev libxext-dev libx11-dev \
        libcairo2-dev libpango1.0-dev libjpeg-dev libgif-dev \
        libpixman-1-dev librsvg2-dev xvfb \
    && rm -rf /var/lib/apt/lists/*

COPY package.json ./
RUN npm install --omit=dev

COPY server.js ./
EXPOSE 8080
# headless-gl needs a fake X display.
CMD ["sh", "-c", "Xvfb :99 -screen 0 1920x1080x24 & DISPLAY=:99 node server.js"]
