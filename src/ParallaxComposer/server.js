/**
 * Cinema OS A.4 (KAN-7) — ParallaxComposer.
 *
 * Real multi-plane 2.5D renderer. Each layer is a textured plane in 3D; a
 * camera move (push-in, parallax pan, parallax dolly) drives the planes at
 * different rates because they sit at different Z. Frames are read from the
 * GL framebuffer with `gl.readPixels`, encoded as PPM, and piped to ffmpeg
 * which produces an mp4 (H.264, yuv420p, 24 fps).
 *
 * Endpoints:
 *   GET  /healthz                   -> { ok, gl, three }
 *   POST /compose  body: { width, height, fps, durationSec, camera, layers[] }
 *                                   -> mp4 binary
 *
 * Layer JSON shape:
 *   { index, parallaxFactor, pngBase64, width, height }
 *
 * Camera JSON shape:
 *   { kind: "pushIn" | "panLeft" | "panRight" | "dollyZoom", amount: 0..1 }
 */

const express  = require('express');
const { spawn } = require('child_process');
const fs       = require('fs');
const path     = require('path');
const os       = require('os');
const crypto   = require('crypto');
const THREE    = require('three');
const createGL = require('gl');
const { PNG }  = require('pngjs');

const app = express();
app.use(express.json({ limit: '256mb' }));

const PORT = parseInt(process.env.PORT || '8080', 10);

app.get('/healthz', (_req, res) => {
    res.json({ ok: true, three: THREE.REVISION, gl: !!createGL });
});

function decodePng(b64) {
    const buf = Buffer.from(b64, 'base64');
    const png = PNG.sync.read(buf);
    return { data: png.data, width: png.width, height: png.height };
}

function makeTexture(layerPng) {
    const tex = new THREE.DataTexture(
        new Uint8Array(layerPng.data),
        layerPng.width,
        layerPng.height,
        THREE.RGBAFormat,
        THREE.UnsignedByteType
    );
    tex.flipY = true;
    tex.needsUpdate = true;
    tex.minFilter = THREE.LinearFilter;
    tex.magFilter = THREE.LinearFilter;
    return tex;
}

function parallaxOffset(camera, t, factor) {
    // t in [0..1]
    const amount = camera.amount ?? 0.4;
    switch (camera.kind) {
        case 'panLeft':   return { x: -amount * t * factor, y: 0, z: 0, scale: 1 };
        case 'panRight':  return { x:  amount * t * factor, y: 0, z: 0, scale: 1 };
        case 'pushIn':    return { x: 0, y: 0, z:  amount * t * factor * 0.5, scale: 1 + amount * t * factor * 0.4 };
        case 'pullOut':   return { x: 0, y: 0, z: -amount * t * factor * 0.5, scale: 1 - amount * t * factor * 0.2 };
        case 'dollyZoom': return { x: 0, y: 0, z:  amount * t * factor * 0.5, scale: 1 - amount * t * factor * 0.2 };
        default:          return { x: 0, y: 0, z: 0, scale: 1 };
    }
}

function renderJob(spec) {
    const width  = spec.width  | 0 || 1280;
    const height = spec.height | 0 || 720;
    const fps    = spec.fps    | 0 || 24;
    const duration = Math.max(1, Number(spec.durationSec || 5));
    const totalFrames = Math.round(fps * duration);

    const gl = createGL(width, height, { preserveDrawingBuffer: true });
    if (!gl) throw new Error('headless-gl initialisation failed (need libgl1).');

    // Three.js WebGLRenderer falls back to document.createElement('canvas')
    // when no canvas is supplied. Headless containers have no DOM, so we
    // hand it a minimal canvas-shaped stub backed by our headless-gl context.
    const canvasStub = {
        width,
        height,
        style: {},
        addEventListener: () => {},
        removeEventListener: () => {},
        getContext: () => gl,
    };

    const renderer = new THREE.WebGLRenderer({
        canvas: canvasStub,
        context: gl,
        antialias: false,
    });
    renderer.setSize(width, height, false);
    renderer.setClearColor(0x000000, 1);

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(45, width / height, 0.1, 100);
    camera.position.set(0, 0, 5);

    // Build planes. Layer 0 (far) sits deepest; layer N-1 (near) closest.
    const layers = (spec.layers || []).slice().sort((a, b) => a.index - b.index);
    if (layers.length === 0) throw new Error('no layers supplied');

    const planeMeshes = layers.map((layer) => {
        const png = decodePng(layer.pngBase64);
        const tex = makeTexture(png);
        const aspect = png.width / png.height;
        // Position the layer in z first, then size the plane so it fully
        // covers the camera frustum at THAT depth (so the canvas is filled
        // — no letterbox/pillarbox), with 1.3× headroom so parallax pans
        // and push-ins never reveal the void around the image edge.
        const layerZ = -2.5 + layer.index * 0.6;
        const distance = camera.position.z - layerZ;     // always > 0
        const fovRad = (camera.fov * Math.PI) / 180;
        const frustumH = 2 * distance * Math.tan(fovRad / 2);
        const frustumW = frustumH * (width / height);
        // Cover both axes (max), then oversize 30 %.
        const coverH = Math.max(frustumH, frustumW / aspect) * 1.3;
        const planeHeight = coverH;
        const planeWidth  = coverH * aspect;
        const geom = new THREE.PlaneGeometry(planeWidth, planeHeight);
        const mat = new THREE.MeshBasicMaterial({
            map: tex,
            transparent: layer.index !== 0,
            depthWrite: layer.index === 0,
        });
        const mesh = new THREE.Mesh(geom, mat);
        mesh.position.z = layerZ;
        scene.add(mesh);
        return { mesh, layer, basePosition: mesh.position.clone() };
    });

    const camSpec = spec.camera || { kind: 'pushIn', amount: 0.4 };
    const pixels = new Uint8Array(width * height * 4);

    // Write to a temp file (regular seekable mp4) instead of piping mp4 to
    // stdout. mp4 muxer needs seek for moov; piping forced
    // frag_keyframe+empty_moov which then refused -c:v copy on the mux step.
    const tmpFile = path.join(os.tmpdir(), `parallax-${Date.now()}-${crypto.randomBytes(4).toString('hex')}.mp4`);

    // Spawn ffmpeg
    const ffmpeg = spawn('ffmpeg', [
        '-loglevel', 'error',
        '-y',
        '-f', 'rawvideo',
        '-pix_fmt', 'rgba',
        '-s', `${width}x${height}`,
        '-r', String(fps),
        '-i', 'pipe:0',
        '-vf', 'vflip',
        '-c:v', 'libx264',
        '-preset', 'medium',
        '-crf', '20',
        '-pix_fmt', 'yuv420p',
        '-movflags', '+faststart',
        '-f', 'mp4',
        tmpFile,
    ], { stdio: ['pipe', 'pipe', 'pipe'] });

    return new Promise((resolve, reject) => {
        let err = '';
        let settled = false;
        const fail = (e) => { if (!settled) { settled = true; try { fs.unlinkSync(tmpFile); } catch (_) {} reject(e); } };
        const ok   = (v) => { if (!settled) { settled = true; resolve(v); } };

        ffmpeg.stdin.on('error', (e) => fail(new Error(`ffmpeg stdin: ${e.message} :: ${err}`)));
        ffmpeg.stderr.on('data', (chunk) => { err += chunk.toString(); });
        ffmpeg.on('error', (e) => fail(new Error(`ffmpeg spawn: ${e.message}`)));
        ffmpeg.on('close', (code) => {
            if (code !== 0) return fail(new Error(`ffmpeg exit ${code}: ${err}`));
            try {
                const buf = fs.readFileSync(tmpFile);
                fs.unlinkSync(tmpFile);
                ok(buf);
            } catch (e) { fail(e); }
        });

        try {
            for (let f = 0; f < totalFrames; f++) {
                const t = totalFrames === 1 ? 0 : f / (totalFrames - 1);
                for (const pm of planeMeshes) {
                    const off = parallaxOffset(camSpec, t, pm.layer.parallaxFactor || 1.0);
                    pm.mesh.position.set(
                        pm.basePosition.x + off.x,
                        pm.basePosition.y + off.y,
                        pm.basePosition.z + off.z
                    );
                    pm.mesh.scale.set(off.scale, off.scale, 1);
                }
                renderer.render(scene, camera);
                gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
                if (!ffmpeg.stdin.writable) break;
                ffmpeg.stdin.write(Buffer.from(pixels));
            }
            ffmpeg.stdin.end();
        } catch (e) {
            try { ffmpeg.kill('SIGKILL'); } catch (_) { /* swallow */ }
            fail(e);
        }
    });
}

app.post('/compose', async (req, res) => {
    try {
        const mp4 = await renderJob(req.body || {});
        res.setHeader('Content-Type', 'video/mp4');
        res.send(mp4);
    } catch (e) {
        console.error('compose failed', e);
        res.status(500).json({ error: String((e && e.message) || e) });
    }
});

app.listen(PORT, () => console.log(`ParallaxComposer listening on :${PORT}`));
